using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Identity;
using Jhinuk.Domain.Platform;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Jhinuk.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    // ---- Identity & access
    DbSet<ApplicationUser> Users { get; }
    DbSet<ApplicationRole> Roles { get; }
    DbSet<IdentityUserRole<Guid>> UserRoles { get; }
    DbSet<IdentityUserLogin<Guid>> UserLogins { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<UserPermission> UserPermissions { get; }
    DbSet<UserSession> UserSessions { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<LoginHistory> LoginHistories { get; }
    DbSet<OtpCode> OtpCodes { get; }
    DbSet<AppModule> AppModules { get; }

    // ---- Platform
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<AppSetting> AppSettings { get; }
    DbSet<Notification> Notifications { get; }

    // ---- CRM module
    DbSet<Lead> Leads { get; }
    DbSet<LeadStatus> LeadStatuses { get; }
    DbSet<LeadSource> LeadSources { get; }
    DbSet<LeadActivity> LeadActivities { get; }
    DbSet<FollowUp> FollowUps { get; }
    DbSet<LeadImportJob> LeadImportJobs { get; }

    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
