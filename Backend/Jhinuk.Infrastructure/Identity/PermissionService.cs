using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Domain.Identity;
using Jhinuk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Jhinuk.Infrastructure.Identity;

/// <summary>
/// Resolves effective permissions from the database (roles + direct grants), limited to enabled modules. Results are
/// cached briefly and invalidated whenever roles or permissions change, so changes apply without signing in again.
/// </summary>
public sealed class PermissionService(ApplicationDbContext db, IMemoryCache cache) : IPermissionService
{
    private static int _generation;

    public async Task<IReadOnlySet<string>> GetPermissionsAsync(Guid userId, CancellationToken ct) =>
        (await cache.GetOrCreateAsync($"perm:{_generation}:{userId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
            return await LoadAsync(userId, ct);
        }))!;

    public async Task<bool> HasPermissionAsync(Guid userId, string permission, CancellationToken ct) =>
        (await GetPermissionsAsync(userId, ct)).Contains(permission);

    public async Task<bool> IsSuperAdminAsync(Guid userId, CancellationToken ct) =>
        await (from ur in db.UserRoles
               join r in db.Roles on ur.RoleId equals r.Id
               where ur.UserId == userId && r.Name == Roles.SuperAdmin
               select ur).AnyAsync(ct);

    public void Invalidate(Guid? userId = null)
    {
        if (userId is null) Interlocked.Increment(ref _generation);
        else cache.Remove($"perm:{_generation}:{userId}");
    }

    private async Task<IReadOnlySet<string>> LoadAsync(Guid userId, CancellationToken ct)
    {
        var active = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => (bool?)u.IsActive).FirstOrDefaultAsync(ct);
        if (active != true) return new HashSet<string>();

        var enabledModules = db.AppModules.Where(m => m.IsEnabled).Select(m => m.Code);
        if (await IsSuperAdminAsync(userId, ct))
            return (await db.Permissions.AsNoTracking().Where(p => enabledModules.Contains(p.Module)).Select(p => p.Code).ToListAsync(ct)).ToHashSet();

        var fromRoles = from ur in db.UserRoles
                        join rp in db.RolePermissions on ur.RoleId equals rp.RoleId
                        where ur.UserId == userId && enabledModules.Contains(rp.Permission.Module)
                        select rp.Permission.Code;
        var direct = db.UserPermissions.Where(up => up.UserId == userId && enabledModules.Contains(up.Permission.Module)).Select(up => up.Permission.Code);
        return (await fromRoles.Union(direct).ToListAsync(ct)).ToHashSet();
    }
}
