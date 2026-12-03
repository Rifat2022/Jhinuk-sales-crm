using Jhinuk.Application.Common.Models;
using Jhinuk.Application.Crm;
using Jhinuk.Application.Crm.Import;
using Jhinuk.Domain.Identity;
using Jhinuk.WebApi.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Jhinuk.WebApi.Controllers;

public sealed record ChangeStatusRequest(Guid StatusId, string? Note);
public sealed record AssignRequest(IReadOnlyList<Guid> LeadIds, Guid? AssignedToId);
public sealed record BulkStatusRequest(IReadOnlyList<Guid> LeadIds, Guid StatusId);
public sealed record BulkIdsRequest(IReadOnlyList<Guid> LeadIds);
public sealed record CancelRequest(string? Reason);

public sealed class LeadsController : CrmControllerBase
{
    [HttpGet, HasPermission(Permissions.Crm.LeadsView)]
    public Task<PagedResult<LeadListItemDto>> List([FromQuery] ListLeadsQuery query, CancellationToken ct) => Mediator.Send(query, ct);

    [HttpGet("pipeline"), HasPermission(Permissions.Crm.LeadsView)]
    public Task<IReadOnlyList<PipelineColumnDto>> Pipeline([FromQuery] GetPipelineQuery query, CancellationToken ct) => Mediator.Send(query, ct);

    [HttpGet("duplicates"), HasPermission(Permissions.Crm.LeadsView)]
    public Task<IReadOnlyList<DuplicateLeadDto>> Duplicates([FromQuery] string? phone, [FromQuery] string? pageUrl, [FromQuery] string? email,
        [FromQuery] Guid? excludeId, CancellationToken ct) => Mediator.Send(new FindDuplicateLeadsQuery(phone, pageUrl, email, excludeId), ct);

    [HttpGet("export"), HasPermission(Permissions.Crm.LeadsExport)]
    public async Task<FileContentResult> Export([FromQuery] ExportLeadsQuery query, CancellationToken ct) => File(await Mediator.Send(query, ct));

    [HttpGet("{id:guid}"), HasPermission(Permissions.Crm.LeadsView)]
    public Task<LeadDetailDto> Get(Guid id, CancellationToken ct) => Mediator.Send(new GetLeadQuery(id), ct);

    [HttpPost, HasPermission(Permissions.Crm.LeadsCreate)]
    public Task<LeadDetailDto> Create(LeadInput input, CancellationToken ct) => Mediator.Send(new CreateLeadCommand(input), ct);

    [HttpPut("{id:guid}"), HasPermission(Permissions.Crm.LeadsEdit)]
    public Task<LeadDetailDto> Update(Guid id, LeadInput input, CancellationToken ct) => Mediator.Send(new UpdateLeadCommand(id, input), ct);

    [HttpDelete("{id:guid}"), HasPermission(Permissions.Crm.LeadsDelete)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await Mediator.Send(new DeleteLeadCommand(id), ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/status"), HasPermission(Permissions.Crm.LeadsEdit)]
    public Task<LeadDetailDto> ChangeStatus(Guid id, ChangeStatusRequest request, CancellationToken ct) =>
        Mediator.Send(new ChangeLeadStatusCommand(id, request.StatusId, request.Note), ct);

    [HttpPost("assign"), HasPermission(Permissions.Crm.LeadsAssign)]
    public Task<int> Assign(AssignRequest request, CancellationToken ct) => Mediator.Send(new AssignLeadsCommand(request.LeadIds, request.AssignedToId), ct);

    [HttpPost("bulk-status"), HasPermission(Permissions.Crm.LeadsEdit)]
    public Task<int> BulkStatus(BulkStatusRequest request, CancellationToken ct) => Mediator.Send(new BulkChangeStatusCommand(request.LeadIds, request.StatusId), ct);

    [HttpPost("bulk-delete"), HasPermission(Permissions.Crm.LeadsDelete)]
    public Task<int> BulkDelete(BulkIdsRequest request, CancellationToken ct) => Mediator.Send(new BulkDeleteLeadsCommand(request.LeadIds), ct);

    [HttpGet("{id:guid}/activities"), HasPermission(Permissions.Crm.LeadsView)]
    public Task<PagedResult<ActivityDto>> Activities(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default) =>
        Mediator.Send(new ListLeadActivitiesQuery(id) { Page = page, PageSize = pageSize }, ct);

    [HttpPost("{id:guid}/activities"), HasPermission(Permissions.Crm.ActivitiesLog)]
    public Task<ActivityDto> LogActivity(Guid id, LogActivityInput input, CancellationToken ct) => Mediator.Send(new LogActivityCommand(id, input), ct);

    [HttpGet("{id:guid}/follow-ups"), HasPermission(Permissions.Crm.LeadsView)]
    public Task<IReadOnlyList<FollowUpDto>> FollowUps(Guid id, CancellationToken ct) => Mediator.Send(new ListLeadFollowUpsQuery(id), ct);

    [HttpPost("{id:guid}/follow-ups"), HasPermission(Permissions.Crm.FollowUpsManage)]
    public Task<FollowUpDto> ScheduleFollowUp(Guid id, FollowUpInput input, CancellationToken ct) => Mediator.Send(new CreateFollowUpCommand(id, input), ct);
}

public sealed class ActivitiesController : CrmControllerBase
{
    [HttpGet, HasPermission(Permissions.Crm.LeadsView)]
    public Task<PagedResult<ActivityDto>> Recent([FromQuery] ListRecentActivitiesQuery query, CancellationToken ct) => Mediator.Send(query, ct);

    [HttpDelete("{id:guid}"), HasPermission(Permissions.Crm.ActivitiesLog)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await Mediator.Send(new DeleteActivityCommand(id), ct);
        return NoContent();
    }
}

public sealed class FollowUpsController : CrmControllerBase
{
    [HttpGet, HasPermission(Permissions.Crm.LeadsView)]
    public Task<IReadOnlyList<FollowUpDto>> Calendar([FromQuery] DateTimeOffset from, [FromQuery] DateTimeOffset to, [FromQuery] Guid? assignedToId,
        [FromQuery] bool all, [FromQuery] bool includeClosed = true, CancellationToken ct = default) =>
        Mediator.Send(new ListFollowUpsQuery(from, to) { AssignedToId = assignedToId, All = all, IncludeClosed = includeClosed }, ct);

    [HttpGet("agenda"), HasPermission(Permissions.Crm.LeadsView)]
    public Task<AgendaDto> Agenda([FromQuery] bool all, [FromQuery] int upcomingDays = 7, CancellationToken ct = default) =>
        Mediator.Send(new GetAgendaQuery(all, upcomingDays), ct);

    [HttpPut("{id:guid}"), HasPermission(Permissions.Crm.FollowUpsManage)]
    public Task<FollowUpDto> Update(Guid id, FollowUpInput input, CancellationToken ct) => Mediator.Send(new UpdateFollowUpCommand(id, input), ct);

    [HttpPost("{id:guid}/complete"), HasPermission(Permissions.Crm.FollowUpsManage)]
    public Task<FollowUpDto> Complete(Guid id, CompleteFollowUpInput input, CancellationToken ct) => Mediator.Send(new CompleteFollowUpCommand(id, input), ct);

    [HttpPost("{id:guid}/cancel"), HasPermission(Permissions.Crm.FollowUpsManage)]
    public Task<FollowUpDto> Cancel(Guid id, CancelRequest request, CancellationToken ct) => Mediator.Send(new CancelFollowUpCommand(id, request.Reason), ct);
}

public sealed class SetupController : CrmControllerBase
{
    [HttpGet("lookups"), HasPermission(Permissions.Crm.LeadsView)]
    public Task<CrmLookupsDto> Lookups(CancellationToken ct) => Mediator.Send(new GetCrmLookupsQuery(), ct);

    [HttpGet("statuses"), HasPermission(Permissions.Crm.LeadsView)]
    public Task<IReadOnlyList<LeadStatusDto>> Statuses(CancellationToken ct) => Mediator.Send(new ListLeadStatusesQuery(), ct);

    [HttpPost("statuses"), HasPermission(Permissions.Crm.Setup)]
    public Task<LeadStatusDto> CreateStatus(LeadStatusInput input, CancellationToken ct) => Mediator.Send(new SaveLeadStatusCommand(null, input), ct);

    [HttpPut("statuses/{id:guid}"), HasPermission(Permissions.Crm.Setup)]
    public Task<LeadStatusDto> UpdateStatus(Guid id, LeadStatusInput input, CancellationToken ct) => Mediator.Send(new SaveLeadStatusCommand(id, input), ct);

    [HttpDelete("statuses/{id:guid}"), HasPermission(Permissions.Crm.Setup)]
    public async Task<IActionResult> DeleteStatus(Guid id, CancellationToken ct)
    {
        await Mediator.Send(new DeleteLeadStatusCommand(id), ct);
        return NoContent();
    }

    [HttpGet("sources"), HasPermission(Permissions.Crm.LeadsView)]
    public Task<IReadOnlyList<LeadSourceDto>> Sources(CancellationToken ct) => Mediator.Send(new ListLeadSourcesQuery(), ct);

    [HttpPost("sources"), HasPermission(Permissions.Crm.Setup)]
    public Task<LeadSourceDto> CreateSource(LeadSourceInput input, CancellationToken ct) => Mediator.Send(new SaveLeadSourceCommand(null, input), ct);

    [HttpPut("sources/{id:guid}"), HasPermission(Permissions.Crm.Setup)]
    public Task<LeadSourceDto> UpdateSource(Guid id, LeadSourceInput input, CancellationToken ct) => Mediator.Send(new SaveLeadSourceCommand(id, input), ct);

    [HttpDelete("sources/{id:guid}"), HasPermission(Permissions.Crm.Setup)]
    public async Task<IActionResult> DeleteSource(Guid id, CancellationToken ct)
    {
        await Mediator.Send(new DeleteLeadSourceCommand(id), ct);
        return NoContent();
    }

    [HttpGet("users"), HasPermission(Permissions.Crm.LeadsView)]
    public Task<IReadOnlyList<AssignableUserDto>> Users(CancellationToken ct) => Mediator.Send(new ListAssignableUsersQuery(), ct);
}

public sealed class DashboardController : CrmControllerBase
{
    [HttpGet, HasPermission(Permissions.Dashboard.View)]
    public Task<CrmDashboardDto> Get([FromQuery] bool team = true, [FromQuery] int days = 30, CancellationToken ct = default) =>
        Mediator.Send(new GetCrmDashboardQuery(team, days), ct);
}

public sealed class ImportsController : CrmControllerBase
{
    [HttpGet, HasPermission(Permissions.Crm.LeadsImport)]
    public Task<PagedResult<ImportJobDto>> List([FromQuery] ListImportJobsQuery query, CancellationToken ct) => Mediator.Send(query, ct);

    [HttpGet("{id:guid}"), HasPermission(Permissions.Crm.LeadsImport)]
    public Task<ImportJobDto> Get(Guid id, CancellationToken ct) => Mediator.Send(new GetImportJobQuery(id), ct);

    [HttpGet("apify/presets"), HasPermission(Permissions.Crm.LeadsImport)]
    public Task<IReadOnlyList<ApifyPresetDto>> Presets(CancellationToken ct) => Mediator.Send(new GetApifyPresetsQuery(), ct);

    [HttpPost("apify"), HasPermission(Permissions.Crm.LeadsImport)]
    public Task<ImportJobDto> StartApify(ApifyImportInput input, CancellationToken ct) => Mediator.Send(new StartApifyImportCommand(input), ct);

    [HttpPost("{id:guid}/sync"), HasPermission(Permissions.Crm.LeadsImport)]
    public Task<ImportJobDto> Sync(Guid id, CancellationToken ct) => Mediator.Send(new SyncImportJobCommand(id), ct);

    [HttpPost("file"), HasPermission(Permissions.Crm.LeadsImport), RequestSizeLimit(20 * 1024 * 1024)]
    public async Task<ImportJobDto> File(IFormFile file, [FromForm] Guid sourceId, [FromForm] Guid? assignToId, [FromForm] string? tags,
        CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var tagList = tags?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return await Mediator.Send(new ImportLeadFileCommand(stream, file.FileName, sourceId, assignToId, tagList), ct);
    }
}
