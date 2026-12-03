using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Identity;
using Jhinuk.Domain.Platform;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options), IApplicationDbContext
{
    DbSet<IdentityUserRole<Guid>> IApplicationDbContext.UserRoles => UserRoles;
    DbSet<IdentityUserLogin<Guid>> IApplicationDbContext.UserLogins => UserLogins;

    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserPermission> UserPermissions => Set<UserPermission>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<LoginHistory> LoginHistories => Set<LoginHistory>();
    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();
    public DbSet<AppModule> AppModules => Set<AppModule>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadStatus> LeadStatuses => Set<LeadStatus>();
    public DbSet<LeadSource> LeadSources => Set<LeadSource>();
    public DbSet<LeadActivity> LeadActivities => Set<LeadActivity>();
    public DbSet<FollowUp> FollowUps => Set<FollowUp>();
    public DbSet<LeadImportJob> LeadImportJobs => Set<LeadImportJob>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        // Guid keys are created in code (UUIDv7). Without this EF treats a new child added through a navigation
        // (e.g. lead.Activities.Add) as an existing row and issues an UPDATE instead of an INSERT.
        foreach (var entity in builder.Model.GetEntityTypes())
            if (entity.FindPrimaryKey() is { Properties: [{ ClrType: var t } key] } && t == typeof(Guid))
                key.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
        configurationBuilder.Properties<string>().HaveMaxLength(500);
    }
}
