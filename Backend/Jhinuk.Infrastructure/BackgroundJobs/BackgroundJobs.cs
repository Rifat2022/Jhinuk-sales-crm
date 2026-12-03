using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Crm;
using Jhinuk.Application.Crm.Import;
using Jhinuk.Application.Settings;
using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Platform;
using Jhinuk.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jhinuk.Infrastructure.BackgroundJobs;

/// <summary>Runs a unit of work in a fresh scope at a fixed interval; errors are logged and never stop the loop.</summary>
public abstract class PeriodicJob(IServiceScopeFactory scopes, ILogger logger, TimeSpan interval) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); // let migrations and seeding finish first
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await RunAsync(scope.ServiceProvider, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "{Job} failed", GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    protected abstract Task RunAsync(IServiceProvider services, CancellationToken ct);
}

/// <summary>Sends follow-up reminders, marks long-overdue follow-ups as missed and cleans up expired auth data.</summary>
public sealed class FollowUpReminderJob(IServiceScopeFactory scopes, ILogger<FollowUpReminderJob> logger)
    : PeriodicJob(scopes, logger, TimeSpan.FromMinutes(1))
{
    private DateTimeOffset _lastCleanup;

    protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var notifications = services.GetRequiredService<INotificationService>();
        var settings = services.GetRequiredService<ISettingsService>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();

        var due = await db.FollowUps.Include(f => f.Lead)
            .Where(f => f.Status == FollowUpStatus.Scheduled && f.ReminderSentAt == null && !f.Lead.IsDeleted
                        && f.StartAt > now.AddHours(-1) && f.StartAt <= now.AddMinutes(1440))
            .ToListAsync(ct);
        foreach (var f in due.Where(f => f.StartAt.AddMinutes(-f.ReminderMinutesBefore) <= now))
        {
            f.ReminderSentAt = now;
            var when = f.StartAt.ToOffset(CrmTime.Offset).ToString("hh:mm tt");
            notifications.Add(f.AssignedToId, NotificationType.FollowUpReminder, $"{f.Title} at {when}",
                f.Lead.Phone is null ? f.Lead.BusinessName : $"{f.Lead.Name} · {f.Lead.Phone}", $"/crm/leads/{f.LeadId}");
        }

        var crm = await settings.GetAsync<CrmSettings>(ct);
        var missedBefore = now.AddHours(-crm.MarkMissedAfterHours);
        var missed = await db.FollowUps.Include(f => f.Lead)
            .Where(f => f.Status == FollowUpStatus.Scheduled && f.StartAt < missedBefore).Take(500).ToListAsync(ct);
        foreach (var f in missed)
        {
            f.MarkMissed(now);
            notifications.Add(f.AssignedToId, NotificationType.FollowUpOverdue, $"Missed: {f.Title}", "Reschedule or close it.", $"/crm/leads/{f.LeadId}");
        }

        await db.SaveChangesAsync(ct);
        foreach (var leadId in missed.Select(f => f.LeadId).Distinct()) await FollowUpSync.RefreshNextFollowUpAsync(db, leadId, ct);

        if (now - _lastCleanup > TimeSpan.FromHours(6))
        {
            _lastCleanup = now;
            await db.OtpCodes.Where(o => o.ExpiresAt < now.AddDays(-1)).ExecuteDeleteAsync(ct);
            await db.RefreshTokens.Where(t => t.ExpiresAt < now.AddDays(-7) || (t.RevokedAt != null && t.RevokedAt < now.AddDays(-7))).ExecuteDeleteAsync(ct);
            await db.Notifications.Where(n => n.ReadAt != null && n.CreatedAt < now.AddDays(-90)).ExecuteDeleteAsync(ct);
        }
    }
}

/// <summary>Polls running Apify actor runs and imports their datasets when they finish.</summary>
public sealed class ApifyImportJob(IServiceScopeFactory scopes, ILogger<ApifyImportJob> logger)
    : PeriodicJob(scopes, logger, TimeSpan.FromSeconds(30))
{
    protected override async Task RunAsync(IServiceProvider services, CancellationToken ct)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var jobs = await db.LeadImportJobs.AsNoTracking()
            .Where(j => j.Kind == ImportKind.Apify && j.Status == ImportStatus.Running).Select(j => j.Id).Take(5).ToListAsync(ct);
        if (jobs.Count == 0) return;

        var sender = services.GetRequiredService<ISender>();
        foreach (var id in jobs)
        {
            try
            {
                await sender.Send(new SyncImportJobCommand(id), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Apify import {JobId} failed", id);
                await db.LeadImportJobs.Where(j => j.Id == id).ExecuteUpdateAsync(s => s
                    .SetProperty(j => j.Status, ImportStatus.Failed)
                    .SetProperty(j => j.Error, "Unexpected error while importing. See the server log.")
                    .SetProperty(j => j.CompletedAt, DateTimeOffset.UtcNow), ct);
            }
        }
    }
}
