using System.Text.Json.Nodes;
using FluentAssertions;
using Jhinuk.Application.Crm.Import;

namespace Jhinuk.Tests.Unit;

public class LeadFieldMapperTests
{
    [Fact]
    public void Maps_an_apify_facebook_page_record()
    {
        var item = JsonNode.Parse("""
            {
              "title": "Rongin Fashion House",
              "pageUrl": "https://www.facebook.com/ronginfashion",
              "phone": "+880 1711-223344",
              "email": "hello@rongin.com",
              "followers": 15200,
              "likes": "14,800",
              "categories": ["Clothing store", "Shopping"],
              "address": "Dhanmondi, Dhaka"
            }
            """)!.AsObject();

        var row = LeadFieldMapper.Map("facebook-pages", item);

        row.BusinessName.Should().Be("Rongin Fashion House");
        row.DisplayName.Should().Be("Rongin Fashion House");
        row.PageUrl.Should().Be("https://www.facebook.com/ronginfashion");
        row.Phone.Should().Be("+880 1711-223344");
        row.Email.Should().Be("hello@rongin.com");
        row.Followers.Should().Be(15200);
        row.Likes.Should().Be(14800);
        row.Category.Should().Contain("Clothing store");
        row.RawJson.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Maps_spreadsheet_headers_in_english_and_bangla()
    {
        var row = LeadFieldMapper.MapRow(new Dictionary<string, string?>
        {
            ["Customer Name"] = "Karim",
            ["মোবাইল"] = "01811000000",
            ["Page Link"] = "facebook.com/karimshop",
            ["Followers Count"] = "2500",
            ["City"] = "Chattogram",
            ["Empty"] = "  ",
        });

        row.Name.Should().Be("Karim");
        row.Phone.Should().Be("01811000000");
        row.PageUrl.Should().Be("facebook.com/karimshop");
        row.Followers.Should().Be(2500);
        row.City.Should().Be("Chattogram");
        row.RawJson.Should().BeNull();
    }
}
