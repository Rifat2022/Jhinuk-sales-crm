using System.Text.Json.Nodes;
using FluentValidation;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Common.Models;
using Jhinuk.Application.Settings;
using Jhinuk.Domain.Identity;
using Jhinuk.Domain.Platform;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Admin;

// ---- DTOs

public sealed record PermissionDto(string Code, string Name, string Module, string Group, string? Description);
public sealed record RoleDto(Guid Id, string Name, string? Description, bool IsSystem, int UserCount, IReadOnlyList<string> Permissions);
public sealed record RoleInput(string Name, string? Description, IReadOnlyList<string> Permissions);
public sealed record ModuleDto(string Code, string Name, string? Description, string Icon, bool IsEnabled, bool IsSystem, int SortOrder);
public sealed record AuditLogDto(long Id, AuditCategory Category, string Action, string? EntityType, string? EntityId, string? Summary,
    string? Changes, Guid? UserId, string? UserEmail, string? IpAddress, DateTimeOffset CreatedAt);

// ---- Requests

public sealed record ListPermissionsQuery : IRequest<IReadOnlyList<PermissionDto>>;
public sealed record ListRolesQuery : IRequest<IReadOnlyList<RoleDto>>;
public sealed record CreateRoleCommand(RoleInput Input) : IRequest<RoleDto>;
public sealed record UpdateRoleCommand(Guid Id, RoleInput Input) : IRequest<RoleDto>;
public sealed record DeleteRoleCommand(Guid Id) : IRequest;
public sealed record ListModulesQuery(bool EnabledOnly) : IRequest<IReadOnlyList<ModuleDto>>;
public sealed record SetModuleEnabledCommand(string Code, bool Enabled) : IRequest<ModuleDto>;
public sealed record GetSettingsQuery(string Group) : IRequest<JsonObject>;
public sealed record UpdateSettingsCommand(string Group, JsonObject Values) : IRequest<JsonObject>;

public sealed record ListAuditLogsQuery : PageQuery, IRequest<PagedResult<AuditLogDto>>
{
    public AuditCategory? Category { get; init; }
    public Guid? UserId { get; init; }
    public string? EntityType { get; init; }
    public string? EntityId { get; init; }
}

public sealed class RoleInputValidator : AbstractValidator<RoleInput>
{
    public RoleInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(60).Matches(@"^[A-Za-z][A-Za-z0-9 _-]*$")
            .WithMessage("Use letters, numbers, spaces, - or _.");
        RuleFor(x => x.Description).MaximumLength(300);
    }
}

public sealed class CreateRoleValidator : AbstractValidator<CreateRoleCommand>
{
    public CreateRoleValidator() => RuleFor(x => x.Input).SetValidator(new RoleInputValidator()).OverridePropertyName(string.Empty);
}

public sealed class UpdateRoleValidator : AbstractValidator<UpdateRoleCommand>
{
    public UpdateRoleValidator() => RuleFor(x => x.Input).SetValidator(new RoleInputValidator()).OverridePropertyName(string.Empty);
}

public sealed class AccessAndSystemHandlers(
    IApplicationDbContext db, IPermissionService permissions, ISettingsService settings, IAuditLogger audit, TimeProvider clock) :
    IRequestHandler<ListPermissionsQuery, IReadOnlyList<PermissionDto>>,
    IRequestHandler<ListRolesQuery, IReadOnlyList<RoleDto>>,
    IRequestHandler<CreateRoleCommand, RoleDto>,
    IRequestHandler<UpdateRoleCommand, RoleDto>,
    IRequestHandler<DeleteRoleCommand>,
    IRequestHandler<ListModulesQuery, IReadOnlyList<ModuleDto>>,
    IRequestHandler<SetModuleEnabledCommand, ModuleDto>,
    IRequestHandler<GetSettingsQuery, JsonObject>,
    IRequestHandler<UpdateSettingsCommand, JsonObject>,
    IRequestHandler<ListAuditLogsQuery, PagedResult<AuditLogDto>>
{
    public async Task<IReadOnlyList<PermissionDto>> Handle(ListPermissionsQuery request, CancellationToken ct) =>
        await db.Permissions.AsNoTracking().OrderBy(p => p.Module).ThenBy(p => p.Group).ThenBy(p => p.Code)
            .Select(p => new PermissionDto(p.Code, p.Name, p.Module, p.Group, p.Description)).ToListAsync(ct);

    public async Task<IReadOnlyList<RoleDto>> Handle(ListRolesQuery request, CancellationToken ct) =>
        await db.Roles.AsNoTracking().OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name)
            .Select(r => new RoleDto(r.Id, r.Name!, r.Description, r.IsSystem,
                db.UserRoles.Count(ur => ur.RoleId == r.Id),
                db.RolePermissions.Where(rp => rp.RoleId == r.Id).Select(rp => rp.Permission.Code).ToList()))
            .ToListAsync(ct);

    public async Task<RoleDto> Handle(CreateRoleCommand request, CancellationToken ct)
    {
        var name = request.Input.Name.Trim();
        if (await db.Roles.AnyAsync(r => r.NormalizedName == name.ToUpperInvariant(), ct))
            throw new ConflictException("role.duplicate", "A role with this name already exists.");
        var role = new ApplicationRole(name) { Description = request.Input.Description?.Trim(), CreatedAt = clock.GetUtcNow() };
        db.Roles.Add(role);
        await SetPermissionsAsync(role.Id, request.Input.Permissions, ct);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditCategory.Security, "Role.Created", nameof(ApplicationRole), role.Id.ToString(), name, ct);
        return await GetRoleAsync(role.Id, ct);
    }

    public async Task<RoleDto> Handle(UpdateRoleCommand request, CancellationToken ct)
    {
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == request.Id, ct) ?? throw new NotFoundException("Role", request.Id);
        if (role.Name == Roles.SuperAdmin) throw new ConflictException("role.protected", "The SuperAdmin role always has every permission.");
        var name = request.Input.Name.Trim();
        if (role.IsSystem && name != role.Name) throw new ConflictException("role.protected", "Built-in roles cannot be renamed.");
        if (await db.Roles.AnyAsync(r => r.Id != role.Id && r.NormalizedName == name.ToUpperInvariant(), ct))
            throw new ConflictException("role.duplicate", "A role with this name already exists.");

        role.Name = name;
        role.NormalizedName = name.ToUpperInvariant();
        role.Description = request.Input.Description?.Trim();
        db.RolePermissions.RemoveRange(await db.RolePermissions.Where(rp => rp.RoleId == role.Id).ToListAsync(ct));
        await SetPermissionsAsync(role.Id, request.Input.Permissions, ct);
        await db.SaveChangesAsync(ct);

        permissions.Invalidate();
        await audit.LogAsync(AuditCategory.Security, "Role.Updated", nameof(ApplicationRole), role.Id.ToString(),
            $"{name}: {string.Join(", ", request.Input.Permissions)}", ct);
        return await GetRoleAsync(role.Id, ct);
    }

    public async Task Handle(DeleteRoleCommand request, CancellationToken ct)
    {
        var role = await db.Roles.FirstOrDefaultAsync(r => r.Id == request.Id, ct) ?? throw new NotFoundException("Role", request.Id);
        if (role.IsSystem) throw new ConflictException("role.protected", "Built-in roles cannot be deleted.");
        if (await db.UserRoles.AnyAsync(ur => ur.RoleId == role.Id, ct))
            throw new ConflictException("role.in_use", "Remove this role from all users before deleting it.");
        db.RolePermissions.RemoveRange(await db.RolePermissions.Where(rp => rp.RoleId == role.Id).ToListAsync(ct));
        db.Roles.Remove(role);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditCategory.Security, "Role.Deleted", nameof(ApplicationRole), role.Id.ToString(), role.Name, ct);
    }

    public async Task<IReadOnlyList<ModuleDto>> Handle(ListModulesQuery request, CancellationToken ct) =>
        await db.AppModules.AsNoTracking().Where(m => !request.EnabledOnly || m.IsEnabled).OrderBy(m => m.SortOrder)
            .Select(m => new ModuleDto(m.Code, m.Name, m.Description, m.Icon, m.IsEnabled, m.IsSystem, m.SortOrder)).ToListAsync(ct);

    public async Task<ModuleDto> Handle(SetModuleEnabledCommand request, CancellationToken ct)
    {
        var module = await db.AppModules.FirstOrDefaultAsync(m => m.Code == request.Code, ct) ?? throw new NotFoundException("Module", request.Code);
        if (module.IsSystem && !request.Enabled) throw new ConflictException("module.protected", "The core module cannot be disabled.");
        module.IsEnabled = request.Enabled;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditCategory.System, request.Enabled ? "Module.Enabled" : "Module.Disabled", nameof(AppModule), module.Code, module.Name, ct);
        return new ModuleDto(module.Code, module.Name, module.Description, module.Icon, module.IsEnabled, module.IsSystem, module.SortOrder);
    }

    public Task<JsonObject> Handle(GetSettingsQuery request, CancellationToken ct) => settings.GetMaskedAsync(request.Group, ct);

    public async Task<JsonObject> Handle(UpdateSettingsCommand request, CancellationToken ct)
    {
        await settings.UpdateAsync(request.Group, request.Values, ct);
        await audit.LogAsync(AuditCategory.System, "Settings.Updated", "Settings", request.Group, null, ct);
        return await settings.GetMaskedAsync(request.Group, ct);
    }

    public Task<PagedResult<AuditLogDto>> Handle(ListAuditLogsQuery request, CancellationToken ct)
    {
        var query = db.AuditLogs.AsNoTracking();
        if (request.Category is { } category) query = query.Where(a => a.Category == category);
        if (request.UserId is { } userId) query = query.Where(a => a.UserId == userId);
        if (!string.IsNullOrWhiteSpace(request.EntityType)) query = query.Where(a => a.EntityType == request.EntityType);
        if (!string.IsNullOrWhiteSpace(request.EntityId)) query = query.Where(a => a.EntityId == request.EntityId);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = request.Search.LikePattern();
            query = query.Where(a => EF.Functions.ILike(a.Action, pattern) || EF.Functions.ILike(a.Summary ?? "", pattern)
                                     || EF.Functions.ILike(a.UserEmail ?? "", pattern));
        }
        return query.OrderByDescending(a => a.Id)
            .Select(a => new AuditLogDto(a.Id, a.Category, a.Action, a.EntityType, a.EntityId, a.Summary, a.Changes, a.UserId, a.UserEmail,
                a.IpAddress, a.CreatedAt))
            .ToPagedAsync(request, ct);
    }

    private async Task SetPermissionsAsync(Guid roleId, IReadOnlyList<string> codes, CancellationToken ct)
    {
        var ids = await db.Permissions.Where(p => codes.Contains(p.Code)).Select(p => p.Id).ToListAsync(ct);
        db.RolePermissions.AddRange(ids.Select(id => new RolePermission { RoleId = roleId, PermissionId = id }));
    }

    private async Task<RoleDto> GetRoleAsync(Guid id, CancellationToken ct) =>
        (await Handle(new ListRolesQuery(), ct)).First(r => r.Id == id);
}
