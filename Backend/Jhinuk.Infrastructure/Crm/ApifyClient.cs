using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Crm.Import;
using Jhinuk.Application.Settings;
using Microsoft.Extensions.Logging;

namespace Jhinuk.Infrastructure.Crm;

/// <summary>Minimal Apify REST client (v2): start an actor run, read its status and download dataset items.</summary>
public sealed class ApifyClient(HttpClient http, ISettingsService settings, ILogger<ApifyClient> logger) : IApifyClient
{
    public async Task<ApifyRunInfo> StartRunAsync(string actorId, JsonObject? input, CancellationToken ct)
    {
        // Actor ids use "~" instead of "/" in API paths (apify/facebook-pages-scraper → apify~facebook-pages-scraper).
        var path = $"acts/{Uri.EscapeDataString(actorId.Replace('/', '~'))}/runs";
        using var request = await CreateAsync(HttpMethod.Post, path, ct);
        request.Content = JsonContent.Create(input ?? new JsonObject());
        return ParseRun(await SendAsync(request, ct));
    }

    public async Task<ApifyRunInfo> GetRunAsync(string runId, CancellationToken ct)
    {
        using var request = await CreateAsync(HttpMethod.Get, $"actor-runs/{Uri.EscapeDataString(runId)}", ct);
        return ParseRun(await SendAsync(request, ct));
    }

    public async Task<IReadOnlyList<JsonObject>> GetDatasetItemsAsync(string datasetId, int limit, CancellationToken ct)
    {
        using var request = await CreateAsync(HttpMethod.Get, $"datasets/{Uri.EscapeDataString(datasetId)}/items?clean=true&format=json&limit={limit}", ct);
        var node = await SendAsync(request, ct);
        return node is JsonArray array ? array.OfType<JsonObject>().ToList() : [];
    }

    private async Task<HttpRequestMessage> CreateAsync(HttpMethod method, string path, CancellationToken ct)
    {
        var cfg = await settings.GetAsync<ApifySettings>(ct);
        if (string.IsNullOrWhiteSpace(cfg.ApiToken))
            throw new ServiceUnavailableException("apify.not_configured", "Add the Apify API token in Settings → Apify first.");
        var request = new HttpRequestMessage(method, $"{cfg.BaseUrl.TrimEnd('/')}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cfg.ApiToken);
        return request;
    }

    private async Task<JsonNode?> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            using var response = await http.SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode) return JsonNode.Parse(body);

            logger.LogWarning("Apify returned {Status}: {Body}", (int)response.StatusCode, body.Length > 500 ? body[..500] : body);
            var message = TryMessage(body) ?? response.ReasonPhrase;
            throw response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => new ServiceUnavailableException("apify.unauthorized", "The Apify API token is not valid."),
                HttpStatusCode.NotFound => new ServiceUnavailableException("apify.not_found", $"Apify could not find it: {message}"),
                _ => new ServiceUnavailableException("apify.error", $"Apify error: {message}")
            };
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Apify unreachable");
            throw new ServiceUnavailableException("apify.unreachable", "Could not reach Apify. Please try again.");
        }
    }

    private static ApifyRunInfo ParseRun(JsonNode? node)
    {
        var data = node?["data"] ?? throw new ServiceUnavailableException("apify.error", "Unexpected response from Apify.");
        return new ApifyRunInfo(data["id"]!.GetValue<string>(), data["status"]?.GetValue<string>() ?? "UNKNOWN", data["defaultDatasetId"]?.GetValue<string>());
    }

    private static string? TryMessage(string body)
    {
        try { return JsonNode.Parse(body)?["error"]?["message"]?.GetValue<string>(); }
        catch (JsonException) { return null; }
    }
}
