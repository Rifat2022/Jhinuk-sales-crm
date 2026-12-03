using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Domain.Platform;

namespace Jhinuk.Application.Settings;

public interface ISettingsService
{
    Task<T> GetAsync<T>(CancellationToken ct) where T : SettingsGroup, new();
    /// <summary>Returns the group as JSON with secret values masked.</summary>
    Task<JsonObject> GetMaskedAsync(string group, CancellationToken ct);
    /// <summary>Updates a group. Masked secret values in <paramref name="values"/> keep the stored secret.</summary>
    Task UpdateAsync(string group, JsonObject values, CancellationToken ct);
}

public sealed class SettingsService(IApplicationDbContext db, IMemoryCache cache, TimeProvider clock, ICurrentUser currentUser)
    : ISettingsService
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string CacheKey(string group) => $"settings:{group.ToLowerInvariant()}";

    public async Task<T> GetAsync<T>(CancellationToken ct) where T : SettingsGroup, new()
    {
        var group = SettingGroupRegistry.NameOf<T>();
        return (T)await GetTypedAsync(group, typeof(T), ct);
    }

    public async Task<JsonObject> GetMaskedAsync(string group, CancellationToken ct)
    {
        var type = ResolveType(group);
        var value = await GetTypedAsync(group, type, ct);
        var node = JsonSerializer.SerializeToNode(value, type, Json)!.AsObject();
        foreach (var property in SecretProperties(type))
        {
            var name = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            var hasValue = !string.IsNullOrEmpty(property.GetValue(value) as string);
            node[name] = hasValue ? SettingsGroup.SecretMask : null;
        }
        return node;
    }

    public async Task UpdateAsync(string group, JsonObject values, CancellationToken ct)
    {
        var type = ResolveType(group);
        var current = await GetTypedAsync(group, type, ct);

        object updated;
        try
        {
            updated = values.Deserialize(type, Json) ?? throw new JsonException();
        }
        catch (JsonException ex)
        {
            throw RequestValidationException.For("settings", $"Invalid settings payload: {ex.Message}");
        }

        // Keep existing secrets when the client sends back the mask (or nothing).
        foreach (var property in SecretProperties(type))
        {
            var incoming = property.GetValue(updated) as string;
            if (incoming is null || incoming == SettingsGroup.SecretMask)
                property.SetValue(updated, property.GetValue(current));
        }

        SettingsValidator.Validate(updated);

        var json = JsonSerializer.Serialize(updated, type, Json);
        var entity = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == group, ct);
        if (entity is null)
        {
            entity = new AppSetting { Key = NormalizeGroup(group) };
            db.AppSettings.Add(entity);
        }

        entity.Value = json;
        entity.UpdatedAt = clock.GetUtcNow();
        entity.UpdatedBy = currentUser.UserId;
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKey(group));
    }

    private async Task<object> GetTypedAsync(string group, Type type, CancellationToken ct)
    {
        return (await cache.GetOrCreateAsync(CacheKey(group), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            var normalized = NormalizeGroup(group);
            var row = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == normalized, ct);
            if (row is null) return Activator.CreateInstance(type)!;
            try
            {
                return JsonSerializer.Deserialize(row.Value, type, Json) ?? Activator.CreateInstance(type)!;
            }
            catch (JsonException)
            {
                // Corrupt or outdated settings JSON: fall back to defaults rather than breaking the app.
                return Activator.CreateInstance(type)!;
            }
        }))!;
    }

    private static Type ResolveType(string group) =>
        SettingGroupRegistry.Groups.TryGetValue(group, out var type)
            ? type
            : throw new NotFoundException("Settings group", group);

    private static string NormalizeGroup(string group) =>
        SettingGroupRegistry.Groups.Keys.First(k => k.Equals(group, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<PropertyInfo> SecretProperties(Type type) =>
        type.GetProperties().Where(p => p.GetCustomAttribute<SecretSettingAttribute>() is not null);
}

