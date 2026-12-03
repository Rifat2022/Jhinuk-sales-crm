using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Jhinuk.Application.Crm.Import;

public sealed record LeadImportRow(
    string? Name, string? BusinessName, string? PageUrl, string? Website, string? Phone, string? WhatsApp, string? Email,
    string? Address, string? City, string? Category, long? Followers, long? Likes, int? Posts, decimal? Rating, string? Notes,
    string? ExternalId, string? RawJson)
{
    public string? DisplayName => Name ?? BusinessName;
}

/// <summary>
/// Maps scraped records (Apify datasets) and spreadsheet rows to leads. Each preset lists candidate field paths for
/// the popular Apify actors; "generic" also understands common spreadsheet headers in English and Bangla.
/// </summary>
public static class LeadFieldMapper
{
    public static readonly IReadOnlyList<string> Presets = ["facebook-pages", "instagram-profiles", "google-maps", "tiktok-profiles", "generic"];

    private sealed record Paths(
        string[] Name, string[] Business, string[] Page, string[] Website, string[] Phone, string[] WhatsApp, string[] Email,
        string[] Address, string[] City, string[] Category, string[] Followers, string[] Likes, string[] Posts, string[] Rating,
        string[] Notes, string[] Id);

    private static readonly Paths Generic = new(
        Name: ["name", "fullname", "full name", "contact", "contact name", "customer", "customer name", "নাম", "ownername"],
        Business: ["business", "business name", "businessname", "company", "page", "page name", "pagename", "shop", "title", "পেজ"],
        Page: ["page link", "pagelink", "page url", "pageurl", "facebook", "facebookurl", "profile", "profileurl", "url", "link", "instagram", "tiktok"],
        Website: ["website", "web", "site", "externalurl", "domain"],
        Phone: ["phone", "mobile", "phone number", "phonenumber", "mobile number", "contact number", "number", "মোবাইল", "ফোন"],
        WhatsApp: ["whatsapp", "whatsapp number"],
        Email: ["email", "e-mail", "email address", "emails"],
        Address: ["address", "location", "full address", "street", "ঠিকানা"],
        City: ["city", "district", "area", "শহর", "জেলা"],
        Category: ["category", "categories", "industry", "type", "niche"],
        Followers: ["followers", "followerscount", "followers count", "fans", "subscribers"],
        Likes: ["likes", "likescount", "page likes"],
        Posts: ["posts", "postscount", "posts count", "videos", "post count"],
        Rating: ["rating", "score", "totalscore", "stars"],
        Notes: ["notes", "note", "remarks", "comment", "description", "bio", "about", "intro"],
        Id: ["id", "externalid"]);

    private static readonly Dictionary<string, Paths> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        ["facebook-pages"] = new(
            Name: ["contactName", "ownerName"],
            Business: ["title", "pageName", "name"],
            Page: ["pageUrl", "facebookUrl", "url"],
            Website: ["website", "websites"],
            Phone: ["phone", "phoneNumber", "phones"],
            WhatsApp: ["whatsapp", "whatsappNumber"],
            Email: ["email", "emails"],
            Address: ["address", "location"],
            City: ["city"],
            Category: ["categories", "category"],
            Followers: ["followers", "followersCount"],
            Likes: ["likes", "likesCount"],
            Posts: ["postsCount"],
            Rating: ["rating", "ratingOverall"],
            Notes: ["intro", "info", "about"],
            Id: ["pageId", "facebookId", "id"]),
        ["instagram-profiles"] = new(
            Name: ["fullName"],
            Business: ["username"],
            Page: ["url", "inputUrl", "profileUrl"],
            Website: ["externalUrl", "website"],
            Phone: ["businessPhoneNumber", "publicPhoneNumber", "contactPhoneNumber", "phone"],
            WhatsApp: ["whatsappNumber"],
            Email: ["businessEmail", "publicEmail", "email"],
            Address: ["businessAddress.street_address", "address"],
            City: ["businessAddress.city_name", "city"],
            Category: ["businessCategoryName", "category"],
            Followers: ["followersCount", "followers"],
            Likes: [],
            Posts: ["postsCount", "posts"],
            Rating: [],
            Notes: ["biography", "bio"],
            Id: ["id", "pk"]),
        ["google-maps"] = new(
            Name: [],
            Business: ["title", "name"],
            Page: ["url", "placeUrl"],
            Website: ["website"],
            Phone: ["phone", "phoneUnformatted", "phones"],
            WhatsApp: [],
            Email: ["emails", "email"],
            Address: ["address", "street"],
            City: ["city", "neighborhood"],
            Category: ["categoryName", "categories"],
            Followers: ["reviewsCount"],
            Likes: [],
            Posts: [],
            Rating: ["totalScore", "rating"],
            Notes: ["description"],
            Id: ["placeId", "cid"]),
        ["tiktok-profiles"] = new(
            Name: ["authorMeta.nickName", "nickName", "nickname"],
            Business: ["authorMeta.name", "uniqueId", "name"],
            Page: ["authorMeta.profileUrl", "profileUrl", "url"],
            Website: ["authorMeta.bioLink", "bioLink"],
            Phone: [],
            WhatsApp: [],
            Email: ["email"],
            Address: [],
            City: ["locationCreated"],
            Category: [],
            Followers: ["authorMeta.fans", "fans", "followerCount"],
            Likes: ["authorMeta.heart", "heart", "heartCount"],
            Posts: ["authorMeta.video", "video", "videoCount"],
            Rating: [],
            Notes: ["authorMeta.signature", "signature"],
            Id: ["authorMeta.id", "id"])
    };

    public static LeadImportRow Map(string preset, JsonObject item)
    {
        var paths = Known.GetValueOrDefault(preset) ?? Generic;
        // Known actor fields first, then the generic spreadsheet-style names as a fallback.
        string? Pick(Func<Paths, string[]> field) =>
            FirstText(item, field(paths)) ?? (ReferenceEquals(paths, Generic) ? null : FirstText(item, field(Generic)));

        var row = new LeadImportRow(
            Pick(p => p.Name), Pick(p => p.Business), Pick(p => p.Page), Pick(p => p.Website), CleanPhone(Pick(p => p.Phone)),
            CleanPhone(Pick(p => p.WhatsApp)), Pick(p => p.Email), Pick(p => p.Address), Pick(p => p.City), Pick(p => p.Category),
            ToLong(Pick(p => p.Followers)), ToLong(Pick(p => p.Likes)), (int?)ToLong(Pick(p => p.Posts)), ToDecimal(Pick(p => p.Rating)),
            Truncate(Pick(p => p.Notes), 2000), Pick(p => p.Id), item.ToJsonString());

        // TikTok/Instagram profile links are often missing but can be built from the handle.
        if (row.PageUrl is null && row.BusinessName is { } handle && !handle.Contains(' '))
            row = preset switch
            {
                "instagram-profiles" => row with { PageUrl = $"https://www.instagram.com/{handle}" },
                "tiktok-profiles" => row with { PageUrl = $"https://www.tiktok.com/@{handle.TrimStart('@')}" },
                _ => row
            };
        return row;
    }

    /// <summary>Maps a spreadsheet row (header → value). Keys are matched case- and space-insensitively.</summary>
    public static LeadImportRow MapRow(IReadOnlyDictionary<string, string?> row)
    {
        var obj = new JsonObject();
        foreach (var (key, value) in row)
            if (!string.IsNullOrWhiteSpace(value)) obj[NormalizeKey(key)] = value.Trim();
        return Map("generic", obj) with { RawJson = null };
    }

    private static string NormalizeKey(string key) => key.Trim().ToLowerInvariant().Replace("_", " ").Replace("-", " ");

    private static string? FirstText(JsonObject item, IEnumerable<string> candidates)
    {
        foreach (var path in candidates)
        {
            var node = Resolve(item, path) ?? Resolve(item, NormalizeKey(path)) ?? Resolve(item, NormalizeKey(path).Replace(" ", ""));
            var text = AsText(node);
            if (!string.IsNullOrWhiteSpace(text)) return text.Trim();
        }
        return null;
    }

    private static JsonNode? Resolve(JsonObject item, string path)
    {
        JsonNode? current = item;
        foreach (var part in path.Split('.'))
        {
            if (current is JsonArray array) current = array.FirstOrDefault();
            if (current is not JsonObject obj) return null;
            var match = obj.FirstOrDefault(p => string.Equals(p.Key, part, StringComparison.OrdinalIgnoreCase));
            current = match.Value;
            if (current is null) return null;
        }
        return current;
    }

    private static string? AsText(JsonNode? node) => node switch
    {
        null => null,
        JsonArray array => string.Join(", ", array.Select(AsText).Where(t => !string.IsNullOrWhiteSpace(t)).Take(5)),
        JsonObject obj => obj["url"]?.ToString() ?? obj["name"]?.ToString() ?? obj["title"]?.ToString(),
        JsonValue value when value.GetValueKind() == JsonValueKind.String => value.GetValue<string>(),
        JsonValue value => value.ToJsonString(),
        _ => null
    };

    private static string? CleanPhone(string? phone) =>
        phone is null ? null : Truncate(phone.Split([',', '/', ';'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim(), 40);

    private static long? ToLong(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim().ToUpperInvariant().Replace(",", "").Replace(" ", "");
        var multiplier = t.EndsWith('K') ? 1_000m : t.EndsWith('M') ? 1_000_000m : t.EndsWith('B') ? 1_000_000_000m : 1m;
        if (multiplier != 1m) t = t[..^1];
        return decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? (long)(v * multiplier) : null;
    }

    private static decimal? ToDecimal(string? text) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? Math.Clamp(Math.Round(v, 1), 0, 5) : null;

    private static string? Truncate(string? text, int max) => text is null ? null : text.Length <= max ? text : text[..max];
}
