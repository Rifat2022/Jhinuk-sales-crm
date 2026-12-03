using FluentValidation;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Settings;
using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Identity;
using Jhinuk.Domain.Platform;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Crm;

// ---- Inputs

public sealed record FollowUpInput(
    string? Title, FollowUpType Type, DateTimeOffset StartAt, DateTimeOffset? EndAt, string? Location, string? MeetingLink,
    string? Notes, Guid? AssignedToId, int? ReminderMinutesBefore);

public sealed record CompleteFollowUpInput(string? Outcome, ActivityOutcome ActivityOutcome, Guid? NewStatusId, FollowUpInput? NextFollowUp);

public sealed record AgendaDto(IReadOnlyList<FollowUpDto> Overdue, IReadOnlyList<FollowUpDto> Today, IReadOnlyList<FollowUpDto> Upcoming);

// ---- Requests

/// <summary>Calendar range query. Without AssignedToId/All, returns the current user's follow-ups.</summary>
public sealed record ListFollowUpsQuery(DateTimeOffset From, DateTimeOffset To) : IRequest<IReadOnlyList<FollowUpDto>>
{
    public Guid? AssignedToId { get; init; }
    public bool All { get; init; }
    public Guid? LeadId { get; init; }
    public bool IncludeClosed { get; init; } = true;
}

public sealed record GetAgendaQuery(bool All = false, int UpcomingDays = 7) : IRequest<AgendaDto>;
public sealed record ListLeadFollowUpsQuery(Guid LeadId) : IRequest<IReadOnlyList<FollowUpDto>>;
public sealed record CreateFollowUpCommand(Guid LeadId, FollowUpInput Input) : IRequest<FollowUpDto>;
public sealed record UpdateFollowUpCommand(Guid Id, FollowUpInput Input) : IRequest<FollowUpDto>;
public sealed record CompleteFollowUpCommand(Guid Id, CompleteFollowUpInput Input) : IRequest<FollowUpDto>;
public sealed record CancelFollowUpCommand(Guid Id, string? Reason) : IRequest<FollowUpDto>;

public sealed class FollowUpInputValidator : AbstractValidator<FollowUpInput>
{
    public FollowUpInputValidator()
    {
        RuleFor(x => x.Title).MaximumLength(200);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.StartAt).NotEmpty();
        RuleFor(x => x.EndAt).GreaterThan(x => x.StartAt).When(x => x.EndAt is not null).WithMessage("The end time must be after the start.");
        RuleFor(x => x.Location).MaximumLength(300);
        RuleFor(x => x.MeetingLink).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(2000);
        RuleFor(x => x.ReminderMinutesBefore).InclusiveBetween(0, 1440);
    }
}

public sealed class CreateFollowUpValidator : AbstractValidator<CreateFollowUpCommand>
{
    public CreateFollowUpValidator() => RuleFor(x => x.Input).SetValidator(new FollowUpInputValidator()).OverridePropertyName(string.Empty);
}

public sealed class UpdateFollowUpValidator : AbstractValidator<UpdateFollowUpCommand>
{
    public UpdateFollowUpValidator() => RuleFor(x => x.Input).SetValidator(new FollowUpInputValidator()).OverridePropertyName(string.Empty);
}

public sealed class FollowUpHandlers(
    IApplicationDbContext db, CrmAccess access, ICurrentUser currentUser, ISettingsService settings, INotificationService notifications,
    TimeProvider clock, ISender mediator) :
    IRequestHandler<ListFollowUpsQuery, IReadOnlyList<FollowUpDto>>,
    IRequestHandler<GetAgendaQuery, AgendaDto>,
    IRequestHandler<ListLeadFollowUpsQuery, IReadOnlyList<FollowUpDto>>,
    IRequestHandler<CreateFollowUpCommand, FollowUpDto>,
    IRequestHandler<UpdateFollowUpCommand, FollowUpDto>,
    IRequestHandler<CompleteFollowUpCommand, FollowUpDto>,
    IRequestHandler<CancelFollowUpCommand, FollowUpDto>
{
    public async Task<IReadOnlyList<FollowUpDto>> Handle(ListFollowUpsQuery request, CancellationToken ct)
    {
        if ((request.To - request.From).TotalDays > 62) throw RequestValidationException.For("to", "Choose a range of at most two months.");
        var query = await ScopeAsync(request.All, request.AssignedToId, ct);
        query = query.Where(f => f.StartAt >= request.From && f.StartAt < request.To);
        if (request.LeadId is { } leadId) query = query.Where(f => f.LeadId == leadId);
        if (!request.IncludeClosed) query = query.Where(f => f.Status == FollowUpStatus.Scheduled);
        return await Project(query.OrderBy(f => f.StartAt)).Take(1000).ToListAsync(ct);
    }

    public async Task<AgendaDto> Handle(GetAgendaQuery request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var startOfDay = CrmTime.StartOfToday(now);
        var endOfDay = CrmTime.EndOfToday(now);
        var open = (await ScopeAsync(request.All, null, ct)).Where(f => f.Status == FollowUpStatus.Scheduled);

        var overdue = await Project(open.Where(f => f.StartAt < now && f.StartAt < startOfDay).OrderBy(f => f.StartAt)).Take(100).ToListAsync(ct);
        var today = await Project((await ScopeAsync(request.All, null, ct))
            .Where(f => f.StartAt >= startOfDay && f.StartAt < endOfDay && f.Status != FollowUpStatus.Cancelled)
            .OrderBy(f => f.StartAt)).Take(200).ToListAsync(ct);
        var upcoming = await Project(open.Where(f => f.StartAt >= endOfDay && f.StartAt < endOfDay.AddDays(Math.Clamp(request.UpcomingDays, 1, 31)))
            .OrderBy(f => f.StartAt)).Take(200).ToListAsync(ct);
        return new AgendaDto(overdue, today, upcoming);
    }

    public async Task<IReadOnlyList<FollowUpDto>> Handle(ListLeadFollowUpsQuery request, CancellationToken ct)
    {
        await access.EnsureVisibleAsync(request.LeadId, ct);
        return await Project(db.FollowUps.AsNoTracking().Where(f => f.LeadId == request.LeadId)
            .OrderBy(f => f.Status).ThenByDescending(f => f.StartAt)).Take(100).ToListAsync(ct);
    }

    public async Task<FollowUpDto> Handle(CreateFollowUpCommand request, CancellationToken ct)
    {
        var lead = await access.GetLeadForUpdateAsync(request.LeadId, ct);
        var input = request.Input;
        var assignee = await ResolveAssigneeAsync(input.AssignedToId, lead.AssignedToId, ct);
        var crm = await settings.GetAsync<CrmSettings>(ct);
        var now = clock.GetUtcNow();

        var followUp = new FollowUp
        {
            LeadId = lead.Id, Type = input.Type, AssignedToId = assignee,
            Title = string.IsNullOrWhiteSpace(input.Title) ? DefaultTitle(input.Type, lead.Name) : input.Title.Trim(),
            Location = input.Location?.Trim(), MeetingLink = input.MeetingLink?.Trim(), Notes = input.Notes?.Trim(),
            ReminderMinutesBefore = input.ReminderMinutesBefore ?? crm.DefaultReminderMinutes
        };
        followUp.Reschedule(input.StartAt, input.EndAt);
        db.FollowUps.Add(followUp);

        var activity = LeadActivity.Create(lead.Id, ActivityType.FollowUp, currentUser.UserId, now,
            $"{followUp.Title} scheduled for {input.StartAt.ToOffset(CrmTime.Offset):dd MMM yyyy, hh:mm tt}");
        activity.FollowUpId = followUp.Id;
        db.LeadActivities.Add(activity);

        if (assignee != currentUser.UserId)
            notifications.Add(assignee, NotificationType.FollowUpReminder, $"Follow-up scheduled: {lead.Name}",
                $"{followUp.Title} — {input.StartAt.ToOffset(CrmTime.Offset):dd MMM, hh:mm tt}", $"/crm/leads/{lead.Id}");

        await db.SaveChangesAsync(ct);
        await FollowUpSync.RefreshNextFollowUpAsync(db, lead.Id, ct);
        return await GetAsync(followUp.Id, ct);
    }

    public async Task<FollowUpDto> Handle(UpdateFollowUpCommand request, CancellationToken ct)
    {
        var followUp = await GetForUpdateAsync(request.Id, ct);
        var input = request.Input;
        if (!followUp.IsOpen && followUp.Status != FollowUpStatus.Missed)
            throw new ConflictException("followup.not_open", "Completed or cancelled follow-ups cannot be edited.");
        followUp.Type = input.Type;
        if (!string.IsNullOrWhiteSpace(input.Title)) followUp.Title = input.Title.Trim();
        followUp.Location = input.Location?.Trim();
        followUp.MeetingLink = input.MeetingLink?.Trim();
        followUp.Notes = input.Notes?.Trim();
        if (input.ReminderMinutesBefore is { } reminder) followUp.ReminderMinutesBefore = reminder;
        if (input.AssignedToId is { } assignee && assignee != followUp.AssignedToId)
            followUp.AssignedToId = await ResolveAssigneeAsync(assignee, null, ct);
        if (input.StartAt != followUp.StartAt || input.EndAt != followUp.EndAt) followUp.Reschedule(input.StartAt, input.EndAt);

        await db.SaveChangesAsync(ct);
        await FollowUpSync.RefreshNextFollowUpAsync(db, followUp.LeadId, ct);
        return await GetAsync(followUp.Id, ct);
    }

    public async Task<FollowUpDto> Handle(CompleteFollowUpCommand request, CancellationToken ct)
    {
        var followUp = await GetForUpdateAsync(request.Id, ct);
        var input = request.Input;
        var activityType = followUp.Type switch
        {
            FollowUpType.Call => ActivityType.Call,
            FollowUpType.Meeting or FollowUpType.OnlineMeeting or FollowUpType.Demo => ActivityType.Meeting,
            FollowUpType.Visit => ActivityType.Visit,
            FollowUpType.Message => ActivityType.Messenger,
            _ => ActivityType.Note
        };
        // Logging the activity closes the follow-up, records the contact and applies the status change in one step.
        await mediator.Send(new LogActivityCommand(followUp.LeadId, new LogActivityInput(activityType, ActivityDirection.Outgoing,
            input.ActivityOutcome, string.IsNullOrWhiteSpace(input.Outcome) ? $"Completed: {followUp.Title}" : input.Outcome,
            null, null, input.NewStatusId, input.NextFollowUp, followUp.Id)), ct);
        return await GetAsync(followUp.Id, ct);
    }

    public async Task<FollowUpDto> Handle(CancelFollowUpCommand request, CancellationToken ct)
    {
        var followUp = await GetForUpdateAsync(request.Id, ct);
        followUp.Cancel(request.Reason, clock.GetUtcNow());
        db.LeadActivities.Add(LeadActivity.Create(followUp.LeadId, ActivityType.FollowUp, currentUser.UserId, clock.GetUtcNow(),
            $"Cancelled: {followUp.Title}{(string.IsNullOrWhiteSpace(request.Reason) ? "" : $" — {request.Reason}")}"));
        await db.SaveChangesAsync(ct);
        await FollowUpSync.RefreshNextFollowUpAsync(db, followUp.LeadId, ct);
        return await GetAsync(followUp.Id, ct);
    }

    // ---- helpers

    private async Task<IQueryable<FollowUp>> ScopeAsync(bool all, Guid? assignedToId, CancellationToken ct)
    {
        var query = db.FollowUps.AsNoTracking().Where(f => !f.Lead.IsDeleted);
        var canViewAll = await access.CanViewAllAsync(ct);
        if (assignedToId is { } userId && (canViewAll || userId == currentUser.UserId)) return query.Where(f => f.AssignedToId == userId);
        if (all && canViewAll) return query;
        var me = currentUser.RequireUserId();
        return query.Where(f => f.AssignedToId == me);
    }

    private async Task<FollowUp> GetForUpdateAsync(Guid id, CancellationToken ct)
    {
        var followUp = await db.FollowUps.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw new NotFoundException("Follow-up", id);
        if (followUp.AssignedToId != currentUser.UserId) await access.EnsureVisibleAsync(followUp.LeadId, ct);
        return followUp;
    }

    private async Task<Guid> ResolveAssigneeAsync(Guid? requested, Guid? leadOwner, CancellationToken ct)
    {
        var me = currentUser.RequireUserId();
        var assignee = requested ?? leadOwner ?? me;
        if (assignee == me) return me;
        if (requested is not null && !await access.HasAsync(Permissions.Crm.LeadsAssign, ct)) return me;
        return await db.Users.AnyAsync(u => u.Id == assignee && u.IsActive, ct)
            ? assignee
            : throw RequestValidationException.For("assignedToId", "Choose an active employee.");
    }

    private async Task<FollowUpDto> GetAsync(Guid id, CancellationToken ct) =>
        await Project(db.FollowUps.AsNoTracking().Where(f => f.Id == id)).FirstAsync(ct);

    private IQueryable<FollowUpDto> Project(IQueryable<FollowUp> query)
    {
        var now = clock.GetUtcNow();
        return query.Select(f => new FollowUpDto(f.Id, f.LeadId, f.Lead.Name, f.Lead.BusinessName, f.Lead.Phone,
            new StatusRefDto(f.Lead.Status.Id, f.Lead.Status.Name, f.Lead.Status.NameBn, f.Lead.Status.Color, f.Lead.Status.IsWon, f.Lead.Status.IsClosed),
            f.Title, f.Type, f.StartAt, f.EndAt, f.Location, f.MeetingLink, f.Notes,
            db.Users.Where(u => u.Id == f.AssignedToId).Select(u => new UserRefDto(u.Id, u.FullName, u.AvatarUrl)).First(),
            f.Status, f.ReminderMinutesBefore, f.CompletedAt, f.Outcome,
            f.Status == FollowUpStatus.Scheduled && f.StartAt < now));
    }

    private static string DefaultTitle(FollowUpType type, string leadName) => type switch
    {
        FollowUpType.Call => $"Call {leadName}",
        FollowUpType.Meeting => $"Meeting with {leadName}",
        FollowUpType.OnlineMeeting => $"Online meeting with {leadName}",
        FollowUpType.Visit => $"Visit {leadName}",
        FollowUpType.Demo => $"Demo for {leadName}",
        FollowUpType.Message => $"Message {leadName}",
        _ => $"Follow up with {leadName}"
    };
}

public static class FollowUpSync
{
    /// <summary>Keeps Lead.NextFollowUpAt equal to the earliest scheduled follow-up.</summary>
    public static Task RefreshNextFollowUpAsync(IApplicationDbContext db, Guid leadId, CancellationToken ct) =>
        db.Leads.Where(l => l.Id == leadId).ExecuteUpdateAsync(s => s.SetProperty(l => l.NextFollowUpAt,
            l => db.FollowUps.Where(f => f.LeadId == l.Id && f.Status == FollowUpStatus.Scheduled).Min(f => (DateTimeOffset?)f.StartAt)), ct);
}
