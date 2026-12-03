using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Identity;
using Jhinuk.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Jhinuk.Infrastructure.Persistence.Seeding;

/// <summary>Fictional demo team and leads so every screen has data in Development. Runs once (when there are no leads).</summary>
public sealed class DevelopmentDataSeeder(
    ApplicationDbContext db, UserManager<ApplicationUser> users, IOptions<SeedOptions> options, TimeProvider clock,
    ILogger<DevelopmentDataSeeder> logger)
{
    private static readonly string[] Businesses =
    [
        "Nakshi Kantha House", "Dhaka Denim Store", "Rangpur Saree Kutir", "Chattala Boutique", "Sylhet Tea Gifts", "Padma Leather Works",
        "Bogura Doi Ghar", "Jamdani Corner", "Khulna Fish Mart", "Comilla Rosh Shop", "Barishal Kitchen", "Mymensingh Crafts",
        "Urban Panjabi BD", "Kids Kingdom Dhaka", "Glow Skin Care BD", "Gadget Point Mirpur", "Organic Bazar BD", "Shoe Gallery Uttara",
        "Hijab Haven BD", "Home Decor Gulshan", "Bakery Bliss Dhanmondi", "Smart Watch BD", "Bag & Belt Shop", "Ayurveda Natural BD",
        "Tiny Toes Shoes", "Fresh Fruit Express", "Cake Studio Banani", "Mehendi Art BD", "Fitness Gear BD", "Book Nook Nilkhet"
    ];

    private static readonly string[] Contacts =
    [
        "Rahim Uddin", "Karim Hossain", "Nusrat Jahan", "Farhana Akter", "Tanvir Ahmed", "Sabbir Rahman", "Mitu Begum", "Arif Hasan",
        "Sharmin Sultana", "Imran Kabir", "Rumana Islam", "Jahid Hasan", "Sumaiya Khan", "Rafiq Mia", "Tania Rahman"
    ];

    private static readonly string[] Cities = ["Dhaka", "Chattogram", "Sylhet", "Rajshahi", "Khulna", "Barishal", "Rangpur", "Mymensingh", "Cumilla", "Bogura"];

    public async Task SeedAsync(CancellationToken ct)
    {
        if (await db.Leads.AnyAsync(ct)) return;
        var password = options.Value.DemoUserPassword;
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:DemoUserPassword is empty; demo data skipped.");
            return;
        }

        var manager = await EnsureUserAsync("manager@jhinuk.local", "01711000001", "Sadia Manager", "Sales Manager", Roles.SalesManager, password, ct);
        var mod1 = await EnsureUserAsync("moderator1@jhinuk.local", "01711000002", "Rakib Moderator", "Sales Moderator", Roles.Moderator, password, ct);
        var mod2 = await EnsureUserAsync("moderator2@jhinuk.local", "01711000003", "Mim Moderator", "Sales Moderator", Roles.Moderator, password, ct);
        await EnsureUserAsync("customer@jhinuk.local", "01811000004", "Demo Customer", null, Roles.Customer, password, ct, UserType.Customer);

        var statuses = await db.LeadStatuses.AsNoTracking().OrderBy(s => s.SortOrder).ToListAsync(ct);
        var sources = await db.LeadSources.AsNoTracking().OrderBy(s => s.SortOrder).ToListAsync(ct);
        var team = new[] { mod1.Id, mod2.Id, manager.Id };
        var names = new[] { mod1, mod2, manager }.ToDictionary(u => u.Id, u => u.FullName);
        var random = new Random(42);
        var now = clock.GetUtcNow();

        for (var i = 0; i < Businesses.Length * 2; i++)
        {
            var business = Businesses[i % Businesses.Length] + (i >= Businesses.Length ? " 2" : "");
            var source = sources[random.Next(Math.Min(6, sources.Count))];
            var created = now.AddDays(-random.Next(0, 60)).AddHours(-random.Next(0, 24));
            var lead = Lead.Create(Contacts[i % Contacts.Length], source.Id, statuses[0], created);
            var slug = business.ToLowerInvariant().Replace(" ", "").Replace("&", "and");
            lead.SetContact($"01{random.Next(3, 10)}{random.Next(10000000, 99999999)}", i % 3 == 0 ? $"{slug}@example.com" : null,
                source.Code switch
                {
                    "instagram" => $"https://www.instagram.com/{slug}",
                    "tiktok" => $"https://www.tiktok.com/@{slug}",
                    "google" or "website" => $"https://{slug}.example.com",
                    _ => $"https://www.facebook.com/{slug}"
                });
            lead.BusinessName = business;
            lead.City = Cities[random.Next(Cities.Length)];
            lead.Category = i % 2 == 0 ? "Clothing" : "Retail";
            lead.FollowersCount = random.Next(500, 250_000);
            lead.PostsCount = random.Next(20, 2000);
            lead.EstimatedValue = random.Next(5, 120) * 1000;
            lead.Tags = i % 4 == 0 ? ["vip"] : i % 5 == 0 ? ["eid-campaign"] : [];
            lead.CreatedAt = created;
            db.Leads.Add(lead);

            var assignee = team[i % team.Length];
            lead.AssignTo(assignee, names[assignee], manager.Id, created.AddMinutes(5));

            var status = statuses[random.Next(statuses.Count)];
            if (status.Id != statuses[0].Id)
            {
                var spokeAt = created.AddHours(random.Next(1, 48));
                if (spokeAt > now) spokeAt = now.AddMinutes(-30);
                var call = LeadActivity.Create(lead.Id, ActivityType.Call, assignee, spokeAt, "Introduced our service; interested, asked for pricing.");
                call.Outcome = ActivityOutcome.Spoke;
                call.DurationMinutes = random.Next(2, 15);
                db.LeadActivities.Add(call);
                lead.RecordContact(spokeAt);
                lead.ChangeStatus(status, assignee, spokeAt);
            }

            if (!status.IsClosed && random.Next(3) > 0)
            {
                var start = now.AddDays(random.Next(-3, 8)).Date.AddHours(random.Next(10, 18));
                var followUp = new FollowUp
                {
                    LeadId = lead.Id, AssignedToId = assignee, Type = (FollowUpType)random.Next(0, 3), Title = $"Follow up with {lead.Name}",
                    ReminderMinutesBefore = 15
                };
                followUp.Reschedule(new DateTimeOffset(start, TimeSpan.Zero).AddHours(-6), null);
                db.FollowUps.Add(followUp);
                lead.NextFollowUpAt = followUp.StartAt;
            }
        }

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Development demo data created (users: manager@/moderator1@/moderator2@/customer@jhinuk.local)");
    }

    private async Task<ApplicationUser> EnsureUserAsync(string email, string phone, string name, string? designation, string role, string password,
        CancellationToken ct, UserType type = UserType.Employee)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is not null) return user;
        user = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true, PhoneNumber = phone, PhoneNumberConfirmed = true, FullName = name,
            Designation = designation, Department = type == UserType.Employee ? "Sales" : null, UserType = type, CreatedAt = clock.GetUtcNow(),
            WorkingHours = type == UserType.Employee ? "10:00-18:00" : null
        };
        AuthService.EnsureSucceeded(await users.CreateAsync(user, password));
        AuthService.EnsureSucceeded(await users.AddToRoleAsync(user, role));
        return user;
    }
}
