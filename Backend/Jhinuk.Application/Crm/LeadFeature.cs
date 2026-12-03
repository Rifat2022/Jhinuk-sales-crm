using FluentValidation;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Common.Models;
using Jhinuk.Application.Settings;
using Jhinuk.Domain.Common;
using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Identity;
using Jhinuk.Domain.Platform;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Crm;

// ---- Requests

public record LeadFilter : PageQuery
{
    public Guid[]? StatusIds { get; init; }
    public Guid[]? SourceIds { get; init; }
    public Guid? AssignedToId { get; init; }
    public bool Unassigned { get; init; }
    /// <summary>Only leads assigned to the current user.</summary>
    public bool Mine { get; init; }
    public string? Tag { get; init; }
    /// <summary>today, overdue, upcoming, none.</summary>
    public string? FollowUp { get; init; }
    public bool IncludeClosed { get; init; } = true;
    public DateTimeOffset? CreatedFrom { get; init; }
    public DateTimeOffset? CreatedTo { get; init; }
    public Guid? ImportJobId { get; init; }
}

public sealed record ListLeadsQuery : LeadFilter, IRequest<PagedResult<LeadListItemDto>>;
public sealed record GetLeadQuery(Guid Id) : IRequest<LeadDetailDto>;
public sealed record CreateLeadCommand(LeadInput Input) : IRequest<LeadDetailDto>;
public sealed record UpdateLeadCommand(Guid Id, LeadInput Input) : IRequest<LeadDetailDto>;
public sealed record DeleteLeadCommand(Guid Id) : IRequest;
public sealed record ChangeLeadStatusCommand(Guid Id, Guid StatusId, string? Note) : IRequest<LeadDetailDto>;
public sealed record AssignLeadsCommand(IReadOnlyList<Guid> LeadIds, Guid? AssignedToId) : IRequest<int>;
public sealed record BulkChangeStatusCommand(IReadOnlyList<Guid> LeadIds, Guid StatusId) : IRequest<int>;
public sealed record BulkDeleteLeadsCommand(IReadOnlyList<Guid> LeadIds) : IRequest<int>;
public sealed record FindDuplicateLeadsQuery(string? Phone, string? PageUrl, string? Email, Guid? ExcludeId) : IRequest<IReadOnlyList<DuplicateLeadDto>>;
public sealed record ExportLeadsQuery : LeadFilter, IRequest<ExportFile>
{
    public string Format { get; init; } = "xlsx";
}
public sealed record GetPipelineQuery : IRequest<IReadOnlyList<PipelineColumnDto>>
{
    public bool Mine { get; init; }
    public Guid? AssignedToId { get; init; }
    public Guid? SourceId { get; init; }
    public string? Search { get; init; }
    public int PerColumn { get; init; } = 30;
}
public sealed record ListLeadTagsQuery : IRequest<IReadOnlyList<string>>;

public sealed record PipelineColumnDto(StatusRefDto Status, int Total, decimal? TotalValue, IReadOnlyList<LeadListItemDto> Leads);

public sealed class LeadInputValidator : AbstractValidator<LeadInput>
{
    public LeadInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.BusinessName).MaximumLength(200);
        RuleFor(x => x.PageUrl).MaximumLength(1000);
        RuleFor(x => x.Website).MaximumLength(500);
        RuleFor(x => x.Phone).MaximumLength(40);
        RuleFor(x => x.AlternatePhone).MaximumLength(40);
        RuleFor(x => x.WhatsApp).MaximumLength(40);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.City).MaximumLength(100);
        RuleFor(x => x.Category).MaximumLength(150);
        RuleFor(x => x.Notes).MaximumLength(4000);
        RuleFor(x => x.SourceDetail).MaximumLength(300);
        RuleFor(x => x.FollowersCount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.LikesCount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.PostsCount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Rating).InclusiveBetween(0, 5);
        RuleFor(x => x.EstimatedValue).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SourceId).NotEmpty().WithMessage("Choose where this lead came from.");
        RuleFor(x => x.Tags).Must(t => t is null || (t.Count <= 20 && t.All(s => s.Length <= 40))).WithMessage("Up to 20 tags of 40 characters.");
        RuleFor(x => x).Must(x => !string.IsNullOrWhiteSpace(x.Phone) || !string.IsNullOrWhiteSpace(x.PageUrl)
                                  || !string.IsNullOrWhiteSpace(x.Email) || !string.IsNullOrWhiteSpace(x.WhatsApp) || !string.IsNullOrWhiteSpace(x.Website))
            .WithName("phone").WithMessage("Add at least one way to reach the lead (mobile, WhatsApp, email, page or website link).");
    }
}

public sealed class CreateLeadValidator : AbstractValidator<CreateLeadCommand>
{
    public CreateLeadValidator() => RuleFor(x => x.Input).SetValidator(new LeadInputValidator()).OverridePropertyName(string.Empty);
}

public sealed class UpdateLeadValidator : AbstractValidator<UpdateLeadCommand>
{
    public UpdateLeadValidator() => RuleFor(x => x.Input).SetValidator(new LeadInputValidator()).OverridePropertyName(string.Empty);
}

public sealed class LeadHandlers(
    IApplicationDbContext db, CrmAccess access, ISettingsService settings, INotificationService notifications,
    IExportService export, IAuditLogger audit, TimeProvider clock) :
    IRequestHandler<ListLeadsQuery, PagedResult<LeadListItemDto>>,
    IRequestHandler<GetLeadQuery, LeadDetailDto>,
    IRequestHandler<CreateLeadCommand, LeadDetailDto>,
    IRequestHandler<UpdateLeadCommand, LeadDetailDto>,
    IRequestHandler<DeleteLeadCommand>,
    IRequestHandler<ChangeLeadStatusCommand, LeadDetailDto>,
    IRequestHandler<AssignLeadsCommand, int>,
    IRequestHandler<BulkChangeStatusCommand, int>,
    IRequestHandler<BulkDeleteLeadsCommand, int>,
    IRequestHandler<FindDuplicateLeadsQuery, IReadOnlyList<DuplicateLeadDto>>,
    IRequestHandler<ExportLeadsQuery, ExportFile>,
    IRequestHandler<GetPipelineQuery, IReadOnlyList<PipelineColumnDto>>,
    IRequestHandler<ListLeadTagsQuery, IReadOnlyList<string>>
{
    public async Task<PagedResult<LeadListItemDto>> Handle(ListLeadsQuery request, CancellationToken ct)
    {
        var query = Sort(await FilterAsync(request, ct), request.SortBy, request.Descending);
        return await Project(query).ToPagedAsync(request, ct);
    }

    public Task<LeadDetailDto> Handle(GetLeadQuery request, CancellationToken ct) => LoadAsync(request.Id, ct);

    public async Task<LeadDetailDto> Handle(CreateLeadCommand request, CancellationToken ct)
    {
        var input = request.Input;
        var crm = await settings.GetAsync<CrmSettings>(ct);
        if (crm.BlockDuplicates)
        {
            var duplicates = await Handle(new FindDuplicateLeadsQuery(input.Phone, input.PageUrl, input.Email, null), ct);
            if (duplicates.Count > 0)
                throw new ConflictException("lead.duplicate",
                    $"This lead already exists: {duplicates[0].Name} (matched on {duplicates[0].MatchedOn}).");
        }

        var now = clock.GetUtcNow();
        var status = await ResolveStatusAsync(input.StatusId, ct);
        await EnsureSourceAsync(input.SourceId, ct);
        var lead = Lead.Create(input.Name, input.SourceId, status, now);
        Apply(lead, input);
        db.Leads.Add(lead);

        var assignee = input.AssignedToId;
        if (assignee is not null && assignee != access.UserId && !await access.HasAsync(Permissions.Crm.LeadsAssign, ct))
            throw new ForbiddenAccessException("You can only assign new leads to yourself.");
        if (assignee is null && crm.AutoAssignRoundRobin) assignee = await LeastLoadedModeratorAsync(ct);
        assignee ??= await access.CanViewAllAsync(ct) ? null : access.UserId; // a moderator's own lead stays theirs
        if (assignee is not null) await AssignAsync(lead, assignee, now, ct);

        lead.Activities.Add(LeadActivity.Create(lead.Id, ActivityType.System, access.UserId, now, "Lead created"));
        await db.SaveChangesAsync(ct);
        return await LoadAsync(lead.Id, ct);
    }

    public async Task<LeadDetailDto> Handle(UpdateLeadCommand request, CancellationToken ct)
    {
        var lead = await access.GetLeadForUpdateAsync(request.Id, ct);
        var input = request.Input;
        var crm = await settings.GetAsync<CrmSettings>(ct);
        if (crm.BlockDuplicates)
        {
            var duplicates = await Handle(new FindDuplicateLeadsQuery(input.Phone, input.PageUrl, input.Email, lead.Id), ct);
            if (duplicates.Count > 0)
                throw new ConflictException("lead.duplicate", $"Another lead already uses this contact: {duplicates[0].Name} ({duplicates[0].MatchedOn}).");
        }

        await EnsureSourceAsync(input.SourceId, ct);
        lead.Rename(input.Name);
        lead.SourceId = input.SourceId;
        Apply(lead, input);
        var now = clock.GetUtcNow();
        if (input.StatusId is { } statusId && statusId != lead.StatusId)
            lead.ChangeStatus(await ResolveStatusAsync(statusId, ct), access.UserId, now);
        if (input.AssignedToId != lead.AssignedToId && await access.HasAsync(Permissions.Crm.LeadsAssign, ct))
            await AssignAsync(lead, input.AssignedToId, now, ct);

        await db.SaveChangesAsync(ct);
        return await LoadAsync(lead.Id, ct);
    }

    public async Task Handle(DeleteLeadCommand request, CancellationToken ct)
    {
        var lead = await access.GetLeadForUpdateAsync(request.Id, ct);
        lead.MarkDeleted(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditCategory.Data, "Lead.Deleted", nameof(Lead), lead.Id.ToString(), lead.Name, ct);
    }

    public async Task<LeadDetailDto> Handle(ChangeLeadStatusCommand request, CancellationToken ct)
    {
        var lead = await access.GetLeadForUpdateAsync(request.Id, ct);
        lead.ChangeStatus(await ResolveStatusAsync(request.StatusId, ct), access.UserId, clock.GetUtcNow(), request.Note);
        await db.SaveChangesAsync(ct);
        return await LoadAsync(lead.Id, ct);
    }

    public async Task<int> Handle(AssignLeadsCommand request, CancellationToken ct)
    {
        if (request.AssignedToId is { } userId && !await db.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct))
            throw RequestValidationException.For("assignedToId", "Choose an active employee.");
        var ids = request.LeadIds.Distinct().ToList();
        var leads = await (await access.VisibleLeadsAsync(ct, tracking: true)).Where(l => ids.Contains(l.Id)).ToListAsync(ct);
        var now = clock.GetUtcNow();
        var changed = 0;
        foreach (var lead in leads)
            if (await AssignAsync(lead, request.AssignedToId, now, ct, notify: leads.Count == 1)) changed++;
        if (changed > 1 && request.AssignedToId is { } assignee && assignee != access.UserId)
            notifications.Add(assignee, NotificationType.LeadAssigned, $"{changed} leads assigned to you", null, "/crm/leads?mine=true");
        await db.SaveChangesAsync(ct);
        return changed;
    }

    public async Task<int> Handle(BulkChangeStatusCommand request, CancellationToken ct)
    {
        var status = await ResolveStatusAsync(request.StatusId, ct);
        var ids = request.LeadIds.Distinct().ToList();
        var leads = await (await access.VisibleLeadsAsync(ct, tracking: true)).Where(l => ids.Contains(l.Id)).ToListAsync(ct);
        var now = clock.GetUtcNow();
        var changed = leads.Count(lead => lead.ChangeStatus(status, access.UserId, now) is not null);
        await db.SaveChangesAsync(ct);
        return changed;
    }

    public async Task<int> Handle(BulkDeleteLeadsCommand request, CancellationToken ct)
    {
        var ids = request.LeadIds.Distinct().ToList();
        var leads = await (await access.VisibleLeadsAsync(ct, tracking: true)).Where(l => ids.Contains(l.Id)).ToListAsync(ct);
        var now = clock.GetUtcNow();
        leads.ForEach(l => l.MarkDeleted(now));
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditCategory.Data, "Lead.BulkDeleted", nameof(Lead), null, $"{leads.Count} leads", ct);
        return leads.Count;
    }

    /// <summary>Checks all leads (not only visible ones) so a moderator cannot create a lead someone else already works on.</summary>
    public async Task<IReadOnlyList<DuplicateLeadDto>> Handle(FindDuplicateLeadsQuery request, CancellationToken ct)
    {
        var phone = ContactNormalizer.Phone(request.Phone);
        var url = ContactNormalizer.Url(request.PageUrl);
        var email = ContactNormalizer.Email(request.Email);
        if (phone is null && url is null && email is null) return [];

        var matches = await db.Leads.AsNoTracking()
            .Where(l => !l.IsDeleted && l.Id != request.ExcludeId
                        && ((phone != null && l.PhoneNormalized == phone) || (url != null && l.PageUrlNormalized == url)
                            || (email != null && l.EmailNormalized == email)))
            .Take(5)
            .Select(l => new { l.Id, l.Name, l.BusinessName, l.Phone, l.PageUrl, l.PhoneNormalized, l.PageUrlNormalized, l.Status, l.AssignedToId })
            .ToListAsync(ct);
        var users = await db.UserRefsAsync(matches.Select(m => m.AssignedToId), ct);
        return matches.Select(m => new DuplicateLeadDto(m.Id, m.Name, m.BusinessName, m.Phone, m.PageUrl,
            phone != null && m.PhoneNormalized == phone ? "mobile" : url != null && m.PageUrlNormalized == url ? "page link" : "email",
            m.Status.ToRef(), users.Lookup(m.AssignedToId))).ToList();
    }

    public async Task<ExportFile> Handle(ExportLeadsQuery request, CancellationToken ct)
    {
        var rows = await Project(Sort(await FilterAsync(request, ct), request.SortBy, request.Descending)).Take(20000).ToListAsync(ct);
        ExportColumn<LeadListItemDto>[] columns =
        [
            new("Name", r => r.Name), new("Business / page", r => r.BusinessName), new("Mobile", r => r.Phone),
            new("WhatsApp", r => r.WhatsApp), new("Email", r => r.Email), new("Page link", r => r.PageUrl), new("City", r => r.City),
            new("Followers", r => r.FollowersCount), new("Status", r => r.Status.Name), new("Source", r => r.Source.Name),
            new("Assigned to", r => r.AssignedTo?.FullName), new("Tags", r => string.Join(", ", r.Tags)),
            new("Estimated value", r => r.EstimatedValue), new("Last contacted", r => r.LastContactedAt?.ToString("yyyy-MM-dd HH:mm")),
            new("Next follow-up", r => r.NextFollowUpAt?.ToString("yyyy-MM-dd HH:mm")), new("Created", r => r.CreatedAt.ToString("yyyy-MM-dd"))
        ];
        var stamp = clock.GetUtcNow().ToString("yyyyMMdd-HHmm");
        await audit.LogAsync(AuditCategory.Data, "Lead.Exported", nameof(Lead), null, $"{rows.Count} leads ({request.Format})", ct);
        return request.Format == "csv"
            ? new ExportFile(export.ToCsv(rows, columns), "text/csv", $"leads-{stamp}.csv")
            : new ExportFile(export.ToExcel("Leads", rows, columns), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"leads-{stamp}.xlsx");
    }

    public async Task<IReadOnlyList<PipelineColumnDto>> Handle(GetPipelineQuery request, CancellationToken ct)
    {
        var filter = new ListLeadsQuery
        {
            Mine = request.Mine, AssignedToId = request.AssignedToId, Search = request.Search,
            SourceIds = request.SourceId is { } s ? [s] : null
        };
        var leads = await FilterAsync(filter, ct);
        var statuses = await db.LeadStatuses.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.SortOrder).ToListAsync(ct);
        var totals = await leads.GroupBy(l => l.StatusId)
            .Select(g => new { g.Key, Count = g.Count(), Value = g.Sum(l => l.EstimatedValue) }).ToDictionaryAsync(g => g.Key, ct);
        var perColumn = Math.Clamp(request.PerColumn, 5, 100);

        var columns = new List<PipelineColumnDto>();
        foreach (var status in statuses)
        {
            var items = await Project(leads.Where(l => l.StatusId == status.Id).OrderByDescending(l => l.StatusChangedAt)).Take(perColumn).ToListAsync(ct);
            totals.TryGetValue(status.Id, out var total);
            columns.Add(new PipelineColumnDto(status.ToRef(), total?.Count ?? 0, total?.Value, items));
        }
        return columns;
    }

    public async Task<IReadOnlyList<string>> Handle(ListLeadTagsQuery request, CancellationToken ct) =>
        await db.Leads.AsNoTracking().Where(l => !l.IsDeleted).SelectMany(l => l.Tags).Distinct().OrderBy(t => t).Take(200).ToListAsync(ct);

    // ---- helpers

    private async Task<IQueryable<Lead>> FilterAsync(LeadFilter f, CancellationToken ct)
    {
        var query = await access.VisibleLeadsAsync(ct);
        var now = clock.GetUtcNow();
        if (f.StatusIds is { Length: > 0 }) query = query.Where(l => f.StatusIds.Contains(l.StatusId));
        else if (!f.IncludeClosed) query = query.Where(l => !l.Status.IsClosed);
        if (f.SourceIds is { Length: > 0 }) query = query.Where(l => f.SourceIds.Contains(l.SourceId));
        if (f.Mine) query = query.Where(l => l.AssignedToId == access.UserId);
        else if (f.Unassigned) query = query.Where(l => l.AssignedToId == null);
        else if (f.AssignedToId is { } assignee) query = query.Where(l => l.AssignedToId == assignee);
        if (!string.IsNullOrWhiteSpace(f.Tag)) query = query.Where(l => l.Tags.Contains(f.Tag));
        if (f.CreatedFrom is { } from) query = query.Where(l => l.CreatedAt >= from);
        if (f.CreatedTo is { } to) query = query.Where(l => l.CreatedAt < to);
        if (f.ImportJobId is { } job) query = query.Where(l => l.ImportJobId == job);

        var endOfDay = CrmTime.EndOfToday(now);
        query = f.FollowUp switch
        {
            "today" => query.Where(l => l.NextFollowUpAt != null && l.NextFollowUpAt < endOfDay),
            "overdue" => query.Where(l => l.NextFollowUpAt != null && l.NextFollowUpAt < now),
            "upcoming" => query.Where(l => l.NextFollowUpAt != null && l.NextFollowUpAt >= now),
            "none" => query.Where(l => l.NextFollowUpAt == null && !l.Status.IsClosed),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var term = f.Search.Trim();
            var pattern = term.LikePattern();
            var phone = ContactNormalizer.Phone(term);
            query = query.Where(l => EF.Functions.ILike(l.Name, pattern) || EF.Functions.ILike(l.BusinessName ?? "", pattern)
                                     || EF.Functions.ILike(l.Email ?? "", pattern) || EF.Functions.ILike(l.PageUrl ?? "", pattern)
                                     || EF.Functions.ILike(l.Phone ?? "", pattern) || (phone != null && l.PhoneNormalized == phone)
                                     || EF.Functions.ILike(l.City ?? "", pattern));
        }
        return query;
    }

    private static IQueryable<Lead> Sort(IQueryable<Lead> query, string? sortBy, bool desc) => sortBy switch
    {
        "name" => desc ? query.OrderByDescending(l => l.Name) : query.OrderBy(l => l.Name),
        "followers" => desc ? query.OrderByDescending(l => l.FollowersCount ?? 0) : query.OrderBy(l => l.FollowersCount ?? 0),
        "lastContactedAt" => desc ? query.OrderByDescending(l => l.LastContactedAt) : query.OrderBy(l => l.LastContactedAt),
        "nextFollowUpAt" => desc ? query.OrderByDescending(l => l.NextFollowUpAt) : query.OrderBy(l => l.NextFollowUpAt ?? DateTimeOffset.MaxValue),
        "status" => desc ? query.OrderByDescending(l => l.Status.SortOrder) : query.OrderBy(l => l.Status.SortOrder),
        "value" => desc ? query.OrderByDescending(l => l.EstimatedValue ?? 0) : query.OrderBy(l => l.EstimatedValue ?? 0),
        "createdAt" when !desc => query.OrderBy(l => l.CreatedAt),
        _ => query.OrderByDescending(l => l.CreatedAt)
    };

    private IQueryable<LeadListItemDto> Project(IQueryable<Lead> query) =>
        query.Select(l => new LeadListItemDto(l.Id, l.Name, l.BusinessName, l.Phone, l.WhatsApp, l.Email, l.PageUrl, l.City,
            l.FollowersCount,
            new StatusRefDto(l.Status.Id, l.Status.Name, l.Status.NameBn, l.Status.Color, l.Status.IsWon, l.Status.IsClosed),
            new SourceRefDto(l.Source.Id, l.Source.Name, l.Source.Icon, l.Source.Color),
            db.Users.Where(u => u.Id == l.AssignedToId).Select(u => new UserRefDto(u.Id, u.FullName, u.AvatarUrl)).FirstOrDefault(),
            l.Tags, l.EstimatedValue, l.LastContactedAt, l.NextFollowUpAt, l.CreatedAt));

    private async Task<LeadDetailDto> LoadAsync(Guid id, CancellationToken ct)
    {
        var l = await (await access.VisibleLeadsAsync(ct)).Include(x => x.Status).Include(x => x.Source)
                    .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Lead", id);
        var users = await db.UserRefsAsync([l.AssignedToId, l.CreatedBy], ct);
        var activityCount = await db.LeadActivities.CountAsync(a => a.LeadId == id, ct);
        var openFollowUps = await db.FollowUps.CountAsync(f => f.LeadId == id && f.Status == FollowUpStatus.Scheduled, ct);
        return new LeadDetailDto(l.Id, l.Name, l.BusinessName, l.PageUrl, l.Website, l.Phone, l.AlternatePhone, l.WhatsApp, l.Email,
            l.Address, l.City, l.Category, l.FollowersCount, l.LikesCount, l.PostsCount, l.Rating, l.EstimatedValue, l.Notes, l.Tags,
            l.Status.ToRef(), l.StatusChangedAt, l.Source.ToRef(), l.SourceDetail, users.Lookup(l.AssignedToId), l.AssignedAt,
            l.LastContactedAt, l.NextFollowUpAt, l.ConvertedAt, l.ExternalId, l.ImportJobId, l.CreatedAt, users.Lookup(l.CreatedBy),
            l.UpdatedAt, activityCount, openFollowUps);
    }

    private static void Apply(Lead lead, LeadInput input)
    {
        static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        lead.SetContact(input.Phone, input.Email, input.PageUrl);
        lead.BusinessName = Clean(input.BusinessName);
        lead.Website = Clean(input.Website);
        lead.AlternatePhone = Clean(input.AlternatePhone);
        lead.WhatsApp = Clean(input.WhatsApp);
        lead.Address = Clean(input.Address);
        lead.City = Clean(input.City);
        lead.Category = Clean(input.Category);
        lead.FollowersCount = input.FollowersCount;
        lead.LikesCount = input.LikesCount;
        lead.PostsCount = input.PostsCount;
        lead.Rating = input.Rating;
        lead.EstimatedValue = input.EstimatedValue;
        lead.Notes = Clean(input.Notes);
        lead.SourceDetail = Clean(input.SourceDetail);
        lead.Tags = (input.Tags ?? []).Select(t => t.Trim()).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private async Task<bool> AssignAsync(Lead lead, Guid? userId, DateTimeOffset now, CancellationToken ct, bool notify = true)
    {
        string? name = null;
        if (userId is { } id)
            name = await db.Users.Where(u => u.Id == id && u.IsActive).Select(u => u.FullName).FirstOrDefaultAsync(ct)
                   ?? throw RequestValidationException.For("assignedToId", "Choose an active employee.");
        var activity = lead.AssignTo(userId, name, access.UserId, now);
        if (activity is null) return false;
        if (notify && userId is { } assignee && assignee != access.UserId)
            notifications.Add(assignee, NotificationType.LeadAssigned, $"New lead assigned: {lead.Name}", lead.BusinessName, $"/crm/leads/{lead.Id}");
        return true;
    }

    private async Task<Guid?> LeastLoadedModeratorAsync(CancellationToken ct)
    {
        var moderators = from u in db.Users
                         join ur in db.UserRoles on u.Id equals ur.UserId
                         join r in db.Roles on ur.RoleId equals r.Id
                         where r.Name == Roles.Moderator && u.IsActive
                         select u.Id;
        return await moderators
            .OrderBy(id => db.Leads.Count(l => l.AssignedToId == id && !l.IsDeleted && !l.Status.IsClosed))
            .Select(id => (Guid?)id).FirstOrDefaultAsync(ct);
    }

    private async Task<LeadStatus> ResolveStatusAsync(Guid? statusId, CancellationToken ct)
    {
        var status = statusId is { } id
            ? await db.LeadStatuses.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct)
            : await db.LeadStatuses.AsNoTracking().Where(s => s.IsActive).OrderByDescending(s => s.IsDefault).ThenBy(s => s.SortOrder).FirstOrDefaultAsync(ct);
        return status ?? throw RequestValidationException.For("statusId", "Choose a valid status.");
    }

    private async Task EnsureSourceAsync(Guid sourceId, CancellationToken ct)
    {
        if (!await db.LeadSources.AnyAsync(s => s.Id == sourceId, ct)) throw RequestValidationException.For("sourceId", "Choose a valid source.");
    }
}

/// <summary>Business-day boundaries in Bangladesh time (UTC+6, no daylight saving).</summary>
/// <summary>Business day boundaries in Bangladesh time (UTC+6), returned in UTC because PostgreSQL only accepts UTC.</summary>
public static class CrmTime
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(6);

    public static DateTimeOffset StartOfToday(DateTimeOffset now)
    {
        var local = now.ToOffset(Offset);
        return new DateTimeOffset(local.Date, Offset).ToUniversalTime();
    }

    public static DateTimeOffset EndOfToday(DateTimeOffset now) => StartOfToday(now).AddDays(1);
}
