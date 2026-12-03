using System.Text.Json;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Domain.Common;
using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Identity;
using Jhinuk.Domain.Platform;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Jhinuk.Infrastructure.Persistence;

/// <summary>
/// Fills audit fields, turns deletes of soft-deletable entities into updates and records a change trail for
/// access-control and configuration entities. Lead history lives on the lead timeline instead.
/// </summary>
public sealed class AuditingInterceptor(ICurrentUser currentUser, TimeProvider clock) : SaveChangesInterceptor
{
    private static readonly HashSet<Type> AuditedTypes =
    [
        typeof(ApplicationUser), typeof(ApplicationRole), typeof(RolePermission), typeof(UserPermission), typeof(IdentityUserRole<Guid>),
        typeof(AppSetting), typeof(AppModule), typeof(LeadStatus), typeof(LeadSource)
    ];

    private static readonly string[] SensitiveFragments = ["password", "token", "secret", "hash", "stamp", "value", "nationalid"];

    private static readonly HashSet<string> NoiseProperties =
        ["UpdatedAt", "UpdatedBy", "LastLoginAt", "LastSeenAt", "AccessFailedCount", "LockoutEnd"];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context) Apply(context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context) Apply(context);
        return base.SavingChanges(eventData, result);
    }

    private void Apply(DbContext context)
    {
        var now = clock.GetUtcNow();
        var userId = currentUser.UserId;
        var logs = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (entry.Entity is ISoftDeletable softDeletable && entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                softDeletable.MarkDeleted(now);
            }

            if (entry.Entity is AuditableEntity auditable)
            {
                if (entry.State == EntityState.Added)
                {
                    if (auditable.CreatedAt == default) auditable.CreatedAt = now;
                    auditable.CreatedBy ??= userId;
                }
                else if (entry.State == EntityState.Modified)
                {
                    auditable.UpdatedAt = now;
                    auditable.UpdatedBy = userId;
                }
            }

            if (AuditedTypes.Contains(entry.Entity.GetType()) && entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                && CreateLog(entry, now, userId) is { } log)
                logs.Add(log);
        }

        if (logs.Count > 0) context.Set<AuditLog>().AddRange(logs);
    }

    private AuditLog? CreateLog(EntityEntry entry, DateTimeOffset now, Guid? userId)
    {
        var changes = new Dictionary<string, object?>();
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (NoiseProperties.Contains(name) || SensitiveFragments.Any(name.ToLowerInvariant().Contains)) continue;
            switch (entry.State)
            {
                case EntityState.Added when property.CurrentValue is not null:
                    changes[name] = property.CurrentValue;
                    break;
                case EntityState.Modified when property.IsModified && !Equals(property.OriginalValue, property.CurrentValue):
                    changes[name] = new { from = property.OriginalValue, to = property.CurrentValue };
                    break;
            }
        }
        if (entry.State == EntityState.Modified && changes.Count == 0 && entry.Entity is not AppSetting) return null;

        var type = entry.Entity.GetType().Name;
        var key = string.Join(",", entry.Properties.Where(p => p.Metadata.IsPrimaryKey()).Select(p => p.CurrentValue?.ToString()));
        var action = entry.State switch { EntityState.Added => "Created", EntityState.Deleted => "Deleted", _ => "Updated" };
        return new AuditLog
        {
            Category = AuditCategory.Data,
            UserId = userId,
            UserEmail = currentUser.Email,
            Action = $"{type}.{action}",
            EntityType = type,
            EntityId = key.Length > 64 ? key[..64] : key,
            Summary = entry.Entity switch
            {
                ApplicationUser u => $"{action} user {u.FullName}",
                ApplicationRole r => $"{action} role {r.Name}",
                AppSetting s => $"{action} {s.Key} settings",
                LeadStatus s => $"{action} lead status {s.Name}",
                LeadSource s => $"{action} lead source {s.Name}",
                AppModule m => $"{action} module {m.Name}",
                _ => $"{action} {type}"
            },
            Changes = changes.Count == 0 ? null : JsonSerializer.Serialize(changes),
            CorrelationId = currentUser.CorrelationId,
            IpAddress = currentUser.IpAddress,
            CreatedAt = now
        };
    }
}
