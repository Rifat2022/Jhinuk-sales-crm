using System.Net;
using System.Security.Cryptography;
using System.Text;
using Jhinuk.Application.Account;
using Jhinuk.Application.Auth;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Settings;
using Jhinuk.Domain.Common;
using Jhinuk.Domain.Identity;
using Jhinuk.Domain.Platform;
using Jhinuk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Jhinuk.Infrastructure.Identity;

/// <summary>
/// The identity server of the app: password, mobile OTP and Google/Facebook sign-in, JWT access tokens and rotating
/// refresh tokens bound to a device session. Every attempt is written to the login history.
/// </summary>
public sealed class AuthService(
    UserManager<ApplicationUser> users,
    ApplicationDbContext db,
    TokenService tokens,
    IPermissionService permissions,
    ISettingsService settings,
    IEmailSender email,
    ISmsSender sms,
    IGeoLocator geo,
    IExternalTokenValidator externalTokens,
    SessionValidator sessions,
    IAuditLogger audit,
    ICurrentUser currentUser,
    IOptions<AppUrlOptions> urls,
    IHostEnvironment environment,
    TimeProvider clock,
    ILogger<AuthService> logger) : IAuthService
{
    private const string InvalidCredentials = "Invalid email/mobile or password.";
    private const int RefreshReuseGraceSeconds = 30;

    // ---------------------------------------------------------------- password

    public async Task<AuthResult> LoginAsync(string login, string password, CancellationToken ct)
    {
        var security = await settings.GetAsync<SecuritySettings>(ct);
        var user = await FindByLoginAsync(login, ct);
        if (user is null)
        {
            await RecordAsync(null, login, false, "unknown_user", "Password", null, ct);
            throw new UnauthorizedException("auth.invalid_credentials", InvalidCredentials);
        }

        await EnsureCanSignInAsync(user, login, "Password", ct);

        if (!await users.CheckPasswordAsync(user, password))
        {
            await users.AccessFailedAsync(user);
            if (user.AccessFailedCount >= security.MaxFailedLoginAttempts)
            {
                await users.SetLockoutEndDateAsync(user, clock.GetUtcNow().AddMinutes(security.LockoutMinutes));
                await users.ResetAccessFailedCountAsync(user);
                await audit.LogAsync(AuditCategory.Security, "Auth.LockedOut", nameof(ApplicationUser), user.Id.ToString(),
                    $"Locked after {security.MaxFailedLoginAttempts} failed attempts", ct);
            }
            await RecordAsync(user.Id, login, false, "bad_password", "Password", null, ct);
            throw new UnauthorizedException("auth.invalid_credentials", InvalidCredentials);
        }

        await users.ResetAccessFailedCountAsync(user);
        return await SignInAsync(user, login, "Password", ct);
    }

    public async Task<AuthResult> RegisterCustomerAsync(string fullName, string? emailAddress, string? phone, string password, CancellationToken ct)
    {
        var security = await settings.GetAsync<SecuritySettings>(ct);
        if (!security.AllowCustomerSelfRegistration)
            throw new ForbiddenAccessException("Self registration is turned off. Please ask an administrator for an account.");
        ValidatePassword(password, security);

        var normalizedPhone = ContactNormalizer.Phone(phone);
        if (!string.IsNullOrWhiteSpace(emailAddress) && await users.FindByEmailAsync(emailAddress.Trim()) is not null)
            throw new ConflictException("auth.email_taken", "An account with this email already exists. Please sign in.");
        if (normalizedPhone is not null && await db.Users.AnyAsync(u => u.PhoneNumber == normalizedPhone, ct))
            throw new ConflictException("auth.phone_taken", "An account with this mobile number already exists. Please sign in.");

        var user = new ApplicationUser
        {
            UserName = UserNameFor(emailAddress, normalizedPhone), Email = emailAddress?.Trim(), PhoneNumber = normalizedPhone,
            FullName = fullName.Trim(), UserType = UserType.Customer, CreatedAt = clock.GetUtcNow()
        };
        EnsureSucceeded(await users.CreateAsync(user, password));
        EnsureSucceeded(await users.AddToRoleAsync(user, Roles.Customer));
        await audit.LogAsync(AuditCategory.Security, "Auth.Registered", nameof(ApplicationUser), user.Id.ToString(), user.FullName, ct);
        return await SignInAsync(user, emailAddress ?? normalizedPhone!, "Registration", ct);
    }

    // ---------------------------------------------------------------- mobile OTP

    public async Task<OtpChallengeDto> RequestLoginOtpAsync(string phone, CancellationToken ct)
    {
        var security = await settings.GetAsync<SecuritySettings>(ct);
        if (!security.OtpLoginEnabled) throw new ForbiddenAccessException("Mobile OTP sign-in is turned off.");
        var normalized = ContactNormalizer.Phone(phone) ?? throw RequestValidationException.For("phone", "Enter a valid mobile number.");

        var exists = await db.Users.AnyAsync(u => u.PhoneNumber == normalized, ct);
        if (!exists && !security.AllowCustomerSelfRegistration)
        {
            await RecordAsync(null, normalized, false, "unknown_user", "Otp", null, ct);
            throw new UnauthorizedException("auth.unknown_phone", "No account uses this mobile number. Please contact your administrator.");
        }
        return await SendOtpAsync(normalized, OtpPurpose.Login, security, ct);
    }

    public async Task<AuthResult> VerifyLoginOtpAsync(string phone, string code, string? fullName, CancellationToken ct)
    {
        var security = await settings.GetAsync<SecuritySettings>(ct);
        var normalized = ContactNormalizer.Phone(phone) ?? throw RequestValidationException.For("phone", "Enter a valid mobile number.");
        if (!await VerifyOtpAsync(normalized, OtpPurpose.Login, code, security, ct))
        {
            await RecordAsync(null, normalized, false, "bad_otp", "Otp", null, ct);
            throw new UnauthorizedException("auth.invalid_otp", "The code is wrong or has expired.");
        }

        var user = await db.Users.FirstOrDefaultAsync(u => u.PhoneNumber == normalized, ct);
        if (user is null)
        {
            if (!security.AllowCustomerSelfRegistration) throw new UnauthorizedException("auth.unknown_phone", "No account uses this mobile number.");
            user = new ApplicationUser
            {
                UserName = normalized, PhoneNumber = normalized, PhoneNumberConfirmed = true, UserType = UserType.Customer,
                FullName = string.IsNullOrWhiteSpace(fullName) ? normalized : fullName.Trim(), CreatedAt = clock.GetUtcNow()
            };
            EnsureSucceeded(await users.CreateAsync(user));
            EnsureSucceeded(await users.AddToRoleAsync(user, Roles.Customer));
        }
        else if (!user.PhoneNumberConfirmed)
        {
            user.PhoneNumberConfirmed = true;
            await users.UpdateAsync(user);
        }

        await EnsureCanSignInAsync(user, normalized, "Otp", ct);
        return await SignInAsync(user, normalized, "Otp", ct);
    }

    // ---------------------------------------------------------------- Google / Facebook

    public async Task<AuthResult> ExternalLoginAsync(string provider, string token, CancellationToken ct)
    {
        var identity = await externalTokens.ValidateAsync(provider, token, ct);
        var security = await settings.GetAsync<SecuritySettings>(ct);

        var user = await users.FindByLoginAsync(identity.Provider, identity.ProviderKey);
        if (user is null)
        {
            if (!string.IsNullOrWhiteSpace(identity.Email))
            {
                user = await users.FindByEmailAsync(identity.Email);
                if (user is not null && !identity.EmailVerified)
                    throw new UnauthorizedException("auth.external_unverified",
                        $"Your {provider} email is not verified. Please sign in with your password instead.");
            }

            if (user is null)
            {
                if (!security.AllowCustomerSelfRegistration || string.IsNullOrWhiteSpace(identity.Email))
                {
                    await RecordAsync(null, identity.Email ?? provider, false, "unknown_user", provider, null, ct);
                    throw new UnauthorizedException("auth.external_no_account",
                        $"No account is linked to this {provider} account. Please ask your administrator to add you.");
                }
                user = new ApplicationUser
                {
                    UserName = identity.Email, Email = identity.Email, EmailConfirmed = identity.EmailVerified,
                    FullName = identity.FullName ?? identity.Email, AvatarUrl = identity.AvatarUrl, UserType = UserType.Customer,
                    CreatedAt = clock.GetUtcNow()
                };
                EnsureSucceeded(await users.CreateAsync(user));
                EnsureSucceeded(await users.AddToRoleAsync(user, Roles.Customer));
            }
            EnsureSucceeded(await users.AddLoginAsync(user, new UserLoginInfo(identity.Provider, identity.ProviderKey, identity.Provider)));
            await audit.LogAsync(AuditCategory.Security, "Auth.ExternalLinked", nameof(ApplicationUser), user.Id.ToString(), provider, ct);
        }

        if (user.AvatarUrl is null && identity.AvatarUrl is not null) user.AvatarUrl = identity.AvatarUrl;
        await EnsureCanSignInAsync(user, identity.Email ?? provider, provider, ct);
        return await SignInAsync(user, identity.Email ?? user.Email ?? provider, provider, ct);
    }

    // ---------------------------------------------------------------- tokens & sessions

    public async Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var hash = TokenService.Hash(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
                     ?? throw new UnauthorizedException("auth.invalid_refresh_token", "Your session is invalid. Please sign in again.");
        var session = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == stored.SessionId, ct)
                      ?? throw new UnauthorizedException("auth.invalid_refresh_token", "Your session is invalid. Please sign in again.");

        // Two tabs refreshing at the same moment present the same token; a token rotated seconds ago is a benign race.
        var benignRace = stored.RevokedReason == "rotated" && stored.RevokedAt > now.AddSeconds(-RefreshReuseGraceSeconds);
        if (stored.RevokedAt is not null && !benignRace)
        {
            if (stored.RevokedReason == "rotated")
            {
                // A rotated token was replayed: assume theft and end the whole device session.
                await RevokeSessionsAsync(session.UserId, session.Id, "refresh_token_reuse", ct);
                await audit.LogAsync(AuditCategory.Security, "Auth.RefreshTokenReuse", nameof(ApplicationUser), session.UserId.ToString(),
                    $"Session {session.Id} revoked", ct);
            }
            throw new UnauthorizedException("auth.session_ended", "Your session has ended. Please sign in again.");
        }
        if (!session.IsActive(now) || stored.ExpiresAt <= now)
            throw new UnauthorizedException("auth.session_ended", "Your session has ended. Please sign in again.");

        var user = await users.FindByIdAsync(session.UserId.ToString());
        if (user is null || !user.IsActive || await users.IsLockedOutAsync(user))
            throw new UnauthorizedException("auth.account_disabled", "This account is not available.");

        if (!benignRace)
        {
            stored.RevokedAt = now;
            stored.RevokedReason = "rotated";
        }
        session.LastSeenAt = now;
        if (currentUser.IpAddress is { } ip) session.IpAddress = ip;
        user.LastSeenAt = now;
        return await IssueAsync(user, session, ct);
    }

    public async Task LogoutAsync(string? refreshToken, Guid? sessionId, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(refreshToken))
        {
            var hash = TokenService.Hash(refreshToken);
            sessionId ??= await db.RefreshTokens.Where(t => t.TokenHash == hash).Select(t => (Guid?)t.SessionId).FirstOrDefaultAsync(ct);
        }
        if (sessionId is not { } id) return;
        var userId = await db.UserSessions.Where(s => s.Id == id).Select(s => (Guid?)s.UserId).FirstOrDefaultAsync(ct);
        if (userId is not null) await RevokeSessionsAsync(userId.Value, id, "logout", ct);
    }

    public async Task RevokeSessionsAsync(Guid userId, Guid? sessionId, string reason, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var query = db.UserSessions.Where(s => s.UserId == userId && s.RevokedAt == null);
        if (sessionId is { } id) query = query.Where(s => s.Id == id);
        var ids = await query.Select(s => s.Id).ToListAsync(ct);
        if (ids.Count == 0) return;

        await db.UserSessions.Where(s => ids.Contains(s.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now).SetProperty(x => x.RevokedReason, reason), ct);
        await db.RefreshTokens.Where(t => ids.Contains(t.SessionId) && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now).SetProperty(x => x.RevokedReason, reason), ct);
        ids.ForEach(sessions.Invalidate);
    }

    // ---------------------------------------------------------------- password recovery

    public async Task<OtpChallengeDto?> ForgotPasswordAsync(string login, CancellationToken ct)
    {
        var user = await FindByLoginAsync(login, ct);
        if (user is null || !user.IsActive) return null; // do not reveal whether the account exists

        if (login.Contains('@'))
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var link = $"{urls.Value.FrontendBaseUrl.TrimEnd('/')}/auth/reset-password?login={WebUtility.UrlEncode(user.Email)}&token={WebUtility.UrlEncode(token)}";
            await email.SendAsync(user.Email!, "Reset your password",
                $"""
                 <div style="font-family:Arial,sans-serif;max-width:520px;margin:auto;padding:24px">
                   <h2>Reset your password</h2>
                   <p>Hi {WebUtility.HtmlEncode(user.FullName)}, click the button to choose a new password. The link expires in 24 hours.</p>
                   <p><a href="{WebUtility.HtmlEncode(link)}" style="background:#0f766e;color:#fff;padding:10px 18px;border-radius:6px;text-decoration:none">Reset password</a></p>
                   <p style="color:#6b7280;font-size:12px">If you did not ask for this, ignore this email.</p>
                 </div>
                 """, ct);
            await audit.LogAsync(AuditCategory.Security, "Auth.PasswordResetRequested", nameof(ApplicationUser), user.Id.ToString(), "email", ct);
            return null;
        }

        var security = await settings.GetAsync<SecuritySettings>(ct);
        await audit.LogAsync(AuditCategory.Security, "Auth.PasswordResetRequested", nameof(ApplicationUser), user.Id.ToString(), "sms", ct);
        return await SendOtpAsync(user.PhoneNumber!, OtpPurpose.ResetPassword, security, ct);
    }

    public async Task ResetPasswordAsync(string login, string token, string newPassword, CancellationToken ct)
    {
        var security = await settings.GetAsync<SecuritySettings>(ct);
        ValidatePassword(newPassword, security);
        var user = await FindByLoginAsync(login, ct) ?? throw new ConflictException("auth.reset_invalid", "This reset code is invalid or has expired.");

        IdentityResult result;
        if (!login.Contains('@'))
        {
            if (!await VerifyOtpAsync(user.PhoneNumber!, OtpPurpose.ResetPassword, token, security, ct))
                throw new ConflictException("auth.reset_invalid", "This reset code is invalid or has expired.");
            result = await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), newPassword);
        }
        else result = await users.ResetPasswordAsync(user, token, newPassword);

        if (!result.Succeeded) throw new ConflictException("auth.reset_invalid", "This reset link is invalid or has expired.");
        await users.SetLockoutEndDateAsync(user, null);
        await RevokeSessionsAsync(user.Id, null, "password_reset", ct);
        await audit.LogAsync(AuditCategory.Security, "Auth.PasswordReset", nameof(ApplicationUser), user.Id.ToString(), null, ct);
    }

    public async Task ChangePasswordAsync(Guid userId, string? currentPassword, string newPassword, CancellationToken ct)
    {
        ValidatePassword(newPassword, await settings.GetAsync<SecuritySettings>(ct));
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw new NotFoundException("User", userId);
        var result = user.PasswordHash is null
            ? await users.AddPasswordAsync(user, newPassword) // OTP / social accounts setting a first password
            : await users.ChangePasswordAsync(user, currentPassword ?? string.Empty, newPassword);
        if (!result.Succeeded) throw RequestValidationException.For("currentPassword", "The current password is incorrect.");

        // Sign out every other device; the current one keeps working.
        var others = await db.UserSessions.Where(s => s.UserId == userId && s.RevokedAt == null && s.Id != currentUser.SessionId)
            .Select(s => s.Id).ToListAsync(ct);
        foreach (var id in others) await RevokeSessionsAsync(userId, id, "password_changed", ct);
        await audit.LogAsync(AuditCategory.Security, "Auth.PasswordChanged", nameof(ApplicationUser), user.Id.ToString(), null, ct);
    }

    // ---------------------------------------------------------------- profile

    public async Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct) ?? throw new NotFoundException("User", userId);
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == userId select r.Name!).ToListAsync(ct);
        var perms = await permissions.GetPermissionsAsync(userId, ct);
        var modules = await db.AppModules.AsNoTracking().Where(m => m.IsEnabled).OrderBy(m => m.SortOrder).Select(m => m.Code).ToListAsync(ct);
        return new CurrentUserDto(user.Id, user.Email, user.PhoneNumber, user.FullName, user.AvatarUrl, user.UserType, user.PreferredLanguage,
            user.EmailConfirmed, user.PhoneNumberConfirmed, user.PasswordHash is not null, ProfileCompletion.Calculate(user).Percent,
            roles, perms.Order().ToList(), modules);
    }

    public async Task<SocialLoginOptionsDto> GetLoginOptionsAsync(CancellationToken ct)
    {
        var social = await settings.GetAsync<SocialLoginSettings>(ct);
        var security = await settings.GetAsync<SecuritySettings>(ct);
        var googleClientId = social.GoogleClientIds?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return new SocialLoginOptionsDto(social.GoogleEnabled && googleClientId is not null, googleClientId,
            social.FacebookEnabled && !string.IsNullOrWhiteSpace(social.FacebookAppId), social.FacebookAppId,
            security.OtpLoginEnabled, security.AllowCustomerSelfRegistration);
    }

    // ---------------------------------------------------------------- helpers

    private async Task<ApplicationUser?> FindByLoginAsync(string login, CancellationToken ct)
    {
        login = login.Trim();
        if (login.Contains('@')) return await users.FindByEmailAsync(login);
        var phone = ContactNormalizer.Phone(login);
        return phone is null ? null : await db.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phone, ct);
    }

    private async Task EnsureCanSignInAsync(ApplicationUser user, string login, string method, CancellationToken ct)
    {
        if (!user.IsActive)
        {
            await RecordAsync(user.Id, login, false, "inactive", method, null, ct);
            throw new UnauthorizedException("auth.account_disabled", "This account has been disabled. Please contact your administrator.");
        }
        if (await users.IsLockedOutAsync(user))
        {
            await RecordAsync(user.Id, login, false, "locked_out", method, null, ct);
            throw new UnauthorizedException("auth.locked_out", "Too many failed attempts. Please try again later or reset your password.");
        }
    }

    private async Task<AuthResult> SignInAsync(ApplicationUser user, string login, string method, CancellationToken ct)
    {
        var security = await settings.GetAsync<SecuritySettings>(ct);
        var now = clock.GetUtcNow();
        var device = currentUser.Device;
        var location = await geo.LocateAsync(device.IpAddress, ct);

        var session = new UserSession
        {
            UserId = user.Id, DeviceId = Cut(device.DeviceId, 100), DeviceName = Cut(device.DeviceName, 150), Platform = device.Platform,
            Browser = Cut(device.Browser, 60), OperatingSystem = Cut(device.OperatingSystem, 60), UserAgent = Cut(device.UserAgent, 500),
            IpAddress = device.IpAddress, Location = Cut(location, 150), LoginMethod = method, CreatedAt = now, LastSeenAt = now,
            ExpiresAt = now.AddDays(security.RefreshTokenDays)
        };
        db.UserSessions.Add(session);

        // The same app on the same device signing in again replaces its previous session.
        if (session.DeviceId is { } deviceId)
        {
            var previous = await db.UserSessions.Where(s => s.UserId == user.Id && s.DeviceId == deviceId && s.RevokedAt == null)
                .Select(s => s.Id).ToListAsync(ct);
            foreach (var id in previous) await RevokeSessionsAsync(user.Id, id, "replaced", ct);
        }

        user.LastLoginAt = now;
        user.LastSeenAt = now;
        await users.UpdateAsync(user);
        await RecordAsync(user.Id, login, true, null, method, session, ct);
        var result = await IssueAsync(user, session, ct);
        await EnforceSessionLimitAsync(user.Id, security.MaxActiveSessionsPerUser, ct);
        return result;
    }

    private async Task<AuthResult> IssueAsync(ApplicationUser user, UserSession session, CancellationToken ct)
    {
        var security = await settings.GetAsync<SecuritySettings>(ct);
        var now = clock.GetUtcNow();
        var roles = await users.GetRolesAsync(user);
        var (access, accessExpires) = tokens.CreateAccessToken(user, session.Id, roles, security.AccessTokenMinutes, now);
        var refresh = TokenService.CreateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id, SessionId = session.Id, TokenHash = TokenService.Hash(refresh), CreatedAt = now, ExpiresAt = session.ExpiresAt
        });
        await db.SaveChangesAsync(ct);
        return new AuthResult(access, accessExpires, refresh, session.ExpiresAt, session.Id, await GetCurrentUserAsync(user.Id, ct));
    }

    private async Task EnforceSessionLimitAsync(Guid userId, int max, CancellationToken ct)
    {
        if (max <= 0) return;
        var now = clock.GetUtcNow();
        var surplus = await db.UserSessions.Where(s => s.UserId == userId && s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.LastSeenAt).Skip(max).Select(s => s.Id).ToListAsync(ct);
        foreach (var id in surplus) await RevokeSessionsAsync(userId, id, "session_limit", ct);
    }

    private async Task<OtpChallengeDto> SendOtpAsync(string destination, OtpPurpose purpose, SecuritySettings security, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var recent = await db.OtpCodes.Where(o => o.Destination == destination && o.CreatedAt > now.AddHours(-1)).Select(o => o.CreatedAt).ToListAsync(ct);
        if (recent.Any(t => t > now.AddSeconds(-60)))
            throw new ConflictException("auth.otp_too_soon", "Please wait a minute before requesting another code.");
        if (recent.Count >= 5) throw new ConflictException("auth.otp_limit", "Too many codes requested. Please try again in an hour.");

        var code = RandomNumberGenerator.GetInt32(0, (int)Math.Pow(10, security.OtpLength)).ToString().PadLeft(security.OtpLength, '0');
        db.OtpCodes.Add(new OtpCode
        {
            Destination = destination, Purpose = purpose, CodeHash = HashOtp(destination, code), CreatedAt = now,
            ExpiresAt = now.AddMinutes(security.OtpExpiryMinutes)
        });
        await db.SaveChangesAsync(ct);

        var smsSettings = await settings.GetAsync<SmsSettings>(ct);
        await sms.SendAsync(destination, $"Your Jhinuk verification code is {code}. It expires in {security.OtpExpiryMinutes} minutes.", ct);
        // Without an SMS gateway in Development the code is returned so the flow can be tested.
        var devCode = environment.IsDevelopment() && !smsSettings.Enabled ? code : null;
        if (devCode is not null) logger.LogInformation("Development OTP for {Destination}: {Code}", destination, code);
        return new OtpChallengeDto(Mask(destination), now.AddMinutes(security.OtpExpiryMinutes), security.OtpLength, devCode);
    }

    private async Task<bool> VerifyOtpAsync(string destination, OtpPurpose purpose, string code, SecuritySettings security, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var otp = await db.OtpCodes.Where(o => o.Destination == destination && o.Purpose == purpose && o.ConsumedAt == null && o.ExpiresAt > now)
            .OrderByDescending(o => o.CreatedAt).FirstOrDefaultAsync(ct);
        if (otp is null || otp.Attempts >= security.OtpMaxAttempts) return false;

        otp.Attempts++;
        var ok = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(otp.CodeHash), Encoding.UTF8.GetBytes(HashOtp(destination, code.Trim())));
        if (ok) otp.ConsumedAt = now;
        await db.SaveChangesAsync(ct);
        return ok;
    }

    private async Task RecordAsync(Guid? userId, string login, bool success, string? reason, string method, UserSession? session, CancellationToken ct)
    {
        var device = currentUser.Device;
        db.LoginHistories.Add(new LoginHistory
        {
            UserId = userId, SessionId = session?.Id, Login = Cut(login.Trim().ToLowerInvariant(), 256)!, Succeeded = success,
            FailureReason = reason, Method = method, Platform = device.Platform, DeviceName = Cut(device.DeviceName, 150),
            Browser = Cut(device.Browser, 60), OperatingSystem = Cut(device.OperatingSystem, 60), IpAddress = device.IpAddress,
            Location = session?.Location, UserAgent = Cut(device.UserAgent, 500), CreatedAt = clock.GetUtcNow()
        });
        if (!success)
        {
            await db.SaveChangesAsync(ct);
            await audit.LogAsync(AuditCategory.Security, "Auth.LoginFailed", nameof(ApplicationUser), userId?.ToString(), $"{login}: {reason}", ct);
        }
    }

    private static string HashOtp(string destination, string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{destination}:{code}")));

    private static string Mask(string phone) => phone.Length > 5 ? $"{phone[..3]}{new string('*', phone.Length - 5)}{phone[^2..]}" : phone;

    private static string UserNameFor(string? emailAddress, string? phone) =>
        !string.IsNullOrWhiteSpace(emailAddress) ? emailAddress.Trim() : phone ?? Guid.NewGuid().ToString("N");

    private static string? Cut(string? value, int max) => value is null ? null : value.Length <= max ? value : value[..max];

    private static void ValidatePassword(string password, SecuritySettings s)
    {
        var errors = new List<string>();
        if (password.Length < s.PasswordMinLength) errors.Add($"Password must be at least {s.PasswordMinLength} characters.");
        if (s.RequireDigit && !password.Any(char.IsDigit)) errors.Add("Password must contain a number.");
        if (s.RequireUppercase && !password.Any(char.IsUpper)) errors.Add("Password must contain an uppercase letter.");
        if (s.RequireNonAlphanumeric && password.All(char.IsLetterOrDigit)) errors.Add("Password must contain a symbol.");
        if (errors.Count > 0) throw new RequestValidationException(new Dictionary<string, string[]> { ["password"] = errors.ToArray() });
    }

    internal static void EnsureSucceeded(IdentityResult result)
    {
        if (result.Succeeded) return;
        throw new RequestValidationException(new Dictionary<string, string[]> { ["account"] = result.Errors.Select(e => e.Description).ToArray() });
    }
}
