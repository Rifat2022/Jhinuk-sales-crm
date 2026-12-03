using FluentAssertions;
using Jhinuk.Infrastructure.Identity;

namespace Jhinuk.Tests.Unit;

public class UserAgentParserTests
{
    [Fact]
    public void Parses_desktop_chrome_on_windows()
    {
        var info = UserAgentParser.Parse(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        info.Browser.Should().Be("Chrome 131");
        info.OperatingSystem.Should().Be("Windows 10/11");
        info.IsMobile.Should().BeFalse();
    }

    [Fact]
    public void Parses_android_webview_as_mobile()
    {
        var info = UserAgentParser.Parse(
            "Mozilla/5.0 (Linux; Android 14; SM-A546E Build/UP1A; wv) AppleWebKit/537.36 (KHTML, like Gecko) Version/4.0 Chrome/130.0.0.0 Mobile Safari/537.36");
        info.OperatingSystem.Should().StartWith("Android 14");
        info.IsMobile.Should().BeTrue();
    }

    [Fact]
    public void Edge_is_not_reported_as_chrome()
    {
        var info = UserAgentParser.Parse(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.2903.70");
        info.Browser.Should().Be("Edge 131");
    }

    [Fact]
    public void Empty_user_agent_gives_unknowns() =>
        UserAgentParser.Parse(null).Should().Be(new UserAgentInfo(null, null, false));
}
