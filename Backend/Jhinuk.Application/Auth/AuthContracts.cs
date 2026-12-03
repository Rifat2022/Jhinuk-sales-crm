using Jhinuk.Domain.Identity;

namespace Jhinuk.Application.Auth;

/// <summary>The signed-in user as the frontend needs it: identity, roles, permissions and enabled modules.</summary>
public sealed record CurrentUserDto(
    Guid Id, string? Email, string? PhoneNumber, string FullName, string? AvatarUrl, UserType UserType, string PreferredLanguage,
    bool EmailConfirmed, bool PhoneNumberConfirmed, bool HasPassword, int ProfileCompletion,
    IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions, IReadOnlyList<string> Modules);

public sealed record AuthResult(
    string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt,
    Guid SessionId, CurrentUserDto User);

public sealed record OtpChallengeDto(string Destination, DateTimeOffset ExpiresAt, int Length, string? DevelopmentCode);

public sealed record ExternalIdentity(string Provider, string ProviderKey, string? Email, string? FullName, string? AvatarUrl, bool EmailVerified);

public sealed record SocialLoginOptionsDto(bool GoogleEnabled, string? GoogleClientId, bool FacebookEnabled, string? FacebookAppId,
    bool OtpLoginEnabled, bool SelfRegistration);

public interface IAuthService
{
    Task<AuthResult> LoginAsync(string login, string password, CancellationToken ct);
    Task<AuthResult> RegisterCustomerAsync(string fullName, string? email, string? phone, string password, CancellationToken ct);
    Task<OtpChallengeDto> RequestLoginOtpAsync(string phone, CancellationToken ct);
    Task<AuthResult> VerifyLoginOtpAsync(string phone, string code, string? fullName, CancellationToken ct);
    Task<AuthResult> ExternalLoginAsync(string provider, string token, CancellationToken ct);
    Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken ct);
    Task LogoutAsync(string? refreshToken, Guid? sessionId, CancellationToken ct);
    Task<OtpChallengeDto?> ForgotPasswordAsync(string login, CancellationToken ct);
    Task ResetPasswordAsync(string login, string token, string newPassword, CancellationToken ct);
    Task ChangePasswordAsync(Guid userId, string? currentPassword, string newPassword, CancellationToken ct);
    Task<CurrentUserDto> GetCurrentUserAsync(Guid userId, CancellationToken ct);
    Task<SocialLoginOptionsDto> GetLoginOptionsAsync(CancellationToken ct);
    /// <summary>Ends sessions; used when an admin disables a user or resets a password.</summary>
    Task RevokeSessionsAsync(Guid userId, Guid? sessionId, string reason, CancellationToken ct);
}

/// <summary>Verifies a Google ID token or Facebook access token obtained by the web or mobile app.</summary>
public interface IExternalTokenValidator
{
    Task<ExternalIdentity> ValidateAsync(string provider, string token, CancellationToken ct);
}
