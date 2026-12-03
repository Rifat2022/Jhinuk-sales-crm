using FluentValidation;
using Jhinuk.Application.Account;
using Jhinuk.Application.Auth;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Common.Models;
using Jhinuk.Domain.Identity;
using Jhinuk.Domain.Platform;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Admin;

// ---- DTOs

public sealed record UserListItemDto(
    Guid Id, string FullName, string? Email, string? PhoneNumber, string? AvatarUrl, UserType UserType, string? Designation,
    bool IsActive, IReadOnlyList<string> Roles, DateTimeOffset CreatedAt, DateTimeOffset? LastLoginAt, DateTimeOffset? LastSeenAt,
    int ActiveSessions);

public sealed record UserDetailDto(ProfileDto Profile, bool IsActive, bool IsLockedOut, IReadOnlyList<string> DirectPermissions,
    IReadOnlyList<string> EffectivePermissions);

public sealed record CreateUserInput(
    string FullName, string? Email, string? Phone, string Password, UserType UserType, IReadOnlyList<string> Roles,
    string? Designation, string? Department, string? EmployeeCode, DateOnly? JoiningDate);

public sealed record AdminUpdateUserInput(UpdateProfileInput Profile, string? Email, string? Phone, string? EmployeeCode,
    DateOnly? JoiningDate, UserType UserType, bool IsActive);

// ---- Requests

public sealed record ListUsersQuery : PageQuery, IRequest<PagedResult<UserListItemDto>>
{
    public UserType? UserType { get; init; }
    public string? Role { get; init; }
    public bool? IsActive { get; init; }
}

public sealed record GetUserQuery(Guid Id) : IRequest<UserDetailDto>;
public sealed record CreateUserCommand(CreateUserInput Input) : IRequest<Guid>;
public sealed record UpdateUserCommand(Guid Id, AdminUpdateUserInput Input) : IRequest<UserDetailDto>;
public sealed record SetUserAccessCommand(Guid Id, IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions) : IRequest<UserDetailDto>;
public sealed record ResetUserPasswordCommand(Guid Id, string NewPassword) : IRequest;
public sealed record GetUserSessionsQuery(Guid UserId, bool ActiveOnly) : IRequest<IReadOnlyList<SessionDto>>;
public sealed record RevokeUserSessionCommand(Guid UserId, Guid? SessionId) : IRequest;

public sealed record ListLoginHistoryQuery : PageQuery, IRequest<PagedResult<LoginHistoryDto>>
{
    public Guid? UserId { get; init; }
    public bool? Succeeded { get; init; }
    public string? Platform { get; init; }
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
}

/// <summary>Who is signed in right now (active sessions across all users).</summary>
public sealed record ListActiveSessionsQuery : PageQuery, IRequest<PagedResult<ActiveSessionDto>>;

public sealed record ActiveSessionDto(Guid Id, Guid UserId, string UserName, string? DeviceName, string Platform, string? Browser,
    string? OperatingSystem, string? IpAddress, string? Location, string LoginMethod, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt);

public sealed class CreateUserValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.Input.FullName).NotEmpty().MaximumLength(120).OverridePropertyName("fullName");
        RuleFor(x => x.Input.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Input.Email)).OverridePropertyName("email");
        RuleFor(x => x.Input.Phone).Matches(ValidationPatterns.BangladeshMobile).When(x => !string.IsNullOrWhiteSpace(x.Input.Phone))
            .WithMessage("Enter a valid mobile number (e.g. 01712345678).").OverridePropertyName("phone");
        RuleFor(x => x.Input).Must(i => !string.IsNullOrWhiteSpace(i.Email) || !string.IsNullOrWhiteSpace(i.Phone))
            .WithMessage("Enter an email address or a mobile number.").OverridePropertyName("email");
        RuleFor(x => x.Input.Password).NotEmpty().MinimumLength(6).MaximumLength(128).OverridePropertyName("password");
        RuleFor(x => x.Input.Roles).NotEmpty().WithMessage("Choose at least one role.").OverridePropertyName("roles");
    }
}

public sealed class UpdateUserValidator : AbstractValidator<UpdateUserCommand>
{
    public UpdateUserValidator()
    {
        RuleFor(x => x.Input.Profile.FullName).NotEmpty().MaximumLength(120).OverridePropertyName("fullName");
        RuleFor(x => x.Input.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Input.Email)).OverridePropertyName("email");
        RuleFor(x => x.Input.Phone).Matches(ValidationPatterns.BangladeshMobile).When(x => !string.IsNullOrWhiteSpace(x.Input.Phone))
            .OverridePropertyName("phone");
    }
}

public sealed class ResetUserPasswordValidator : AbstractValidator<ResetUserPasswordCommand>
{
    public ResetUserPasswordValidator() => RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(6).MaximumLength(128);
}

/// <summary>Account operations that need ASP.NET Identity (password hashing, normalisation); implemented in Infrastructure.</summary>
public interface IUserAccountManager
{
    Task<ApplicationUser> CreateAsync(ApplicationUser user, string password, IEnumerable<string> roles, CancellationToken ct);
    Task SetEmailAndPhoneAsync(ApplicationUser user, string? email, string? phone, CancellationToken ct);
    Task SetRolesAsync(ApplicationUser user, IEnumerable<string> roles, CancellationToken ct);
    Task ResetPasswordAsync(ApplicationUser user, string newPassword, CancellationToken ct);
    Task<bool> IsLockedOutAsync(ApplicationUser user);
    Task UnlockAsync(ApplicationUser user);
}

public sealed class UserManagementHandlers(
    IApplicationDbContext db, IUserAccountManager accounts, IPermissionService permissions, IAuthService auth,
    ICurrentUser currentUser, IAuditLogger audit, TimeProvider clock) :
    IRequestHandler<ListUsersQuery, PagedResult<UserListItemDto>>,
    IRequestHandler<GetUserQuery, UserDetailDto>,
    IRequestHandler<CreateUserCommand, Guid>,
    IRequestHandler<UpdateUserCommand, UserDetailDto>,
    IRequestHandler<SetUserAccessCommand, UserDetailDto>,
    IRequestHandler<ResetUserPasswordCommand>,
    IRequestHandler<GetUserSessionsQuery, IReadOnlyList<SessionDto>>,
    IRequestHandler<RevokeUserSessionCommand>,
    IRequestHandler<ListLoginHistoryQuery, PagedResult<LoginHistoryDto>>,
    IRequestHandler<ListActiveSessionsQuery, PagedResult<ActiveSessionDto>>
{
    public async Task<PagedResult<UserListItemDto>> Handle(ListUsersQuery request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var query = db.Users.AsNoTracking();
        if (request.UserType is { } type) query = query.Where(u => u.UserType == type);
        if (request.IsActive is { } active) query = query.Where(u => u.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = request.Search.LikePattern();
            query = query.Where(u => EF.Functions.ILike(u.FullName, pattern) || EF.Functions.ILike(u.Email ?? "", pattern)
                                     || EF.Functions.ILike(u.PhoneNumber ?? "", pattern) || EF.Functions.ILike(u.EmployeeCode ?? "", pattern));
        }
        if (!string.IsNullOrWhiteSpace(request.Role))
        {
            var role = request.Role.ToUpperInvariant();
            query = query.Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.NormalizedName == role)));
        }

        var page = await query.OrderByDescending(u => u.LastSeenAt ?? u.CreatedAt)
            .Select(u => new
            {
                u.Id, u.FullName, u.Email, u.PhoneNumber, u.AvatarUrl, u.UserType, u.Designation, u.IsActive, u.CreatedAt, u.LastLoginAt,
                u.LastSeenAt,
                Roles = (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == u.Id select r.Name!).ToList(),
                Sessions = db.UserSessions.Count(s => s.UserId == u.Id && s.RevokedAt == null && s.ExpiresAt > now)
            })
            .ToPagedAsync(request, ct);

        return new PagedResult<UserListItemDto>(page.Items.Select(u => new UserListItemDto(u.Id, u.FullName, u.Email, u.PhoneNumber, u.AvatarUrl,
            u.UserType, u.Designation, u.IsActive, u.Roles, u.CreatedAt, u.LastLoginAt, u.LastSeenAt, u.Sessions)).ToList(),
            page.Page, page.PageSize, page.TotalCount);
    }

    public Task<UserDetailDto> Handle(GetUserQuery request, CancellationToken ct) => LoadAsync(request.Id, ct);

    public async Task<Guid> Handle(CreateUserCommand request, CancellationToken ct)
    {
        var input = request.Input;
        await EnsureCanGrantRolesAsync(input.Roles, ct);
        var user = new ApplicationUser
        {
            FullName = input.FullName.Trim(), UserType = input.UserType, Designation = input.Designation?.Trim(),
            Department = input.Department?.Trim(), EmployeeCode = input.EmployeeCode?.Trim(), JoiningDate = input.JoiningDate,
            CreatedAt = clock.GetUtcNow()
        };
        await accounts.SetEmailAndPhoneAsync(user, input.Email, input.Phone, ct);
        await accounts.CreateAsync(user, input.Password, input.Roles, ct);
        await audit.LogAsync(AuditCategory.Security, "User.Created", nameof(ApplicationUser), user.Id.ToString(),
            $"{user.FullName} ({string.Join(", ", input.Roles)})", ct);
        return user.Id;
    }

    public async Task<UserDetailDto> Handle(UpdateUserCommand request, CancellationToken ct)
    {
        var user = await GetEditableAsync(request.Id, ct);
        var input = request.Input;
        AccountHandlers.ApplyProfile(user, input.Profile);
        user.EmployeeCode = string.IsNullOrWhiteSpace(input.EmployeeCode) ? null : input.EmployeeCode.Trim();
        user.JoiningDate = input.JoiningDate;
        user.UserType = input.UserType;
        await accounts.SetEmailAndPhoneAsync(user, input.Email, input.Phone, ct);

        var deactivated = user.IsActive && !input.IsActive;
        if (user.Id == currentUser.UserId && !input.IsActive)
            throw new ConflictException("user.self_deactivate", "You cannot deactivate your own account.");
        user.IsActive = input.IsActive;
        await db.SaveChangesAsync(ct);

        if (deactivated)
        {
            await auth.RevokeSessionsAsync(user.Id, null, "account_disabled", ct);
            await audit.LogAsync(AuditCategory.Security, "User.Deactivated", nameof(ApplicationUser), user.Id.ToString(), user.FullName, ct);
        }
        permissions.Invalidate(user.Id);
        return await LoadAsync(user.Id, ct);
    }

    public async Task<UserDetailDto> Handle(SetUserAccessCommand request, CancellationToken ct)
    {
        var user = await GetEditableAsync(request.Id, ct);
        await EnsureCanGrantRolesAsync(request.Roles, ct);
        if (user.Id == currentUser.UserId && !request.Roles.Any())
            throw new ConflictException("user.self_roles", "You cannot remove all of your own roles.");
        await accounts.SetRolesAsync(user, request.Roles, ct);

        var permissionIds = await db.Permissions.Where(p => request.Permissions.Contains(p.Code)).Select(p => p.Id).ToListAsync(ct);
        db.UserPermissions.RemoveRange(await db.UserPermissions.Where(p => p.UserId == user.Id).ToListAsync(ct));
        db.UserPermissions.AddRange(permissionIds.Select(id => new UserPermission { UserId = user.Id, PermissionId = id }));
        await db.SaveChangesAsync(ct);

        permissions.Invalidate(user.Id);
        await audit.LogAsync(AuditCategory.Security, "User.AccessChanged", nameof(ApplicationUser), user.Id.ToString(),
            $"Roles: {string.Join(", ", request.Roles)}; direct permissions: {string.Join(", ", request.Permissions)}", ct);
        return await LoadAsync(user.Id, ct);
    }

    public async Task Handle(ResetUserPasswordCommand request, CancellationToken ct)
    {
        var user = await GetEditableAsync(request.Id, ct);
        await accounts.ResetPasswordAsync(user, request.NewPassword, ct);
        await accounts.UnlockAsync(user);
        await auth.RevokeSessionsAsync(user.Id, null, "password_reset_by_admin", ct);
        await audit.LogAsync(AuditCategory.Security, "User.PasswordReset", nameof(ApplicationUser), user.Id.ToString(), user.FullName, ct);
    }

    public async Task<IReadOnlyList<SessionDto>> Handle(GetUserSessionsQuery request, CancellationToken ct) =>
        await SessionQueries.ForUser(db, request.UserId, currentUser.SessionId, request.ActiveOnly, clock.GetUtcNow()).Take(100).ToListAsync(ct);

    public async Task Handle(RevokeUserSessionCommand request, CancellationToken ct)
    {
        await GetEditableAsync(request.UserId, ct);
        await auth.RevokeSessionsAsync(request.UserId, request.SessionId, "revoked_by_admin", ct);
        await audit.LogAsync(AuditCategory.Security, "User.SessionRevoked", nameof(ApplicationUser), request.UserId.ToString(),
            request.SessionId is null ? "All sessions" : $"Session {request.SessionId}", ct);
    }

    public Task<PagedResult<LoginHistoryDto>> Handle(ListLoginHistoryQuery request, CancellationToken ct)
    {
        var source = db.LoginHistories.AsQueryable();
        if (request.UserId is { } userId) source = source.Where(h => h.UserId == userId);
        if (request.Succeeded is { } ok) source = source.Where(h => h.Succeeded == ok);
        if (!string.IsNullOrWhiteSpace(request.Platform)) source = source.Where(h => h.Platform == request.Platform);
        if (request.From is { } from) source = source.Where(h => h.CreatedAt >= from);
        if (request.To is { } to) source = source.Where(h => h.CreatedAt < to);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var pattern = request.Search.LikePattern();
            source = source.Where(h => EF.Functions.ILike(h.Login, pattern) || EF.Functions.ILike(h.IpAddress ?? "", pattern)
                                       || EF.Functions.ILike(h.DeviceName ?? "", pattern));
        }
        return SessionQueries.LoginHistory(db, source).ToPagedAsync(request, ct);
    }

    public Task<PagedResult<ActiveSessionDto>> Handle(ListActiveSessionsQuery request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return db.UserSessions.AsNoTracking()
            .Where(s => s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.LastSeenAt)
            .Select(s => new ActiveSessionDto(s.Id, s.UserId, s.User.FullName, s.DeviceName, s.Platform, s.Browser, s.OperatingSystem,
                s.IpAddress, s.Location, s.LoginMethod, s.CreatedAt, s.LastSeenAt))
            .ToPagedAsync(request, ct);
    }

    private async Task<UserDetailDto> LoadAsync(Guid id, CancellationToken ct)
    {
        var profile = await AccountHandlers.LoadProfileAsync(db, id, ct);
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == id, ct);
        var direct = await db.UserPermissions.Where(p => p.UserId == id).Select(p => p.Permission.Code).ToListAsync(ct);
        var effective = await permissions.GetPermissionsAsync(id, ct);
        return new UserDetailDto(profile, user.IsActive, await accounts.IsLockedOutAsync(user), direct, effective.Order().ToList());
    }

    /// <summary>Only a SuperAdmin may change another SuperAdmin.</summary>
    private async Task<ApplicationUser> GetEditableAsync(Guid id, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("User", id);
        if (user.Id != currentUser.UserId && await permissions.IsSuperAdminAsync(user.Id, ct)
            && !await permissions.IsSuperAdminAsync(currentUser.RequireUserId(), ct))
            throw new ForbiddenAccessException("Only a super admin can change another super admin.");
        return user;
    }

    private async Task EnsureCanGrantRolesAsync(IEnumerable<string> roles, CancellationToken ct)
    {
        if (roles.Contains(Roles.SuperAdmin, StringComparer.OrdinalIgnoreCase) && !await permissions.IsSuperAdminAsync(currentUser.RequireUserId(), ct))
            throw new ForbiddenAccessException("Only a super admin can grant the SuperAdmin role.");
    }
}
