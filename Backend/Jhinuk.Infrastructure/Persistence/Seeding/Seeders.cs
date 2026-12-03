using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Identity;
using Jhinuk.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Jhinuk.Infrastructure.Persistence.Seeding;

public sealed class SeedOptions
{
    public const string Section = "Seed";
    /// <summary>Apply pending EF Core migrations on startup.</summary>
    public bool ApplyMigrationsOnStartup { get; set; }
    /// <summary>Demo employees, leads, activities and follow-ups. Only honoured in Development.</summary>
    public bool EnableDevelopmentData { get; set; }
    /// <summary>First super admin, created when no super admin exists yet (set via user-secrets or environment variables).</summary>
    public SeedUser SuperAdmin { get; set; } = new();
    /// <summary>Password of all demo users (Development only).</summary>
    public string DemoUserPassword { get; set; } = string.Empty;
}

public sealed class SeedUser
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FullName { get; set; } = "Administrator";
}

public sealed class DatabaseInitializer(
    ApplicationDbContext db, EssentialDataSeeder essential, DevelopmentDataSeeder development, IOptions<SeedOptions> options,
    IHostEnvironment environment, ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken ct)
    {
        if (options.Value.ApplyMigrationsOnStartup)
        {
            logger.LogInformation("Applying database migrations…");
            await db.Database.MigrateAsync(ct);
        }

        var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
        if (pending.Count > 0)
        {
            logger.LogWarning("Database has {Count} pending migration(s); skipping seeding. Run scripts/db-migrate.ps1.", pending.Count);
            return;
        }

        await essential.SeedAsync(ct);
        if (environment.IsDevelopment() && options.Value.EnableDevelopmentData) await development.SeedAsync(ct);
    }
}

/// <summary>Permissions, modules, built-in roles, default lead statuses/sources and the first super admin. Idempotent.</summary>
public sealed class EssentialDataSeeder(
    ApplicationDbContext db, RoleManager<ApplicationRole> roles, UserManager<ApplicationUser> users, IOptions<SeedOptions> options,
    TimeProvider clock, ILogger<EssentialDataSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct)
    {
        await SeedModulesAsync(ct);
        await SeedPermissionsAsync(ct);
        await SeedRolesAsync(ct);
        await SeedCrmSetupAsync(ct);
        await SeedSuperAdminAsync(ct);
    }

    private async Task SeedModulesAsync(CancellationToken ct)
    {
        (string Code, string Name, string Description, string Icon, bool System, int Order)[] modules =
        [
            (Modules.Core, "Core", "Users, roles, login activity and settings", "pi pi-cog", true, 0),
            (Modules.Crm, "Sales CRM", "Leads, follow-ups, calendar and Apify import", "pi pi-users", false, 10)
        ];
        var existing = await db.AppModules.ToDictionaryAsync(m => m.Code, ct);
        foreach (var m in modules)
        {
            if (existing.ContainsKey(m.Code)) continue;
            db.AppModules.Add(new AppModule { Code = m.Code, Name = m.Name, Description = m.Description, Icon = m.Icon, IsSystem = m.System, SortOrder = m.Order });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedPermissionsAsync(CancellationToken ct)
    {
        var existing = await db.Permissions.ToDictionaryAsync(p => p.Code, ct);
        foreach (var def in Permissions.All)
        {
            if (existing.TryGetValue(def.Code, out var p))
            {
                p.Name = def.Name;
                p.Module = def.Module;
                p.Group = def.Group;
                p.Description = def.Description;
            }
            else db.Permissions.Add(new Permission { Code = def.Code, Name = def.Name, Module = def.Module, Group = def.Group, Description = def.Description });
        }
        var known = Permissions.All.Select(p => p.Code).ToHashSet();
        db.Permissions.RemoveRange(existing.Values.Where(p => !known.Contains(p.Code)));
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedRolesAsync(CancellationToken ct)
    {
        var descriptions = new Dictionary<string, string>
        {
            [Roles.SuperAdmin] = "Full access to everything, always.",
            [Roles.Admin] = "Runs the business: users, roles, settings and all CRM data.",
            [Roles.SalesManager] = "Sees all leads, assigns work, imports leads and views reports.",
            [Roles.Moderator] = "Talks to leads assigned to them, logs calls and schedules follow-ups.",
            [Roles.Customer] = "A customer of the business. No back-office access."
        };
        var permissionIds = await db.Permissions.ToDictionaryAsync(p => p.Code, p => p.Id, ct);

        foreach (var (name, description) in descriptions)
        {
            if (await roles.RoleExistsAsync(name)) continue;
            var role = new ApplicationRole(name) { Description = description, IsSystem = true, CreatedAt = clock.GetUtcNow() };
            await roles.CreateAsync(role);
            // Defaults are applied once; afterwards admins own the role's permissions.
            if (Permissions.RoleDefaults.TryGetValue(name, out var codes))
                db.RolePermissions.AddRange(codes.Where(permissionIds.ContainsKey).Select(c => new RolePermission { RoleId = role.Id, PermissionId = permissionIds[c] }));
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedCrmSetupAsync(CancellationToken ct)
    {
        if (!await db.LeadStatuses.AnyAsync(ct))
        {
            (string Code, string Name, string Bn, string Color, bool Default, bool Won, bool Closed)[] statuses =
            [
                ("new", "New", "নতুন", "#64748b", true, false, false),
                ("has-spoken", "Has spoken", "কথা হয়েছে", "#0ea5e9", false, false, false),
                ("prospect", "Prospect", "সম্ভাব্য", "#6366f1", false, false, false),
                ("high-prospect", "High prospect", "উচ্চ সম্ভাব্য", "#8b5cf6", false, false, false),
                ("priority", "Priority", "অগ্রাধিকার", "#f59e0b", false, false, false),
                ("high-priority", "High priority", "উচ্চ অগ্রাধিকার", "#ea580c", false, false, false),
                ("hold", "Hold", "হোল্ড", "#a16207", false, false, false),
                ("pause", "Pause", "বিরতি", "#78716c", false, false, false),
                ("client", "Client", "ক্লায়েন্ট", "#16a34a", false, true, true),
                ("lost", "Lost", "হারানো", "#dc2626", false, false, true),
                ("junk", "Junk", "জাঙ্ক", "#9ca3af", false, false, true)
            ];
            var order = 0;
            foreach (var s in statuses)
                db.LeadStatuses.Add(new LeadStatus
                {
                    Code = s.Code, Name = s.Name, NameBn = s.Bn, Color = s.Color, IsDefault = s.Default, IsWon = s.Won, IsClosed = s.Closed,
                    SortOrder = order += 10
                });
        }

        if (!await db.LeadSources.AnyAsync(ct))
        {
            (string Code, string Name, string Icon, string Color)[] sources =
            [
                ("facebook", "Facebook", "pi pi-facebook", "#1877f2"),
                ("instagram", "Instagram", "pi pi-instagram", "#e1306c"),
                ("google", "Google", "pi pi-google", "#ea4335"),
                ("tiktok", "TikTok", "pi pi-video", "#111827"),
                ("whatsapp", "WhatsApp", "pi pi-whatsapp", "#25d366"),
                ("website", "Website", "pi pi-globe", "#0f766e"),
                ("reference", "Reference", "pi pi-user-plus", "#7c3aed"),
                ("walk-in", "Walk-in / Event", "pi pi-map-marker", "#ca8a04"),
                ("other", "Other", "pi pi-ellipsis-h", "#64748b")
            ];
            var order = 0;
            foreach (var s in sources)
                db.LeadSources.Add(new LeadSource { Code = s.Code, Name = s.Name, Icon = s.Icon, Color = s.Color, SortOrder = order += 10 });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedSuperAdminAsync(CancellationToken ct)
    {
        var superAdminRole = await db.Roles.FirstAsync(r => r.Name == Roles.SuperAdmin, ct);
        if (await db.UserRoles.AnyAsync(ur => ur.RoleId == superAdminRole.Id, ct)) return;

        var cfg = options.Value.SuperAdmin;
        if (string.IsNullOrWhiteSpace(cfg.Email) || string.IsNullOrWhiteSpace(cfg.Password))
        {
            logger.LogWarning("No super admin exists. Set Seed:SuperAdmin:Email and Seed:SuperAdmin:Password to create one.");
            return;
        }

        var user = await users.FindByEmailAsync(cfg.Email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = cfg.Email, Email = cfg.Email, EmailConfirmed = true, FullName = cfg.FullName, UserType = UserType.Employee,
                Designation = "Owner", CreatedAt = clock.GetUtcNow()
            };
            AuthService.EnsureSucceeded(await users.CreateAsync(user, cfg.Password));
        }
        AuthService.EnsureSucceeded(await users.AddToRoleAsync(user, Roles.SuperAdmin));
        logger.LogInformation("Super admin {Email} created", cfg.Email);
    }
}
