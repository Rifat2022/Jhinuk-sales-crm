using System.Net.Http.Json;
using System.Text.Json;
using Jhinuk.Application.Admin;
using Jhinuk.Application.Auth;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Settings;
using Jhinuk.Domain.Common;
using Jhinuk.Domain.Identity;
using Jhinuk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jhinuk.Infrastructure.Identity;

/// <summary>
/// Checks that the device session behind an access token is still active, so signing a device out (by the user or an
/// admin) takes effect within a minute instead of when the access token expires.
/// </summary>
public sealed class SessionValidator(IServiceScopeFactory scopes, IMemoryCache cache, TimeProvider clock)
{
    public async Task<bool> IsActiveAsync(Guid sessionId, CancellationToken ct) =>
        await cache.GetOrCreateAsync($"session:{sessionId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var now = clock.GetUtcNow();
            return await db.UserSessions.AnyAsync(s => s.Id == sessionId && s.RevokedAt == null && s.ExpiresAt > now, ct);
        });

    public void Invalidate(Guid sessionId) => cache.Remove($"session:{sessionId}");
}

public sealed class UserAccountManager(UserManager<ApplicationUser> users, ApplicationDbContext db, IPermissionService permissions)
    : IUserAccountManager
{
    public async Task<ApplicationUser> CreateAsync(ApplicationUser user, string password, IEnumerable<string> roles, CancellationToken ct)
    {
        await EnsureRolesExistAsync(roles, ct);
        AuthService.EnsureSucceeded(await users.CreateAsync(user, password));
        AuthService.EnsureSucceeded(await users.AddToRolesAsync(user, roles.Distinct()));
        return user;
    }

    public async Task SetEmailAndPhoneAsync(ApplicationUser user, string? email, string? phone, CancellationToken ct)
    {
        var normalizedPhone = ContactNormalizer.Phone(phone);
        email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        if (email is not null && await db.Users.AnyAsync(u => u.Id != user.Id && u.NormalizedEmail == email.ToUpperInvariant(), ct))
            throw RequestValidationException.For("email", "Another account already uses this email.");
        if (normalizedPhone is not null && await db.Users.AnyAsync(u => u.Id != user.Id && u.PhoneNumber == normalizedPhone, ct))
            throw RequestValidationException.For("phone", "Another account already uses this mobile number.");
        if (email is null && normalizedPhone is null)
            throw RequestValidationException.For("email", "Enter an email address or a mobile number.");

        if (user.Email != email)
        {
            user.Email = email;
            user.NormalizedEmail = email?.ToUpperInvariant();
            user.EmailConfirmed = false;
        }
        if (user.PhoneNumber != normalizedPhone)
        {
            user.PhoneNumber = normalizedPhone;
            user.PhoneNumberConfirmed = false;
        }
        user.UserName = email ?? normalizedPhone;
        user.NormalizedUserName = user.UserName!.ToUpperInvariant();
    }

    public async Task SetRolesAsync(ApplicationUser user, IEnumerable<string> roles, CancellationToken ct)
    {
        var wanted = roles.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        await EnsureRolesExistAsync(wanted, ct);
        var current = await users.GetRolesAsync(user);
        AuthService.EnsureSucceeded(await users.RemoveFromRolesAsync(user, current.Except(wanted, StringComparer.OrdinalIgnoreCase)));
        AuthService.EnsureSucceeded(await users.AddToRolesAsync(user, wanted.Except(current, StringComparer.OrdinalIgnoreCase)));
        permissions.Invalidate(user.Id);
    }

    public async Task ResetPasswordAsync(ApplicationUser user, string newPassword, CancellationToken ct)
    {
        var token = await users.GeneratePasswordResetTokenAsync(user);
        AuthService.EnsureSucceeded(await users.ResetPasswordAsync(user, token, newPassword));
    }

    public Task<bool> IsLockedOutAsync(ApplicationUser user) => users.IsLockedOutAsync(user);

    public async Task UnlockAsync(ApplicationUser user)
    {
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
    }

    private async Task EnsureRolesExistAsync(IEnumerable<string> roles, CancellationToken ct)
    {
        foreach (var role in roles)
            if (!await db.Roles.AnyAsync(r => r.NormalizedName == role.ToUpperInvariant(), ct))
                throw RequestValidationException.For("roles", $"Role '{role}' does not exist.");
    }
}

/// <summary>
/// Validates tokens obtained by the client SDKs: a Google ID token (Google Identity Services on the web, the Google
/// sign-in plugin in the Android app) or a Facebook user access token. No server-side redirect flow is needed, so
/// the same endpoint works for the browser and the Capacitor app.
/// </summary>
public sealed class ExternalTokenValidator(HttpClient http, ISettingsService settings, ILogger<ExternalTokenValidator> logger)
    : IExternalTokenValidator
{
    public async Task<ExternalIdentity> ValidateAsync(string provider, string token, CancellationToken ct)
    {
        var social = await settings.GetAsync<SocialLoginSettings>(ct);
        try
        {
            return provider switch
            {
                "Google" when social.GoogleEnabled => await GoogleAsync(token, social, ct),
                "Facebook" when social.FacebookEnabled => await FacebookAsync(token, social, ct),
                _ => throw new UnauthorizedException("auth.provider_disabled", $"{provider} sign-in is not enabled.")
            };
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "{Provider} token validation failed", provider);
            throw new ServiceUnavailableException("auth.provider_unreachable", $"Could not reach {provider}. Please try again.");
        }
    }

    private async Task<ExternalIdentity> GoogleAsync(string idToken, SocialLoginSettings social, CancellationToken ct)
    {
        using var response = await http.GetAsync($"https://oauth2.googleapis.com/tokeninfo?id_token={Uri.EscapeDataString(idToken)}", ct);
        if (!response.IsSuccessStatusCode) throw new UnauthorizedException("auth.external_invalid", "Google sign-in failed. Please try again.");
        var info = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        var audience = info.GetProperty("aud").GetString();
        var allowed = (social.GoogleClientIds ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var issuer = info.TryGetProperty("iss", out var iss) ? iss.GetString() : null;
        if (!allowed.Contains(audience) || issuer is not ("accounts.google.com" or "https://accounts.google.com"))
            throw new UnauthorizedException("auth.external_invalid", "This Google token was not issued for this app.");

        return new ExternalIdentity("Google", info.GetProperty("sub").GetString()!, Str(info, "email"), Str(info, "name"), Str(info, "picture"),
            Str(info, "email_verified") is "true");
    }

    private async Task<ExternalIdentity> FacebookAsync(string accessToken, SocialLoginSettings social, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(social.FacebookAppId) || string.IsNullOrWhiteSpace(social.FacebookAppSecret))
            throw new UnauthorizedException("auth.provider_disabled", "Facebook sign-in is not configured.");

        var appToken = $"{social.FacebookAppId}|{social.FacebookAppSecret}";
        var debug = await http.GetFromJsonAsync<JsonElement>(
            $"https://graph.facebook.com/debug_token?input_token={Uri.EscapeDataString(accessToken)}&access_token={Uri.EscapeDataString(appToken)}", ct);
        var data = debug.GetProperty("data");
        if (!data.GetProperty("is_valid").GetBoolean() || data.GetProperty("app_id").GetString() != social.FacebookAppId)
            throw new UnauthorizedException("auth.external_invalid", "Facebook sign-in failed. Please try again.");

        var me = await http.GetFromJsonAsync<JsonElement>(
            $"https://graph.facebook.com/me?fields=id,name,email,picture.type(large)&access_token={Uri.EscapeDataString(accessToken)}", ct);
        var picture = me.TryGetProperty("picture", out var p) ? p.GetProperty("data").GetProperty("url").GetString() : null;
        // Facebook only returns confirmed email addresses.
        return new ExternalIdentity("Facebook", me.GetProperty("id").GetString()!, Str(me, "email"), Str(me, "name"), picture, Str(me, "email") is not null);
    }

    private static string? Str(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString() : null;
}
