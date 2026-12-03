using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Infrastructure.Identity;

namespace Jhinuk.WebApi.Infrastructure;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string CorrelationHeader = "X-Correlation-Id";
    /// <summary>Stable id the app generates once and keeps in local storage.</summary>
    public const string DeviceIdHeader = "X-Device-Id";
    /// <summary>Friendly device name sent by the mobile app, e.g. "Samsung SM-A525F".</summary>
    public const string DeviceNameHeader = "X-Device-Name";
    /// <summary>web, android or ios.</summary>
    public const string PlatformHeader = "X-Client-Platform";

    private HttpContext? Context => accessor.HttpContext;
    private ClaimsPrincipal? Principal => Context?.User;
    private ClientDevice? _device;

    public Guid? UserId =>
        Guid.TryParse(Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public Guid? SessionId => Guid.TryParse(Principal?.FindFirstValue(AppClaims.Session), out var id) ? id : null;
    public string? Email => Principal?.FindFirstValue(JwtRegisteredClaimNames.Email);
    public string? Name => Principal?.FindFirstValue(JwtRegisteredClaimNames.Name);
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true && UserId is not null;
    public string? IpAddress => Context?.Connection.RemoteIpAddress?.ToString();
    public string? CorrelationId => Context?.Items[CorrelationHeader] as string ?? Context?.TraceIdentifier;

    public ClientDevice Device => _device ??= BuildDevice();

    public Guid RequireUserId() => UserId ?? throw new UnauthorizedException("auth.required", "Please sign in to continue.");

    public static bool IsNativeApp(HttpRequest request) => request.Headers[PlatformHeader].ToString() is "android" or "ios";

    private ClientDevice BuildDevice()
    {
        var headers = Context?.Request.Headers;
        var userAgent = headers?.UserAgent.ToString();
        var ua = UserAgentParser.Parse(userAgent);
        var platform = headers?[PlatformHeader].ToString() switch
        {
            "android" => "android",
            "ios" => "ios",
            _ => ua.IsMobile ? "mobile-web" : "web"
        };
        var deviceId = Clean(headers?[DeviceIdHeader].ToString(), 100);
        var deviceName = Clean(headers?[DeviceNameHeader].ToString(), 150)
                         ?? (ua.Browser, ua.OperatingSystem) switch
                         {
                             ({ } b, { } os) => $"{b} on {os}",
                             (null, { } os) => os,
                             ({ } b, null) => b,
                             _ => null
                         };
        return new ClientDevice(deviceId, deviceName, platform, ua.Browser, ua.OperatingSystem, userAgent, IpAddress);
    }

    private static string? Clean(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = new string(value.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return v.Length == 0 ? null : v.Length > max ? v[..max] : v;
    }
}
