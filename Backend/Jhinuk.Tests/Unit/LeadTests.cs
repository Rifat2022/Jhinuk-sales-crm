using FluentAssertions;
using Jhinuk.Domain.Common;
using Jhinuk.Domain.Crm;

namespace Jhinuk.Tests.Unit;

public class LeadTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 10, 0, 0, TimeSpan.FromHours(6));
    private static LeadStatus Status(string name, bool won = false, bool active = true) =>
        new() { Code = name.ToLowerInvariant(), Name = name, IsWon = won, IsClosed = won, IsActive = active };

    [Fact]
    public void New_lead_keeps_normalized_contacts_for_duplicate_checks()
    {
        var lead = Lead.Create("Rina", Guid.NewGuid(), Status("New"), Now);
        lead.SetContact("+880 1711-223344", "Rina@Mail.com", "https://m.facebook.com/rina.shop/");

        lead.PhoneNormalized.Should().Be("01711223344");
        lead.EmailNormalized.Should().Be("rina@mail.com");
        lead.PageUrlNormalized.Should().Be("facebook.com/rina.shop");
    }

    [Fact]
    public void Changing_status_records_a_timeline_entry_and_conversion()
    {
        var prospect = Status("Prospect");
        var client = Status("Client", won: true);
        var lead = Lead.Create("Rina", Guid.NewGuid(), prospect, Now);

        var activity = lead.ChangeStatus(client, Guid.NewGuid(), Now.AddDays(2), "Paid advance");

        activity.Should().NotBeNull();
        activity!.Type.Should().Be(ActivityType.StatusChange);
        activity.FromStatusId.Should().Be(prospect.Id);
        activity.ToStatusId.Should().Be(client.Id);
        lead.StatusId.Should().Be(client.Id);
        lead.ConvertedAt.Should().Be(Now.AddDays(2));

        lead.ChangeStatus(client, null, Now.AddDays(3)).Should().BeNull("the status did not change");
    }

    [Fact]
    public void Moving_away_from_a_won_status_clears_the_conversion_date()
    {
        var client = Status("Client", won: true);
        var lead = Lead.Create("Rina", Guid.NewGuid(), client, Now);
        lead.ConvertedAt.Should().Be(Now);

        lead.ChangeStatus(Status("Hold"), null, Now.AddDays(1));
        lead.ConvertedAt.Should().BeNull();
    }

    [Fact]
    public void Inactive_status_cannot_be_used()
    {
        var lead = Lead.Create("Rina", Guid.NewGuid(), Status("New"), Now);
        var act = () => lead.ChangeStatus(Status("Old", active: false), null, Now);
        act.Should().Throw<DomainException>().Which.Code.Should().Be("lead.status_inactive");
    }

    [Fact]
    public void Assigning_sets_owner_and_timestamp()
    {
        var lead = Lead.Create("Rina", Guid.NewGuid(), Status("New"), Now);
        var moderator = Guid.NewGuid();

        lead.AssignTo(moderator, "Moderator One", null, Now).Should().NotBeNull();
        lead.AssignedToId.Should().Be(moderator);
        lead.AssignedAt.Should().Be(Now);
        lead.AssignTo(moderator, "Moderator One", null, Now).Should().BeNull();
    }

    [Fact]
    public void Name_is_required()
    {
        var act = () => Lead.Create(" ", Guid.NewGuid(), Status("New"), Now);
        act.Should().Throw<DomainException>();
    }
}
