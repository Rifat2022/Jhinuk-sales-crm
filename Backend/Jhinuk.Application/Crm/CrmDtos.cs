using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Identity;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Crm;

public sealed record StatusRefDto(Guid Id, string Name, string? NameBn, string Color, bool IsWon, bool IsClosed);
public sealed record SourceRefDto(Guid Id, string Name, string Icon, string Color);
public sealed record UserRefDto(Guid Id, string FullName, string? AvatarUrl);

public sealed record LeadListItemDto(
    Guid Id, string Name, string? BusinessName, string? Phone, string? WhatsApp, string? Email, string? PageUrl, string? City,
    long? FollowersCount, StatusRefDto Status, SourceRefDto Source, UserRefDto? AssignedTo, IReadOnlyList<string> Tags,
    decimal? EstimatedValue, DateTimeOffset? LastContactedAt, DateTimeOffset? NextFollowUpAt, DateTimeOffset CreatedAt);

public sealed record LeadDetailDto(
    Guid Id, string Name, string? BusinessName, string? PageUrl, string? Website, string? Phone, string? AlternatePhone,
    string? WhatsApp, string? Email, string? Address, string? City, string? Category, long? FollowersCount, long? LikesCount,
    int? PostsCount, decimal? Rating, decimal? EstimatedValue, string? Notes, IReadOnlyList<string> Tags,
    StatusRefDto Status, DateTimeOffset StatusChangedAt, SourceRefDto Source, string? SourceDetail, UserRefDto? AssignedTo,
    DateTimeOffset? AssignedAt, DateTimeOffset? LastContactedAt, DateTimeOffset? NextFollowUpAt, DateTimeOffset? ConvertedAt,
    string? ExternalId, Guid? ImportJobId, DateTimeOffset CreatedAt, UserRefDto? CreatedBy, DateTimeOffset? UpdatedAt,
    int ActivityCount, int OpenFollowUps);

public sealed record LeadInput(
    string Name, string? BusinessName, string? PageUrl, string? Website, string? Phone, string? AlternatePhone, string? WhatsApp,
    string? Email, string? Address, string? City, string? Category, long? FollowersCount, long? LikesCount, int? PostsCount,
    decimal? Rating, decimal? EstimatedValue, string? Notes, IReadOnlyList<string>? Tags, Guid SourceId, string? SourceDetail,
    Guid? StatusId, Guid? AssignedToId);

public sealed record DuplicateLeadDto(Guid Id, string Name, string? BusinessName, string? Phone, string? PageUrl, string MatchedOn,
    StatusRefDto Status, UserRefDto? AssignedTo);

public sealed record ActivityDto(
    Guid Id, Guid LeadId, string? LeadName, ActivityType Type, ActivityDirection Direction, ActivityOutcome Outcome, string? Notes,
    int? DurationMinutes, StatusRefDto? FromStatus, StatusRefDto? ToStatus, UserRefDto? User, DateTimeOffset OccurredAt);

public sealed record FollowUpDto(
    Guid Id, Guid LeadId, string LeadName, string? LeadBusinessName, string? LeadPhone, StatusRefDto LeadStatus, string Title,
    FollowUpType Type, DateTimeOffset StartAt, DateTimeOffset? EndAt, string? Location, string? MeetingLink, string? Notes,
    UserRefDto AssignedTo, FollowUpStatus Status, int ReminderMinutesBefore, DateTimeOffset? CompletedAt, string? Outcome,
    bool IsOverdue);

/// <summary>Row-level access: employees see their own leads unless they hold Crm.Leads.ViewAll.</summary>
public sealed class CrmAccess(IApplicationDbContext db, ICurrentUser currentUser, IPermissionService permissions)
{
    public async Task<bool> CanViewAllAsync(CancellationToken ct) =>
        await permissions.HasPermissionAsync(currentUser.RequireUserId(), Permissions.Crm.LeadsViewAll, ct);

    public async Task<bool> HasAsync(string permission, CancellationToken ct) =>
        await permissions.HasPermissionAsync(currentUser.RequireUserId(), permission, ct);

    /// <summary>Leads the current user may see (not deleted).</summary>
    public async Task<IQueryable<Lead>> VisibleLeadsAsync(CancellationToken ct, bool tracking = false)
    {
        var leads = (tracking ? db.Leads : db.Leads.AsNoTracking()).Where(l => !l.IsDeleted);
        if (await CanViewAllAsync(ct)) return leads;
        var me = currentUser.RequireUserId();
        return leads.Where(l => l.AssignedToId == me || (l.AssignedToId == null && l.CreatedBy == me));
    }

    public async Task<Lead> GetLeadForUpdateAsync(Guid id, CancellationToken ct) =>
        await (await VisibleLeadsAsync(ct, tracking: true)).FirstOrDefaultAsync(l => l.Id == id, ct)
        ?? throw new NotFoundException("Lead", id);

    public async Task EnsureVisibleAsync(Guid leadId, CancellationToken ct)
    {
        if (!await (await VisibleLeadsAsync(ct)).AnyAsync(l => l.Id == leadId, ct)) throw new NotFoundException("Lead", leadId);
    }

    public Guid UserId => currentUser.RequireUserId();
}

internal static class CrmProjections
{
    public static StatusRefDto ToRef(this LeadStatus s) => new(s.Id, s.Name, s.NameBn, s.Color, s.IsWon, s.IsClosed);
    public static SourceRefDto ToRef(this LeadSource s) => new(s.Id, s.Name, s.Icon, s.Color);

    public static async Task<Dictionary<Guid, UserRefDto>> UserRefsAsync(this IApplicationDbContext db, IEnumerable<Guid?> ids, CancellationToken ct)
    {
        var set = ids.Where(i => i is not null).Select(i => i!.Value).Distinct().ToList();
        if (set.Count == 0) return [];
        return await db.Users.AsNoTracking().Where(u => set.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new UserRefDto(u.Id, u.FullName, u.AvatarUrl), ct);
    }

    public static UserRefDto? Lookup(this Dictionary<Guid, UserRefDto> users, Guid? id) =>
        id is { } v && users.TryGetValue(v, out var u) ? u : null;
}
