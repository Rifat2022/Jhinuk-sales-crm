using Jhinuk.Domain.Platform;

namespace Jhinuk.Application.Common.Interfaces;

/// <summary>Device that sent the request; filled from X-Device-* headers and the User-Agent.</summary>
public sealed record ClientDevice(
    string? DeviceId, string? DeviceName, string Platform, string? Browser, string? OperatingSystem, string? UserAgent, string? IpAddress);

public interface ICurrentUser
{
    Guid? UserId { get; }
    Guid? SessionId { get; }
    string? Email { get; }
    string? Name { get; }
    bool IsAuthenticated { get; }
    string? IpAddress { get; }
    string? CorrelationId { get; }
    ClientDevice Device { get; }

    Guid RequireUserId();
}

public interface IPermissionService
{
    Task<IReadOnlySet<string>> GetPermissionsAsync(Guid userId, CancellationToken ct);
    Task<bool> HasPermissionAsync(Guid userId, string permission, CancellationToken ct);
    Task<bool> IsSuperAdminAsync(Guid userId, CancellationToken ct);
    void Invalidate(Guid? userId = null);
}

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct);
}

public interface ISmsSender
{
    Task SendAsync(string phone, string message, CancellationToken ct);
}

/// <summary>Best-effort "City, Country" for an IP address. Returns null when disabled or unknown.</summary>
public interface IGeoLocator
{
    Task<string?> LocateAsync(string? ipAddress, CancellationToken ct);
}

public interface IAuditLogger
{
    Task LogAsync(AuditCategory category, string action, string? entityType, string? entityId, string? summary, CancellationToken ct);
}

public interface INotificationService
{
    /// <summary>Queues an in-app notification; saved with the caller's next SaveChanges.</summary>
    void Add(Guid userId, NotificationType type, string title, string? body, string? link);
}

public interface IFileStorage
{
    /// <summary>Validates and stores an image (jpg, png, webp; max 2 MB) and returns its public URL.</summary>
    Task<string> SaveImageAsync(Stream content, string fileName, string folder, CancellationToken ct);
    Task DeleteAsync(string? url, CancellationToken ct);
}

public sealed record ExportColumn<T>(string Header, Func<T, object?> Value);

public sealed record ExportFile(byte[] Content, string ContentType, string FileName);

public interface IExportService
{
    byte[] ToCsv<T>(IEnumerable<T> rows, IReadOnlyList<ExportColumn<T>> columns);
    byte[] ToExcel<T>(string sheetName, IEnumerable<T> rows, IReadOnlyList<ExportColumn<T>> columns);
}

/// <summary>Reads a CSV or Excel file into rows keyed by header name (case-insensitive).</summary>
public interface ITabularFileReader
{
    IReadOnlyList<IReadOnlyDictionary<string, string?>> Read(Stream content, string fileName);
}
