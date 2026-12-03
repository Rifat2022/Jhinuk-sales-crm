using Jhinuk.Application.Auth;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.WebApi.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Jhinuk.WebApi.Controllers;

/// <summary>
/// Browser: the refresh token lives in an httpOnly cookie scoped to the auth endpoints and is never returned in the body.
/// Native app (X-Client-Platform: android/ios): the refresh token is returned in the body and sent back in the body,
/// because the app keeps it in secure device storage and has no shared cookie jar with the API.
/// </summary>
public sealed record AuthResponse(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string? RefreshToken, DateTimeOffset RefreshTokenExpiresAt,
    Guid SessionId, CurrentUserDto User);

public sealed record RefreshRequest(string? RefreshToken);

public sealed class AuthController : ApiControllerBase
{
    private const string RefreshCookie = "jhinuk_rt";

    [HttpGet("options")]
    public Task<SocialLoginOptionsDto> Options(CancellationToken ct) => Mediator.Send(new GetLoginOptionsQuery(), ct);

    [HttpPost("login"), EnableRateLimiting(RateLimits.Auth)]
    public async Task<AuthResponse> Login(LoginCommand command, CancellationToken ct) => Issue(await Mediator.Send(command, ct));

    [HttpPost("register"), EnableRateLimiting(RateLimits.Auth)]
    public async Task<AuthResponse> Register(RegisterCommand command, CancellationToken ct) => Issue(await Mediator.Send(command, ct));

    [HttpPost("otp/request"), EnableRateLimiting(RateLimits.Otp)]
    public Task<OtpChallengeDto> RequestOtp(RequestOtpCommand command, CancellationToken ct) => Mediator.Send(command, ct);

    [HttpPost("otp/verify"), EnableRateLimiting(RateLimits.Auth)]
    public async Task<AuthResponse> VerifyOtp(VerifyOtpCommand command, CancellationToken ct) => Issue(await Mediator.Send(command, ct));

    /// <summary>Google ID token or Facebook access token obtained by the app's sign-in button.</summary>
    [HttpPost("external"), EnableRateLimiting(RateLimits.Auth)]
    public async Task<AuthResponse> External(ExternalLoginCommand command, CancellationToken ct) => Issue(await Mediator.Send(command, ct));

    [HttpPost("refresh"), EnableRateLimiting(RateLimits.Refresh)]
    public async Task<AuthResponse> Refresh([FromBody] RefreshRequest? body, CancellationToken ct)
    {
        var token = body?.RefreshToken is { Length: > 0 } fromBody ? fromBody : Request.Cookies[RefreshCookie];
        if (string.IsNullOrEmpty(token)) throw new UnauthorizedException("auth.no_session", "No active session.");
        try
        {
            return Issue(await Mediator.Send(new RefreshTokenCommand(token), ct));
        }
        catch (UnauthorizedException)
        {
            Response.Cookies.Delete(RefreshCookie, CookieOptions(DateTimeOffset.UnixEpoch));
            throw;
        }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] RefreshRequest? body, CancellationToken ct)
    {
        var token = body?.RefreshToken is { Length: > 0 } fromBody ? fromBody : Request.Cookies[RefreshCookie];
        await Mediator.Send(new LogoutCommand(token), ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions(DateTimeOffset.UnixEpoch));
        return NoContent();
    }

    [HttpGet("me"), Authorize]
    public Task<CurrentUserDto> Me(CancellationToken ct) => Mediator.Send(new GetMeQuery(), ct);

    /// <summary>Email: sends a reset link (empty response). Mobile: sends an SMS code and returns the challenge.</summary>
    [HttpPost("forgot-password"), EnableRateLimiting(RateLimits.Otp)]
    public async Task<OtpChallengeDto?> ForgotPassword(ForgotPasswordCommand command, CancellationToken ct) => await Mediator.Send(command, ct);

    [HttpPost("reset-password"), EnableRateLimiting(RateLimits.Auth)]
    public async Task<IActionResult> ResetPassword(ResetPasswordCommand command, CancellationToken ct)
    {
        await Mediator.Send(command, ct);
        return NoContent();
    }

    [HttpPost("change-password"), Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordCommand command, CancellationToken ct)
    {
        await Mediator.Send(command, ct);
        return NoContent();
    }

    private AuthResponse Issue(AuthResult result)
    {
        var native = CurrentUser.IsNativeApp(Request);
        if (!native) Response.Cookies.Append(RefreshCookie, result.RefreshToken, CookieOptions(result.RefreshTokenExpiresAt));
        return new AuthResponse(result.AccessToken, result.AccessTokenExpiresAt, native ? result.RefreshToken : null, result.RefreshTokenExpiresAt,
            result.SessionId, result.User);
    }

    private static CookieOptions CookieOptions(DateTimeOffset expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/v1/auth",
        Expires = expires,
        IsEssential = true
    };
}
