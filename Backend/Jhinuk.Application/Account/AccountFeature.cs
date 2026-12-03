using FluentValidation;
using Jhinuk.Application.Auth;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Common.Models;
using Jhinuk.Domain.Identity;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Account;

// ---- DTOs

public sealed record ProfileDto(
    Guid Id, string FullName, string? Email, string? PhoneNumber, string? WhatsApp, string? AvatarUrl, UserType UserType,
    string? Designation, string? Department, string? EmployeeCode, DateOnly? DateOfBirth, Gender Gender, string? Address,
    string? City, string? NationalId, string? EmergencyContactName, string? EmergencyContactPhone, DateOnly? JoiningDate,
    string? Bio, string? WorkingHours, string PreferredLanguage, bool EmailConfirmed, bool PhoneNumberConfirmed,
    DateTimeOffset CreatedAt, DateTimeOffset? LastLoginAt, IReadOnlyList<string> Roles, IReadOnlyList<string> LinkedLogins,
    int ProfileCompletion, IReadOnlyList<string> MissingFields);

public sealed record UpdateProfileInput(
    string FullName, string? WhatsApp, string? Designation, string? Department, DateOnly? DateOfBirth, Gender Gender,
    string? Address, string? City, string? NationalId, string? EmergencyContactName, string? EmergencyContactPhone,
    string? Bio, string? WorkingHours, string? PreferredLanguage);

public sealed record SessionDto(
    Guid Id, string? DeviceName, string Platform, string? Browser, string? OperatingSystem, string? IpAddress, string? Location,
    string LoginMethod, DateTimeOffset CreatedAt, DateTimeOffset LastSeenAt, DateTimeOffset ExpiresAt, DateTimeOffset? RevokedAt,
    string? RevokedReason, bool IsActive, bool IsCurrent);

public sealed record LoginHistoryDto(
    long Id, Guid? UserId, string? UserName, string Login, bool Succeeded, string? FailureReason, string Method, string Platform,
    string? DeviceName, string? Browser, string? OperatingSystem, string? IpAddress, string? Location, DateTimeOffset CreatedAt);

// ---- Requests

public sealed record GetMyProfileQuery : IRequest<ProfileDto>;
public sealed record UpdateMyProfileCommand(UpdateProfileInput Input) : IRequest<ProfileDto>;
public sealed record UploadAvatarCommand(Stream Content, string FileName) : IRequest<ProfileDto>;
public sealed record GetMySessionsQuery : IRequest<IReadOnlyList<SessionDto>>;
public sealed record RevokeMySessionCommand(Guid SessionId) : IRequest;
public sealed record RevokeMyOtherSessionsCommand : IRequest<int>;
public sealed record GetMyLoginHistoryQuery : PageQuery, IRequest<PagedResult<LoginHistoryDto>>;

public sealed class UpdateProfileValidator : AbstractValidator<UpdateMyProfileCommand>
{
    public UpdateProfileValidator()
    {
        RuleFor(x => x.Input.FullName).NotEmpty().MaximumLength(120).OverridePropertyName("fullName");
        RuleFor(x => x.Input.WhatsApp).MaximumLength(30).OverridePropertyName("whatsApp");
        RuleFor(x => x.Input.Designation).MaximumLength(100).OverridePropertyName("designation");
        RuleFor(x => x.Input.Department).MaximumLength(100).OverridePropertyName("department");
        RuleFor(x => x.Input.Address).MaximumLength(500).OverridePropertyName("address");
        RuleFor(x => x.Input.City).MaximumLength(100).OverridePropertyName("city");
        RuleFor(x => x.Input.NationalId).MaximumLength(30).OverridePropertyName("nationalId");
        RuleFor(x => x.Input.EmergencyContactName).MaximumLength(120).OverridePropertyName("emergencyContactName");
        RuleFor(x => x.Input.EmergencyContactPhone).MaximumLength(30).OverridePropertyName("emergencyContactPhone");
        RuleFor(x => x.Input.Bio).MaximumLength(1000).OverridePropertyName("bio");
        RuleFor(x => x.Input.WorkingHours).MaximumLength(50).OverridePropertyName("workingHours");
        RuleFor(x => x.Input.PreferredLanguage).Must(l => l is null or "en" or "bn").OverridePropertyName("preferredLanguage");
        RuleFor(x => x.Input.DateOfBirth).Must(d => d is null || d < DateOnly.FromDateTime(DateTime.UtcNow))
            .WithMessage("Date of birth must be in the past.").OverridePropertyName("dateOfBirth");
    }
}

/// <summary>How complete a profile is; shown on the profile page and to admins.</summary>
public static class ProfileCompletion
{
    private static readonly (string Field, Func<ApplicationUser, bool> Filled)[] Employee =
    [
        ("fullName", u => !string.IsNullOrWhiteSpace(u.FullName)),
        ("email", u => !string.IsNullOrWhiteSpace(u.Email)),
        ("phoneNumber", u => !string.IsNullOrWhiteSpace(u.PhoneNumber)),
        ("avatar", u => u.AvatarUrl is not null),
        ("designation", u => !string.IsNullOrWhiteSpace(u.Designation)),
        ("department", u => !string.IsNullOrWhiteSpace(u.Department)),
        ("dateOfBirth", u => u.DateOfBirth is not null),
        ("gender", u => u.Gender != Gender.Unspecified),
        ("address", u => !string.IsNullOrWhiteSpace(u.Address)),
        ("nationalId", u => !string.IsNullOrWhiteSpace(u.NationalId)),
        ("emergencyContactPhone", u => !string.IsNullOrWhiteSpace(u.EmergencyContactPhone)),
        ("workingHours", u => !string.IsNullOrWhiteSpace(u.WorkingHours))
    ];

    private static readonly (string Field, Func<ApplicationUser, bool> Filled)[] Customer =
    [
        ("fullName", u => !string.IsNullOrWhiteSpace(u.FullName)),
        ("email", u => !string.IsNullOrWhiteSpace(u.Email)),
        ("phoneNumber", u => !string.IsNullOrWhiteSpace(u.PhoneNumber)),
        ("avatar", u => u.AvatarUrl is not null),
        ("address", u => !string.IsNullOrWhiteSpace(u.Address)),
        ("city", u => !string.IsNullOrWhiteSpace(u.City))
    ];

    public static (int Percent, IReadOnlyList<string> Missing) Calculate(ApplicationUser user)
    {
        var fields = user.UserType == UserType.Customer ? Customer : Employee;
        var missing = fields.Where(f => !f.Filled(user)).Select(f => f.Field).ToList();
        return ((int)Math.Round(100.0 * (fields.Length - missing.Count) / fields.Length), missing);
    }
}

public sealed class AccountHandlers(
    IApplicationDbContext db, ICurrentUser currentUser, IFileStorage files, IAuthService auth, TimeProvider clock) :
    IRequestHandler<GetMyProfileQuery, ProfileDto>,
    IRequestHandler<UpdateMyProfileCommand, ProfileDto>,
    IRequestHandler<UploadAvatarCommand, ProfileDto>,
    IRequestHandler<GetMySessionsQuery, IReadOnlyList<SessionDto>>,
    IRequestHandler<RevokeMySessionCommand>,
    IRequestHandler<RevokeMyOtherSessionsCommand, int>,
    IRequestHandler<GetMyLoginHistoryQuery, PagedResult<LoginHistoryDto>>
{
    public Task<ProfileDto> Handle(GetMyProfileQuery request, CancellationToken ct) => LoadProfileAsync(db, currentUser.RequireUserId(), ct);

    public async Task<ProfileDto> Handle(UpdateMyProfileCommand request, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == currentUser.RequireUserId(), ct)
                   ?? throw new NotFoundException("User", currentUser.UserId!);
        ApplyProfile(user, request.Input);
        await db.SaveChangesAsync(ct);
        return await LoadProfileAsync(db, user.Id, ct);
    }

    public async Task<ProfileDto> Handle(UploadAvatarCommand request, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == currentUser.RequireUserId(), ct)
                   ?? throw new NotFoundException("User", currentUser.UserId!);
        var old = user.AvatarUrl;
        user.AvatarUrl = await files.SaveImageAsync(request.Content, request.FileName, "avatars", ct);
        await db.SaveChangesAsync(ct);
        await files.DeleteAsync(old, ct);
        return await LoadProfileAsync(db, user.Id, ct);
    }

    public async Task<IReadOnlyList<SessionDto>> Handle(GetMySessionsQuery request, CancellationToken ct) =>
        await SessionQueries.ForUser(db, currentUser.RequireUserId(), currentUser.SessionId, activeOnly: false, clock.GetUtcNow())
            .Take(50).ToListAsync(ct);

    public async Task Handle(RevokeMySessionCommand request, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        if (!await db.UserSessions.AnyAsync(s => s.Id == request.SessionId && s.UserId == userId, ct))
            throw new NotFoundException("Session", request.SessionId);
        await auth.RevokeSessionsAsync(userId, request.SessionId, "signed_out_by_user", ct);
    }

    public async Task<int> Handle(RevokeMyOtherSessionsCommand request, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var now = clock.GetUtcNow();
        var others = await db.UserSessions
            .Where(s => s.UserId == userId && s.Id != currentUser.SessionId && s.RevokedAt == null && s.ExpiresAt > now)
            .Select(s => s.Id).ToListAsync(ct);
        foreach (var id in others) await auth.RevokeSessionsAsync(userId, id, "signed_out_by_user", ct);
        return others.Count;
    }

    public Task<PagedResult<LoginHistoryDto>> Handle(GetMyLoginHistoryQuery request, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        return SessionQueries.LoginHistory(db, db.LoginHistories.Where(h => h.UserId == userId)).ToPagedAsync(request, ct);
    }

    internal static void ApplyProfile(ApplicationUser user, UpdateProfileInput input)
    {
        static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        user.FullName = input.FullName.Trim();
        user.WhatsApp = Clean(input.WhatsApp);
        user.Designation = Clean(input.Designation);
        user.Department = Clean(input.Department);
        user.DateOfBirth = input.DateOfBirth;
        user.Gender = input.Gender;
        user.Address = Clean(input.Address);
        user.City = Clean(input.City);
        user.NationalId = Clean(input.NationalId);
        user.EmergencyContactName = Clean(input.EmergencyContactName);
        user.EmergencyContactPhone = Clean(input.EmergencyContactPhone);
        user.Bio = Clean(input.Bio);
        user.WorkingHours = Clean(input.WorkingHours);
        if (input.PreferredLanguage is not null) user.PreferredLanguage = input.PreferredLanguage;
    }

    internal static async Task<ProfileDto> LoadProfileAsync(IApplicationDbContext db, Guid userId, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId, ct) ?? throw new NotFoundException("User", userId);
        var roles = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId == userId select r.Name!)
            .ToListAsync(ct);
        var logins = await db.UserLogins.Where(l => l.UserId == userId).Select(l => l.LoginProvider).ToListAsync(ct);
        var (percent, missing) = ProfileCompletion.Calculate(u);
        return new ProfileDto(u.Id, u.FullName, u.Email, u.PhoneNumber, u.WhatsApp, u.AvatarUrl, u.UserType, u.Designation, u.Department,
            u.EmployeeCode, u.DateOfBirth, u.Gender, u.Address, u.City, u.NationalId, u.EmergencyContactName, u.EmergencyContactPhone,
            u.JoiningDate, u.Bio, u.WorkingHours, u.PreferredLanguage, u.EmailConfirmed, u.PhoneNumberConfirmed, u.CreatedAt,
            u.LastLoginAt, roles, logins, percent, missing);
    }
}

public static class SessionQueries
{
    public static IQueryable<SessionDto> ForUser(IApplicationDbContext db, Guid userId, Guid? currentSessionId, bool activeOnly, DateTimeOffset now)
    {
        var query = db.UserSessions.AsNoTracking().Where(s => s.UserId == userId);
        if (activeOnly) query = query.Where(s => s.RevokedAt == null && s.ExpiresAt > now);
        return query
            .OrderByDescending(s => s.RevokedAt == null && s.ExpiresAt > now).ThenByDescending(s => s.LastSeenAt)
            .Select(s => new SessionDto(s.Id, s.DeviceName, s.Platform, s.Browser, s.OperatingSystem, s.IpAddress, s.Location,
                s.LoginMethod, s.CreatedAt, s.LastSeenAt, s.ExpiresAt, s.RevokedAt, s.RevokedReason,
                s.RevokedAt == null && s.ExpiresAt > now, s.Id == currentSessionId));
    }

    /// <summary>Newest first.</summary>
    public static IQueryable<LoginHistoryDto> LoginHistory(IApplicationDbContext db, IQueryable<LoginHistory> source) =>
        from h in source.AsNoTracking()
        join u in db.Users on h.UserId equals u.Id into users
        from u in users.DefaultIfEmpty()
        orderby h.CreatedAt descending
        select new LoginHistoryDto(h.Id, h.UserId, u != null ? u.FullName : null, h.Login, h.Succeeded, h.FailureReason, h.Method,
            h.Platform, h.DeviceName, h.Browser, h.OperatingSystem, h.IpAddress, h.Location, h.CreatedAt);
}
