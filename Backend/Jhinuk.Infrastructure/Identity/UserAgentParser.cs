using System.Text.RegularExpressions;

namespace Jhinuk.Infrastructure.Identity;

public sealed record UserAgentInfo(string? Browser, string? OperatingSystem, bool IsMobile);

/// <summary>Small dependency-free User-Agent parser; good enough to label devices in the login history.</summary>
public static partial class UserAgentParser
{
    public static UserAgentInfo Parse(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent)) return new UserAgentInfo(null, null, false);
        var ua = userAgent;

        string? os = null;
        if (Android().Match(ua) is { Success: true } a) os = $"Android {a.Groups[1].Value}".Trim();
        else if (IOs().Match(ua) is { Success: true } i) os = $"iOS {i.Groups[1].Value.Replace('_', '.')}";
        else if (ua.Contains("Windows NT 10.0")) os = "Windows 10/11";
        else if (ua.Contains("Windows")) os = "Windows";
        else if (ua.Contains("Mac OS X")) os = "macOS";
        else if (ua.Contains("CrOS")) os = "ChromeOS";
        else if (ua.Contains("Linux")) os = "Linux";

        string? browser = null;
        foreach (var (pattern, name) in Browsers)
        {
            var match = pattern.Match(ua);
            if (!match.Success) continue;
            browser = $"{name} {match.Groups[1].Value.Split('.')[0]}".Trim();
            break;
        }

        var mobile = ua.Contains("Mobile", StringComparison.OrdinalIgnoreCase) || ua.Contains("Android") || ua.Contains("iPhone");
        return new UserAgentInfo(browser, os, mobile);
    }

    private static readonly (Regex Pattern, string Name)[] Browsers =
    [
        (new Regex(@"Edg(?:e|A|iOS)?/([\d.]+)", RegexOptions.Compiled), "Edge"),
        (new Regex(@"OPR/([\d.]+)", RegexOptions.Compiled), "Opera"),
        (new Regex(@"SamsungBrowser/([\d.]+)", RegexOptions.Compiled), "Samsung Internet"),
        (new Regex(@"(?:Chrome|CriOS)/([\d.]+)", RegexOptions.Compiled), "Chrome"),
        (new Regex(@"(?:Firefox|FxiOS)/([\d.]+)", RegexOptions.Compiled), "Firefox"),
        (new Regex(@"Version/([\d.]+).*Safari", RegexOptions.Compiled), "Safari")
    ];

    [GeneratedRegex(@"Android ([\d.]+)?")]
    private static partial Regex Android();

    [GeneratedRegex(@"(?:iPhone|iPad|iPod).*?OS ([\d_]+)")]
    private static partial Regex IOs();
}
