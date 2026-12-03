using FluentValidation;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Common.Models;
using Jhinuk.Domain.Crm;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Crm;

// ---- Inputs

public sealed record LogActivityInput(
    ActivityType Type, ActivityDirection Direction, ActivityOutcome Outcome, string? Notes, int? DurationMinutes,
    DateTimeOffset? OccurredAt,
    /// <summary>Optional new pipeline stage, e.g. "Has spoken" → "Prospect", saved with the activity.</summary>
    Guid? NewStatusId,
    /// <summary>Optional next follow-up planned during the conversation.</summary>
    FollowUpInput? NextFollowUp,
    /// <summary>Optional open follow-up this activity fulfils; it is marked completed.</summary>
    Guid? CompletesFollowUpId);

// ---- Requests

public sealed record ListLeadActivitiesQuery(Guid LeadId) : PageQuery, IRequest<PagedResult<ActivityDto>>;
public sealed record LogActivityCommand(Guid LeadId, LogActivityInput Input) : IRequest<ActivityDto>;
public sealed record DeleteActivityCommand(Guid Id) : IRequest;

/// <summary>Team or personal activity feed (dashboard, "what happened today").</summary>
public sealed record ListRecentActivitiesQuery : PageQuery, IRequest<PagedResult<ActivityDto>>
{
    public Guid? UserId { get; init; }
    public bool Mine { get; init; }
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
    public ActivityType? Type { get; init; }
}

public sealed class LogActivityValidator : AbstractValidator<LogActivityCommand>
{
    public LogActivityValidator()
    {
        RuleFor(x => x.Input.Type).IsInEnum().Must(t => t is not (ActivityType.StatusChange or ActivityType.Assignment or ActivityType.System))
            .WithMessage("This activity type is recorded automatically.").OverridePropertyName("type");
        RuleFor(x => x.Input.Notes).MaximumLength(4000).OverridePropertyName("notes");
        RuleFor(x => x.Input.Notes).NotEmpty().When(x => x.Input.Type == ActivityType.Note).WithMessage("Write the note.")
            .OverridePropertyName("notes");
        RuleFor(x => x.Input.DurationMinutes).InclusiveBetween(0, 600).OverridePropertyName("durationMinutes");
        RuleFor(x => x.Input.NextFollowUp!).SetValidator(new FollowUpInputValidator()).When(x => x.Input.NextFollowUp is not null)
            .OverridePropertyName("nextFollowUp");
    }
}

public sealed class ActivityHandlers(IApplicationDbContext db, CrmAccess access, ICurrentUser currentUser, TimeProvider clock, ISender mediator) :
    IRequestHandler<ListLeadActivitiesQuery, PagedResult<ActivityDto>>,
    IRequestHandler<LogActivityCommand, ActivityDto>,
    IRequestHandler<DeleteActivityCommand>,
    IRequestHandler<ListRecentActivitiesQuery, PagedResult<ActivityDto>>
{
    public async Task<PagedResult<ActivityDto>> Handle(ListLeadActivitiesQuery request, CancellationToken ct)
    {
        await access.EnsureVisibleAsync(request.LeadId, ct);
        return await Project(db, db.LeadActivities.AsNoTracking().Where(a => a.LeadId == request.LeadId)
            .OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.CreatedAt)).ToPagedAsync(request, ct);
    }

    public async Task<ActivityDto> Handle(LogActivityCommand request, CancellationToken ct)
    {
        var lead = await access.GetLeadForUpdateAsync(request.LeadId, ct);
        var input = request.Input;
        var now = clock.GetUtcNow();
        var occurredAt = input.OccurredAt is { } at && at <= now.AddMinutes(5) ? at : now;

        var activity = LeadActivity.Create(lead.Id, input.Type, currentUser.RequireUserId(), now, input.Notes);
        activity.Direction = input.Direction;
        activity.Outcome = input.Outcome;
        activity.DurationMinutes = input.DurationMinutes;
        activity.OccurredAt = occurredAt;
        activity.FollowUpId = input.CompletesFollowUpId;
        db.LeadActivities.Add(activity);
        if (activity.IsContact) lead.RecordContact(occurredAt);

        if (input.NewStatusId is { } statusId)
        {
            var status = await db.LeadStatuses.AsNoTracking().FirstOrDefaultAsync(s => s.Id == statusId, ct)
                         ?? throw RequestValidationException.For("newStatusId", "Choose a valid status.");
            lead.ChangeStatus(status, currentUser.UserId, now);
        }

        if (input.CompletesFollowUpId is { } followUpId)
        {
            var followUp = await db.FollowUps.FirstOrDefaultAsync(f => f.Id == followUpId && f.LeadId == lead.Id, ct)
                           ?? throw new NotFoundException("Follow-up", followUpId);
            if (followUp.IsOpen) followUp.Complete(input.Notes, now);
        }

        await db.SaveChangesAsync(ct);

        if (input.NextFollowUp is { } next) await mediator.Send(new CreateFollowUpCommand(lead.Id, next), ct);
        else await FollowUpSync.RefreshNextFollowUpAsync(db, lead.Id, ct);

        return await Project(db, db.LeadActivities.AsNoTracking().Where(a => a.Id == activity.Id)).FirstAsync(ct);
    }

    /// <summary>Authors may delete their own notes/calls within 24 hours; system entries are permanent.</summary>
    public async Task Handle(DeleteActivityCommand request, CancellationToken ct)
    {
        var activity = await db.LeadActivities.FirstOrDefaultAsync(a => a.Id == request.Id, ct) ?? throw new NotFoundException("Activity", request.Id);
        await access.EnsureVisibleAsync(activity.LeadId, ct);
        if (activity.Type is ActivityType.StatusChange or ActivityType.Assignment or ActivityType.System or ActivityType.FollowUp)
            throw new ConflictException("activity.system", "Automatic timeline entries cannot be deleted.");
        if (activity.UserId != currentUser.UserId || activity.CreatedAt < clock.GetUtcNow().AddHours(-24))
            throw new ForbiddenAccessException("You can only delete your own entries within 24 hours.");
        db.LeadActivities.Remove(activity);
        await db.SaveChangesAsync(ct);
    }

    public async Task<PagedResult<ActivityDto>> Handle(ListRecentActivitiesQuery request, CancellationToken ct)
    {
        var visibleLeads = await access.VisibleLeadsAsync(ct);
        var query = db.LeadActivities.AsNoTracking().Where(a => visibleLeads.Any(l => l.Id == a.LeadId));
        if (request.Mine) query = query.Where(a => a.UserId == currentUser.UserId);
        else if (request.UserId is { } userId) query = query.Where(a => a.UserId == userId);
        if (request.From is { } from) query = query.Where(a => a.OccurredAt >= from);
        if (request.To is { } to) query = query.Where(a => a.OccurredAt < to);
        if (request.Type is { } type) query = query.Where(a => a.Type == type);
        return await Project(db, query.OrderByDescending(a => a.OccurredAt)).ToPagedAsync(request, ct);
    }

    internal static IQueryable<ActivityDto> Project(IApplicationDbContext db, IQueryable<LeadActivity> query) =>
        query.Select(a => new ActivityDto(a.Id, a.LeadId,
            db.Leads.Where(l => l.Id == a.LeadId).Select(l => l.Name).FirstOrDefault(),
            a.Type, a.Direction, a.Outcome, a.Notes, a.DurationMinutes,
            db.LeadStatuses.Where(s => s.Id == a.FromStatusId).Select(s => new StatusRefDto(s.Id, s.Name, s.NameBn, s.Color, s.IsWon, s.IsClosed)).FirstOrDefault(),
            db.LeadStatuses.Where(s => s.Id == a.ToStatusId).Select(s => new StatusRefDto(s.Id, s.Name, s.NameBn, s.Color, s.IsWon, s.IsClosed)).FirstOrDefault(),
            db.Users.Where(u => u.Id == a.UserId).Select(u => new UserRefDto(u.Id, u.FullName, u.AvatarUrl)).FirstOrDefault(),
            a.OccurredAt));
}
