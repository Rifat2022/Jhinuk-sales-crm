using FluentAssertions;
using Jhinuk.Domain.Common;

namespace Jhinuk.Tests.Unit;

public class ContactNormalizerTests
{
    [Theory]
    [InlineData("01711-223344", "01711223344")]
    [InlineData("+880 1711 223344", "01711223344")]
    [InlineData("8801711223344", "01711223344")]
    [InlineData("1711223344", "01711223344")]
    [InlineData("+44 20 7946 0958", "+442079460958")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Phone_is_normalized_to_local_bangladeshi_format(string? input, string? expected) =>
        ContactNormalizer.Phone(input).Should().Be(expected);

    [Theory]
    [InlineData("https://www.facebook.com/MyShop/", "facebook.com/myshop")]
    [InlineData("http://m.facebook.com/myshop?ref=bookmarks", "facebook.com/myshop")]
    [InlineData("web.facebook.com/myshop#about", "facebook.com/myshop")]
    [InlineData("instagram.com/brand", "instagram.com/brand")]
    [InlineData("", null)]
    public void Url_ignores_scheme_www_query_and_mobile_hosts(string? input, string? expected) =>
        ContactNormalizer.Url(input).Should().Be(expected);

    [Fact]
    public void Email_is_trimmed_and_lower_cased() =>
        ContactNormalizer.Email("  Sales@Example.COM ").Should().Be("sales@example.com");
}
