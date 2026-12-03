using System.Text.Json.Nodes;
using FluentValidation;
using Jhinuk.Application.Common.Exceptions;
using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Common.Models;
using Jhinuk.Application.Settings;
using Jhinuk.Domain.Common;
using Jhinuk.Domain.Crm;
using Jhinuk.Domain.Platform;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Jhinuk.Application.Crm.Import;

// ---- Apify contracts (implemented in Infrastructure)

public sealed record ApifyRunInfo(string RunId, string Status, string? DatasetId);

public interface IApifyClient
{
    Task<ApifyRunInfo> StartRunAsync(string actorId, JsonObject? input, CancellationToken ct);
    Task<ApifyRunInfo> GetRunAsync(string runId, CancellationToken ct);
    Task<IReadOnlyList<JsonObject>> GetDatasetItemsAsync(string datasetId, int limit, CancellationToken ct);
}

// ---- DTOs

public sealed record ImportJobDto(
    Guid Id, ImportKind Kind, ImportStatus Status, SourceRefDto Source, string Preset, string? ActorId, string? RunId, string? DatasetId,
    string? FileName, UserRefDto? AssignTo, IReadOnlyList<string> Tags, int Total, int Created, int Duplicates, int Failed, string? Error,
    UserRefDto? StartedBy, DateTimeOffset CreatedAt, DateTimeOffset? CompletedAt);

public sealed record ApifyPresetDto(string Preset, string Label, string DefaultActor, string SampleInput);

public sealed record ApifyImportInput(
    /// <summary>"run" starts an actor; "dataset" imports an existing dataset; "run-result" imports a finished run.</summary>
    string Mode, string Preset, Guid SourceId, string? ActorId, string? ActorInput, string? DatasetId, string? RunId,
    Guid? AssignToId, IReadOnlyList<string>? Tags);

// ---- Requests

public sealed record GetApifyPresetsQuery : IRequest<IReadOnlyList<ApifyPresetDto>>;
public sealed record StartApifyImportCommand(ApifyImportInput Input) : IRequest<ImportJobDto>;
public sealed record ImportLeadFileCommand(Stream Content, string FileName, Guid SourceId, Guid? AssignToId, IReadOnlyList<string>? Tags)
    : IRequest<ImportJobDto>;
/// <summary>Checks a running Apify job and imports its dataset when the run has finished. Used by the worker and the UI.</summary>
public sealed record SyncImportJobCommand(Guid JobId) : IRequest<ImportJobDto>;
public sealed record GetImportJobQuery(Guid Id) : IRequest<ImportJobDto>;
public sealed record ListImportJobsQuery : PageQuery, IRequest<PagedResult<ImportJobDto>>;

public sealed class StartApifyImportValidator : AbstractValidator<StartApifyImportCommand>
{
    public StartApifyImportValidator()
    {
        RuleFor(x => x.Input.Mode).Must(m => m is "run" or "dataset" or "run-result").OverridePropertyName("mode");
        RuleFor(x => x.Input.Preset).Must(p => LeadFieldMapper.Presets.Contains(p)).WithMessage("Unknown preset.").OverridePropertyName("preset");
        RuleFor(x => x.Input.SourceId).NotEmpty().OverridePropertyName("sourceId");
        RuleFor(x => x.Input.ActorId).NotEmpty().Matches(@"^[\w.-]+[/~][\w.-]+$|^\w{17}$").When(x => x.Input.Mode == "run")
            .WithMessage("Enter the actor id, e.g. apify/facebook-pages-scraper.").OverridePropertyName("actorId");
        RuleFor(x => x.Input.DatasetId).NotEmpty().Matches(@"^[\w~.-]+$").When(x => x.Input.Mode == "dataset").OverridePropertyName("datasetId");
        RuleFor(x => x.Input.RunId).NotEmpty().Matches(@"^[\w-]+$").When(x => x.Input.Mode == "run-result").OverridePropertyName("runId");
        RuleFor(x => x.Input.ActorInput).Must(BeJsonObject).When(x => !string.IsNullOrWhiteSpace(x.Input.ActorInput))
            .WithMessage("The actor input must be a JSON object.").OverridePropertyName("actorInput");
    }

    private static bool BeJsonObject(string? json)
    {
        try { return JsonNode.Parse(json!) is JsonObject; }
        catch { return false; }
    }
}

public sealed class LeadImportHandlers(
    IApplicationDbContext db, ICurrentUser currentUser, IApifyClient apify, ITabularFileReader files, ISettingsService settings,
    INotificationService notifications, IAuditLogger audit, TimeProvider clock, ILogger<LeadImportHandlers> logger) :
    IRequestHandler<GetApifyPresetsQuery, IReadOnlyList<ApifyPresetDto>>,
    IRequestHandler<StartApifyImportCommand, ImportJobDto>,
    IRequestHandler<ImportLeadFileCommand, ImportJobDto>,
    IRequestHandler<SyncImportJobCommand, ImportJobDto>,
    IRequestHandler<GetImportJobQuery, ImportJobDto>,
    IRequestHandler<ListImportJobsQuery, PagedResult<ImportJobDto>>
{
    public async Task<IReadOnlyList<ApifyPresetDto>> Handle(GetApifyPresetsQuery request, CancellationToken ct)
    {
        var s = await settings.GetAsync<ApifySettings>(ct);
        return
        [
            new("facebook-pages", "Facebook pages", s.FacebookPagesActor,
                """{ "startUrls": [{ "url": "https://www.facebook.com/somepage" }] }"""),
            new("instagram-profiles", "Instagram profiles", s.InstagramProfilesActor, """{ "usernames": ["someprofile"] }"""),
            new("google-maps", "Google Maps places", s.GoogleMapsActor,
                """{ "searchStringsArray": ["clothing store"], "locationQuery": "Dhaka, Bangladesh", "maxCrawledPlacesPerSearch": 50 }"""),
            new("tiktok-profiles", "TikTok profiles", s.TiktokProfilesActor, """{ "profiles": ["someprofile"], "resultsPerPage": 1 }"""),
            new("generic", "Other actor (generic fields)", "", "{ }")
        ];
    }

    public async Task<ImportJobDto> Handle(StartApifyImportCommand request, CancellationToken ct)
    {
        var input = request.Input;
        await EnsureSourceAsync(input.SourceId, ct);
        var job = NewJob(ImportKind.Apify, input.Preset, input.SourceId, input.AssignToId, input.Tags);
        job.ActorId = input.ActorId?.Trim();
        db.LeadImportJobs.Add(job);

        switch (input.Mode)
        {
            case "run":
                var actorInput = string.IsNullOrWhiteSpace(input.ActorInput) ? null : (JsonObject)JsonNode.Parse(input.ActorInput)!;
                var run = await apify.StartRunAsync(job.ActorId!, actorInput, ct);
                job.RunId = run.RunId;
                job.DatasetId = run.DatasetId;
                job.Status = ImportStatus.Running;
                break;
            case "run-result":
                var finished = await apify.GetRunAsync(input.RunId!.Trim(), ct);
                job.RunId = finished.RunId;
                job.DatasetId = finished.DatasetId;
                job.Status = ImportStatus.Running;
                break;
            default:
                job.DatasetId = input.DatasetId!.Trim();
                job.Status = ImportStatus.Running;
                break;
        }
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditCategory.Data, "Lead.ImportStarted", nameof(LeadImportJob), job.Id.ToString(),
            $"Apify {input.Mode}: {job.ActorId ?? job.DatasetId ?? job.RunId}", ct);

        // Dataset imports (and runs that already finished) are processed straight away.
        return input.Mode == "run" ? await GetAsync(job.Id, ct) : await Handle(new SyncImportJobCommand(job.Id), ct);
    }

    public async Task<ImportJobDto> Handle(ImportLeadFileCommand request, CancellationToken ct)
    {
        await EnsureSourceAsync(request.SourceId, ct);
        var rows = files.Read(request.Content, request.FileName);
        if (rows.Count == 0) throw RequestValidationException.For("file", "The file has no data rows.");
        if (rows.Count > 20000) throw RequestValidationException.For("file", "Import at most 20,000 rows at a time.");

        var job = NewJob(ImportKind.File, "generic", request.SourceId, request.AssignToId, request.Tags);
        job.FileName = Path.GetFileName(request.FileName);
        job.Status = ImportStatus.Running;
        db.LeadImportJobs.Add(job);
        await db.SaveChangesAsync(ct);

        await ImportRowsAsync(job, rows.Select(LeadFieldMapper.MapRow).ToList(), ct);
        return await GetAsync(job.Id, ct);
    }

    public async Task<ImportJobDto> Handle(SyncImportJobCommand request, CancellationToken ct)
    {
        var job = await db.LeadImportJobs.FirstOrDefaultAsync(j => j.Id == request.JobId, ct) ?? throw new NotFoundException("Import", request.JobId);
        if (job.Status != ImportStatus.Running || job.Kind != ImportKind.Apify) return await GetAsync(job.Id, ct);

        try
        {
            if (job.RunId is not null)
            {
                var run = await apify.GetRunAsync(job.RunId, ct);
                job.DatasetId ??= run.DatasetId;
                if (run.Status is "READY" or "RUNNING")
                {
                    await db.SaveChangesAsync(ct);
                    return await GetAsync(job.Id, ct);
                }
                if (run.Status != "SUCCEEDED")
                {
                    Fail(job, $"The Apify run ended with status {run.Status}.");
                    await db.SaveChangesAsync(ct);
                    return await GetAsync(job.Id, ct);
                }
            }

            var limit = (await settings.GetAsync<ApifySettings>(ct)).MaxItemsPerImport;
            var items = await apify.GetDatasetItemsAsync(job.DatasetId!, limit, ct);
            await ImportRowsAsync(job, items.Select(i => LeadFieldMapper.Map(job.Preset, i)).ToList(), ct);
        }
        catch (ServiceUnavailableException ex)
        {
            Fail(job, ex.Message);
            await db.SaveChangesAsync(ct);
        }
        return await GetAsync(job.Id, ct);
    }

    public Task<ImportJobDto> Handle(GetImportJobQuery request, CancellationToken ct) => GetAsync(request.Id, ct);

    public Task<PagedResult<ImportJobDto>> Handle(ListImportJobsQuery request, CancellationToken ct) =>
        Project(db.LeadImportJobs.AsNoTracking().OrderByDescending(j => j.CreatedAt)).ToPagedAsync(request, ct);

    // ---- import core

    private async Task ImportRowsAsync(LeadImportJob job, IReadOnlyList<LeadImportRow> rows, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var status = await db.LeadStatuses.AsNoTracking().Where(s => s.IsActive).OrderByDescending(s => s.IsDefault).ThenBy(s => s.SortOrder).FirstAsync(ct);
        string? assigneeName = null;
        if (job.AssignToId is { } assignee)
            assigneeName = await db.Users.Where(u => u.Id == assignee && u.IsActive).Select(u => u.FullName).FirstOrDefaultAsync(ct);

        // Existing contact keys, to skip duplicates (also within the file itself).
        var phones = new HashSet<string>(await db.Leads.Where(l => !l.IsDeleted && l.PhoneNormalized != null).Select(l => l.PhoneNormalized!).ToListAsync(ct));
        var urls = new HashSet<string>(await db.Leads.Where(l => !l.IsDeleted && l.PageUrlNormalized != null).Select(l => l.PageUrlNormalized!).ToListAsync(ct));
        var emails = new HashSet<string>(await db.Leads.Where(l => !l.IsDeleted && l.EmailNormalized != null).Select(l => l.EmailNormalized!).ToListAsync(ct));

        job.Total = rows.Count;
        var batch = 0;
        foreach (var row in rows)
        {
            try
            {
                var name = row.DisplayName;
                var phone = ContactNormalizer.Phone(row.Phone);
                var url = ContactNormalizer.Url(row.PageUrl);
                var email = ContactNormalizer.Email(row.Email);
                if (string.IsNullOrWhiteSpace(name) || (phone is null && url is null && email is null && row.Website is null && row.WhatsApp is null))
                {
                    job.Failed++;
                    continue;
                }
                if ((phone != null && phones.Contains(phone)) || (url != null && urls.Contains(url)) || (email != null && emails.Contains(email)))
                {
                    job.Duplicates++;
                    continue;
                }

                var lead = Lead.Create(Cut(name, 200)!, job.SourceId, status, now);
                lead.SetContact(Cut(row.Phone, 40), email is not null && email.Contains('@') ? Cut(row.Email, 256) : null, Cut(row.PageUrl, 1000));
                lead.BusinessName = row.Name is null ? null : Cut(row.BusinessName, 200);
                lead.Website = Cut(row.Website, 500);
                lead.WhatsApp = Cut(row.WhatsApp, 40);
                lead.Address = Cut(row.Address, 500);
                lead.City = Cut(row.City, 100);
                lead.Category = Cut(row.Category, 150);
                lead.FollowersCount = row.Followers;
                lead.LikesCount = row.Likes;
                lead.PostsCount = row.Posts;
                lead.Rating = row.Rating;
                lead.Notes = row.Notes;
                lead.ExternalId = Cut(row.ExternalId, 200);
                lead.RawData = row.RawJson;
                lead.ImportJobId = job.Id;
                lead.Tags = [.. job.Tags];
                lead.SourceDetail = job.Kind == ImportKind.Apify ? $"Apify {job.ActorId ?? job.DatasetId}" : $"File {job.FileName}";
                if (job.AssignToId is { } to && assigneeName is not null) lead.AssignTo(to, assigneeName, job.StartedBy, now);
                lead.Activities.Add(LeadActivity.Create(lead.Id, ActivityType.System, job.StartedBy, now, "Imported"));
                db.Leads.Add(lead);

                if (phone != null) phones.Add(phone);
                if (url != null) urls.Add(url);
                if (email != null) emails.Add(email);
                job.Created++;
                if (++batch % 200 == 0) await db.SaveChangesAsync(ct);
            }
            catch (DomainException ex)
            {
                logger.LogDebug(ex, "Skipped import row");
                job.Failed++;
            }
        }

        job.Status = ImportStatus.Completed;
        job.CompletedAt = clock.GetUtcNow();
        if (job.StartedBy is { } starter)
            notifications.Add(starter, NotificationType.ImportCompleted, $"Import finished: {job.Created} new leads",
                $"{job.Duplicates} duplicates skipped, {job.Failed} rows without contact info.", $"/crm/leads?importJobId={job.Id}");
        if (job.AssignToId is { } assigned && assigned != job.StartedBy && job.Created > 0)
            notifications.Add(assigned, NotificationType.LeadAssigned, $"{job.Created} imported leads assigned to you", null, "/crm/leads?mine=true");
        await db.SaveChangesAsync(ct);
    }

    private LeadImportJob NewJob(ImportKind kind, string preset, Guid sourceId, Guid? assignTo, IReadOnlyList<string>? tags) => new()
    {
        Kind = kind, Preset = preset, SourceId = sourceId, AssignToId = assignTo, StartedBy = currentUser.UserId,
        Tags = (tags ?? []).Select(t => t.Trim()).Where(t => t.Length is > 0 and <= 40).Distinct().Take(10).ToList(),
        Status = ImportStatus.Pending, CreatedAt = clock.GetUtcNow()
    };

    private void Fail(LeadImportJob job, string error)
    {
        job.Status = ImportStatus.Failed;
        job.Error = Cut(error, 1000);
        job.CompletedAt = clock.GetUtcNow();
        if (job.StartedBy is { } starter)
            notifications.Add(starter, NotificationType.ImportCompleted, "Import failed", job.Error, "/crm/import");
    }

    private async Task EnsureSourceAsync(Guid sourceId, CancellationToken ct)
    {
        if (!await db.LeadSources.AnyAsync(s => s.Id == sourceId, ct)) throw RequestValidationException.For("sourceId", "Choose a valid source.");
    }

    private async Task<ImportJobDto> GetAsync(Guid id, CancellationToken ct) =>
        await Project(db.LeadImportJobs.AsNoTracking().Where(j => j.Id == id)).FirstAsync(ct);

    private IQueryable<ImportJobDto> Project(IQueryable<LeadImportJob> query) =>
        query.Select(j => new ImportJobDto(j.Id, j.Kind, j.Status,
            db.LeadSources.Where(s => s.Id == j.SourceId).Select(s => new SourceRefDto(s.Id, s.Name, s.Icon, s.Color)).First(),
            j.Preset, j.ActorId, j.RunId, j.DatasetId, j.FileName,
            db.Users.Where(u => u.Id == j.AssignToId).Select(u => new UserRefDto(u.Id, u.FullName, u.AvatarUrl)).FirstOrDefault(),
            j.Tags, j.Total, j.Created, j.Duplicates, j.Failed, j.Error,
            db.Users.Where(u => u.Id == j.StartedBy).Select(u => new UserRefDto(u.Id, u.FullName, u.AvatarUrl)).FirstOrDefault(),
            j.CreatedAt, j.CompletedAt));

    private static string? Cut(string? text, int max) => string.IsNullOrWhiteSpace(text) ? null : text.Trim().Length <= max ? text.Trim() : text.Trim()[..max];
}
