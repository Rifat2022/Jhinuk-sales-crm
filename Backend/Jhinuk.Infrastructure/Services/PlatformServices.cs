using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Settings;
using Jhinuk.Domain.Platform;
using Jhinuk.Infrastructure.Persistence;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Jhinuk.Infrastructure.Services;

/// <summary>Writes audit entries in their own scope, so they are never lost with (or committed by) an unrelated unit of work.</summary>
public sealed class AuditLogger(IServiceScopeFactory scopes, ICurrentUser currentUser, TimeProvider clock, ILogger<AuditLogger> logger) : IAuditLogger
{
    public async Task LogAsync(AuditCategory category, string action, string? entityType, string? entityId, string? summary, CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.AuditLogs.Add(new AuditLog
            {
                Category = category, Action = action, EntityType = entityType, EntityId = entityId,
                Summary = summary is { Length: > 1000 } ? summary[..1000] : summary, UserId = currentUser.UserId, UserEmail = currentUser.Email,
                CorrelationId = currentUser.CorrelationId, IpAddress = currentUser.IpAddress, CreatedAt = clock.GetUtcNow()
            });
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to write audit entry {Action}", action);
        }
    }
}

/// <summary>
/// Sends email through the SMTP server from Settings → Email. When email is off in Development, messages are written
/// to App_Data/dev-emails so links (password reset) can be opened locally.
/// </summary>
public sealed class SmtpEmailSender(ISettingsService settings, IHostEnvironment environment, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct)
    {
        var cfg = await settings.GetAsync<EmailSettings>(ct);
        if (!cfg.Enabled || string.IsNullOrWhiteSpace(cfg.SmtpHost))
        {
            if (environment.IsDevelopment())
            {
                var folder = Path.Combine(environment.ContentRootPath, "App_Data", "dev-emails");
                Directory.CreateDirectory(folder);
                var file = Path.Combine(folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{string.Concat(to.Split(Path.GetInvalidFileNameChars()))}.html");
                await File.WriteAllTextAsync(file, $"<!-- To: {to} | Subject: {subject} -->\n{htmlBody}", ct);
                logger.LogInformation("Development email '{Subject}' written to {Path}", subject, file);
            }
            else logger.LogWarning("Email is disabled; '{Subject}' was not sent", subject);
            return;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(cfg.SenderName, cfg.SenderEmail ?? "no-reply@localhost"));
        message.To.Add(MailboxAddress.Parse(to));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();
        try
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(cfg.SmtpHost, cfg.SmtpPort, cfg.UseSsl ? SecureSocketOptions.StartTlsWhenAvailable : SecureSocketOptions.None, ct);
            if (!string.IsNullOrWhiteSpace(cfg.Username)) await client.AuthenticateAsync(cfg.Username, cfg.Password ?? string.Empty, ct);
            await client.SendAsync(message, ct);
            await client.DisconnectAsync(true, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to send email '{Subject}'", subject);
        }
    }
}

/// <summary>
/// Sends SMS through any HTTP-GET gateway configured in Settings → SMS (most Bangladeshi gateways work this way).
/// When SMS is off, the message is only logged (Development shows OTP codes in the API response instead).
/// </summary>
public sealed class HttpSmsSender(HttpClient http, ISettingsService settings, ILogger<HttpSmsSender> logger) : ISmsSender
{
    public async Task SendAsync(string phone, string message, CancellationToken ct)
    {
        var cfg = await settings.GetAsync<SmsSettings>(ct);
        if (!cfg.Enabled || string.IsNullOrWhiteSpace(cfg.UrlTemplate))
        {
            logger.LogInformation("SMS disabled; message to {Phone} not sent", phone);
            return;
        }

        var to = phone.StartsWith('0') ? "88" + phone : phone.TrimStart('+');
        var url = cfg.UrlTemplate
            .Replace("{apiKey}", Uri.EscapeDataString(cfg.ApiKey ?? ""))
            .Replace("{senderId}", Uri.EscapeDataString(cfg.SenderId ?? ""))
            .Replace("{to}", Uri.EscapeDataString(to))
            .Replace("{message}", Uri.EscapeDataString(message));
        try
        {
            using var response = await http.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode) logger.LogWarning("SMS gateway returned {Status}", (int)response.StatusCode);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "SMS gateway unreachable");
            throw new ServiceUnavailableException("sms.unreachable", "Could not send the SMS. Please try again.");
        }
    }
}

/// <summary>
/// Looks up "City, Country" for the login history. Off by default because the IP address is sent to ip-api.com;
/// enable with GeoIp:Enabled=true. Private and local addresses are never looked up.
/// </summary>
public sealed class IpApiGeoLocator(HttpClient http, IMemoryCache cache, IConfiguration configuration, ILogger<IpApiGeoLocator> logger) : IGeoLocator
{
    public async Task<string?> LocateAsync(string? ipAddress, CancellationToken ct)
    {
        if (!configuration.GetValue<bool>("GeoIp:Enabled") || ipAddress is null || !IPAddress.TryParse(ipAddress, out var ip)) return null;
        if (IPAddress.IsLoopback(ip) || IsPrivate(ip)) return "Local network";

        return await cache.GetOrCreateAsync($"geo:{ipAddress}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1);
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(2));
                var result = await http.GetFromJsonAsync<JsonElement>($"http://ip-api.com/json/{ipAddress}?fields=status,city,country", cts.Token);
                return result.GetProperty("status").GetString() == "success"
                    ? $"{result.GetProperty("city").GetString()}, {result.GetProperty("country").GetString()}"
                    : null;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
            {
                logger.LogDebug(ex, "Geo lookup failed for {Ip}", ipAddress);
                return null;
            }
        });
    }

    private static bool IsPrivate(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        var b = ip.GetAddressBytes();
        return ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
            ? b[0] == 10 || (b[0] == 172 && b[1] is >= 16 and <= 31) || (b[0] == 192 && b[1] == 168) || (b[0] == 100 && b[1] is >= 64 and <= 127)
            : ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6UniqueLocal;
    }
}

public sealed class ExportService : IExportService
{
    public byte[] ToCsv<T>(IEnumerable<T> rows, IReadOnlyList<ExportColumn<T>> columns)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', columns.Select(c => Escape(c.Header))));
        foreach (var row in rows) sb.AppendLine(string.Join(',', columns.Select(c => Escape(Format(c.Value(row))))));
        // BOM so Excel opens Bangla text correctly.
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(sb.ToString())];
    }

    public byte[] ToExcel<T>(string sheetName, IEnumerable<T> rows, IReadOnlyList<ExportColumn<T>> columns)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(sheetName);
        for (var c = 0; c < columns.Count; c++) sheet.Cell(1, c + 1).Value = columns[c].Header;
        sheet.Row(1).Style.Font.Bold = true;
        var r = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < columns.Count; c++)
            {
                var value = columns[c].Value(row);
                var cell = sheet.Cell(r, c + 1);
                switch (value)
                {
                    case null: break;
                    case long or int or decimal or double: cell.Value = Convert.ToDouble(value, CultureInfo.InvariantCulture); break;
                    default: cell.Value = Format(value); break;
                }
            }
            r++;
        }
        sheet.Columns().AdjustToContents(1, Math.Min(r, 200), 8, 60);
        sheet.SheetView.FreezeRows(1);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static string Format(object? value) => value switch
    {
        null => string.Empty,
        DateTimeOffset d => d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };

    // Leading = + - @ would be run as a formula by spreadsheet apps (CSV injection).
    private static string Escape(string value)
    {
        if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}

/// <summary>Reads .csv and .xlsx files into header-keyed rows for the lead import.</summary>
public sealed class TabularFileReader : ITabularFileReader
{
    public IReadOnlyList<IReadOnlyDictionary<string, string?>> Read(Stream content, string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".csv" or ".txt" => ReadCsv(content),
            ".xlsx" => ReadExcel(content),
            _ => throw RequestValidationException.For("file", "Upload a .csv or .xlsx file.")
        };
    }

    private static List<IReadOnlyDictionary<string, string?>> ReadExcel(Stream content)
    {
        using var workbook = new XLWorkbook(content);
        var sheet = workbook.Worksheets.First();
        var range = sheet.RangeUsed();
        if (range is null) return [];
        var headers = range.FirstRow().Cells().Select(c => c.GetString().Trim()).ToList();
        var rows = new List<IReadOnlyDictionary<string, string?>>();
        foreach (var row in range.RowsUsed().Skip(1))
        {
            var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Count; i++)
                if (headers[i].Length > 0) dict[headers[i]] = row.Cell(i + 1).GetFormattedString().Trim();
            if (dict.Values.Any(v => !string.IsNullOrWhiteSpace(v))) rows.Add(dict);
        }
        return rows;
    }

    private static List<IReadOnlyDictionary<string, string?>> ReadCsv(Stream content)
    {
        using var reader = new StreamReader(content, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var records = ParseCsv(reader.ReadToEnd()).ToList();
        if (records.Count == 0) return [];
        var headers = records[0].Select(h => h.Trim()).ToList();
        return records.Skip(1)
            .Where(r => r.Any(v => !string.IsNullOrWhiteSpace(v)))
            .Select(r =>
            {
                var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < headers.Count; i++)
                    if (headers[i].Length > 0) dict[headers[i]] = i < r.Count ? r[i].Trim() : null;
                return (IReadOnlyDictionary<string, string?>)dict;
            })
            .ToList();
    }

    /// <summary>RFC 4180 parser: quoted fields, escaped quotes and line breaks inside quotes.</summary>
    internal static IEnumerable<List<string>> ParseCsv(string text)
    {
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else field.Append(c);
                continue;
            }
            switch (c)
            {
                case '"': quoted = true; break;
                case ',': row.Add(field.ToString()); field.Clear(); break;
                case '\r': break;
                case '\n':
                    row.Add(field.ToString()); field.Clear();
                    yield return row;
                    row = [];
                    break;
                default: field.Append(c); break;
            }
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            yield return row;
        }
    }
}

public sealed class StorageOptions
{
    public const string Section = "Storage";
    public string RootPath { get; set; } = "wwwroot/uploads";
    public string PublicPath { get; set; } = "/uploads";
    public long MaxImageBytes { get; set; } = 2 * 1024 * 1024;
}

/// <summary>Stores uploaded images on the local disk (served as static files under /uploads).</summary>
public sealed class LocalFileStorage(IOptions<StorageOptions> options, IHostEnvironment environment) : IFileStorage
{
    private static readonly Dictionary<string, byte[]> Signatures = new()
    {
        [".jpg"] = [0xFF, 0xD8, 0xFF],
        [".png"] = [0x89, 0x50, 0x4E, 0x47],
        [".webp"] = [0x52, 0x49, 0x46, 0x46]
    };

    private string Root => Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.RootPath));

    public async Task<string> SaveImageAsync(Stream content, string fileName, string folder, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        if (buffer.Length == 0 || buffer.Length > options.Value.MaxImageBytes)
            throw RequestValidationException.For("file", $"Upload an image up to {options.Value.MaxImageBytes / 1024 / 1024} MB.");

        var bytes = buffer.ToArray();
        var extension = Signatures.FirstOrDefault(s => bytes.AsSpan().StartsWith(s.Value)).Key
                        ?? throw RequestValidationException.For("file", "Upload a JPG, PNG or WebP image.");
        var safeFolder = new string(folder.Where(char.IsLetterOrDigit).ToArray());
        var directory = Path.Combine(Root, safeFolder);
        Directory.CreateDirectory(directory);
        var name = $"{Guid.CreateVersion7():N}{extension}";
        await File.WriteAllBytesAsync(Path.Combine(directory, name), bytes, ct);
        return $"{options.Value.PublicPath.TrimEnd('/')}/{safeFolder}/{name}";
    }

    public Task DeleteAsync(string? url, CancellationToken ct)
    {
        var prefix = options.Value.PublicPath.TrimEnd('/') + "/";
        if (url is null || !url.StartsWith(prefix)) return Task.CompletedTask;
        var path = Path.GetFullPath(Path.Combine(Root, url[prefix.Length..]));
        if (path.StartsWith(Root) && File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }
}
