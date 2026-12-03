using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Domain.Crm;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Crm;

public sealed record CountItemDto(Guid Id, string Name, string Color, int Count);
public sealed record DailyCountDto(DateOnly Date, int NewLeads, int Contacts, int Conversions);
public sealed record LeaderboardRowDto(UserRefDto User, int OpenLeads, int Contacts, int Conversions, int FollowUpsDone, int FollowUpsOverdue);

public sealed record CrmDashboardDto(
    int TotalLeads, int OpenLeads, int NewLeads, int Conversions, decimal ConversionRate, decimal PipelineValue,
    int ContactsToday, int FollowUpsToday, int FollowUpsOverdue, int UnassignedLeads, int LeadsWithoutFollowUp,
    IReadOnlyList<CountItemDto> ByStatus, IReadOnlyList<CountItemDto> BySource, IReadOnlyList<DailyCountDto> Trend,
    IReadOnlyList<LeaderboardRowDto> Leaderboard, bool IsTeamView);

/// <summary>Numbers for the CRM home screen. Team view needs Crm.Leads.ViewAll; otherwise it is the user's own work.</summary>
public sealed record GetCrmDashboardQuery(bool Team = true, int Days = 30) : IRequest<CrmDashboardDto>;

public sealed class CrmDashboardHandler(IApplicationDbContext db, CrmAccess access, TimeProvider clock)
    : IRequestHandler<GetCrmDashboardQuery, CrmDashboardDto>
{
    public async Task<CrmDashboardDto> Handle(GetCrmDashboardQuery request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var days = Math.Clamp(request.Days, 7, 365);
        var today = CrmTime.StartOfToday(now);
        var tomorrow = today.AddDays(1);
        var from = today.AddDays(-(days - 1));
        var me = access.UserId;
        var team = request.Team && await access.CanViewAllAsync(ct);

        var leads = await access.VisibleLeadsAsync(ct);
        if (!team) leads = leads.Where(l => l.AssignedToId == me);
        var activities = db.LeadActivities.AsNoTracking().Where(a => leads.Any(l => l.Id == a.LeadId));
        var contactTypes = new[] { ActivityType.Call, ActivityType.WhatsApp, ActivityType.Messenger, ActivityType.Sms, ActivityType.Email, ActivityType.Meeting, ActivityType.Visit };
        var followUps = db.FollowUps.AsNoTracking().Where(f => !f.Lead.IsDeleted && (team || f.AssignedToId == me));

        var total = await leads.CountAsync(ct);
        var open = await leads.CountAsync(l => !l.Status.IsClosed, ct);
        var newLeads = await leads.CountAsync(l => l.CreatedAt >= from, ct);
        var conversions = await leads.CountAsync(l => l.ConvertedAt >= from, ct);
        var pipelineValue = await leads.Where(l => !l.Status.IsClosed).SumAsync(l => l.EstimatedValue ?? 0, ct);
        var contactsToday = await activities.CountAsync(a => contactTypes.Contains(a.Type) && a.OccurredAt >= today, ct);
        var followUpsToday = await followUps.CountAsync(f => f.Status == FollowUpStatus.Scheduled && f.StartAt >= today && f.StartAt < tomorrow, ct);
        var overdue = await followUps.CountAsync(f => f.Status == FollowUpStatus.Scheduled && f.StartAt < now, ct);
        var unassigned = team ? await leads.CountAsync(l => l.AssignedToId == null && !l.Status.IsClosed, ct) : 0;
        var noFollowUp = await leads.CountAsync(l => !l.Status.IsClosed && l.NextFollowUpAt == null, ct);

        var byStatus = await leads.GroupBy(l => new { l.StatusId, l.Status.Name, l.Status.Color, l.Status.SortOrder })
            .OrderBy(g => g.Key.SortOrder)
            .Select(g => new CountItemDto(g.Key.StatusId, g.Key.Name, g.Key.Color, g.Count())).ToListAsync(ct);
        var bySource = await leads.GroupBy(l => new { l.SourceId, l.Source.Name, l.Source.Color })
            .OrderByDescending(g => g.Count())
            .Select(g => new CountItemDto(g.Key.SourceId, g.Key.Name, g.Key.Color, g.Count())).ToListAsync(ct);

        // Daily trend, bucketed in Bangladesh time.
        var leadDates = await leads.Where(l => l.CreatedAt >= from).Select(l => l.CreatedAt).ToListAsync(ct);
        var contactDates = await activities.Where(a => contactTypes.Contains(a.Type) && a.OccurredAt >= from).Select(a => a.OccurredAt).ToListAsync(ct);
        var convertedDates = await leads.Where(l => l.ConvertedAt >= from).Select(l => l.ConvertedAt!.Value).ToListAsync(ct);
        static DateOnly Day(DateTimeOffset d) => DateOnly.FromDateTime(d.ToOffset(CrmTime.Offset).Date);
        var trend = Enumerable.Range(0, days).Select(i => DateOnly.FromDateTime(from.ToOffset(CrmTime.Offset).Date).AddDays(i))
            .Select(d => new DailyCountDto(d, leadDates.Count(x => Day(x) == d), contactDates.Count(x => Day(x) == d), convertedDates.Count(x => Day(x) == d)))
            .ToList();

        var leaderboard = new List<LeaderboardRowDto>();
        if (team)
        {
            var rows = await db.Users.AsNoTracking()
                .Where(u => u.IsActive && (db.Leads.Any(l => l.AssignedToId == u.Id && !l.IsDeleted) || db.LeadActivities.Any(a => a.UserId == u.Id && a.OccurredAt >= from)))
                .Select(u => new
                {
                    User = new UserRefDto(u.Id, u.FullName, u.AvatarUrl),
                    Open = db.Leads.Count(l => l.AssignedToId == u.Id && !l.IsDeleted && !l.Status.IsClosed),
                    Contacts = db.LeadActivities.Count(a => a.UserId == u.Id && contactTypes.Contains(a.Type) && a.OccurredAt >= from),
                    Conversions = db.Leads.Count(l => l.AssignedToId == u.Id && !l.IsDeleted && l.ConvertedAt >= from),
                    Done = db.FollowUps.Count(f => f.AssignedToId == u.Id && f.Status == FollowUpStatus.Completed && f.CompletedAt >= from),
                    Overdue = db.FollowUps.Count(f => f.AssignedToId == u.Id && f.Status == FollowUpStatus.Scheduled && f.StartAt < now)
                })
                .ToListAsync(ct);
            leaderboard = rows.Select(r => new LeaderboardRowDto(r.User, r.Open, r.Contacts, r.Conversions, r.Done, r.Overdue))
                .OrderByDescending(r => r.Conversions).ThenByDescending(r => r.Contacts).Take(20).ToList();
        }

        var closedInPeriod = await leads.CountAsync(l => l.Status.IsClosed && l.StatusChangedAt >= from, ct);
        var rate = closedInPeriod == 0 ? 0 : Math.Round(100m * conversions / closedInPeriod, 1);

        return new CrmDashboardDto(total, open, newLeads, conversions, rate, pipelineValue, contactsToday, followUpsToday, overdue, unassigned,
            noFollowUp, byStatus, bySource, trend, leaderboard, team);
    }
}
