using System.Text.Json.Nodes;
using Jhinuk.Application.Account;
using Jhinuk.Application.Admin;
using Jhinuk.Application.Common.Models;
using Jhinuk.Domain.Identity;
using Jhinuk.WebApi.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace Jhinuk.WebApi.Controllers;

public sealed record SetUserAccessRequest(IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions);
public sealed record ResetPasswordRequest(string NewPassword);
public sealed record ModuleToggleRequest(bool Enabled);

public sealed class UsersController : AdminControllerBase
{
    [HttpGet, HasPermission(Permissions.Users.View)]
    public Task<PagedResult<UserListItemDto>> List([FromQuery] ListUsersQuery query, CancellationToken ct) => Mediator.Send(query, ct);

    [HttpGet("{id:guid}"), HasPermission(Permissions.Users.View)]
    public Task<UserDetailDto> Get(Guid id, CancellationToken ct) => Mediator.Send(new GetUserQuery(id), ct);

    [HttpPost, HasPermission(Permissions.Users.Create)]
    public async Task<UserDetailDto> Create(CreateUserInput input, CancellationToken ct)
    {
        var id = await Mediator.Send(new CreateUserCommand(input), ct);
        return await Mediator.Send(new GetUserQuery(id), ct);
    }

    [HttpPut("{id:guid}"), HasPermission(Permissions.Users.Edit)]
    public Task<UserDetailDto> Update(Guid id, AdminUpdateUserInput input, CancellationToken ct) => Mediator.Send(new UpdateUserCommand(id, input), ct);

    [HttpPut("{id:guid}/access"), HasPermission(Permissions.Users.ManageRoles)]
    public Task<UserDetailDto> SetAccess(Guid id, SetUserAccessRequest request, CancellationToken ct) =>
        Mediator.Send(new SetUserAccessCommand(id, request.Roles, request.Permissions), ct);

    [HttpPost("{id:guid}/reset-password"), HasPermission(Permissions.Users.Edit)]
    public async Task<IActionResult> ResetPassword(Guid id, ResetPasswordRequest request, CancellationToken ct)
    {
        await Mediator.Send(new ResetUserPasswordCommand(id, request.NewPassword), ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/sessions"), HasPermission(Permissions.Users.ViewSessions)]
    public Task<IReadOnlyList<SessionDto>> Sessions(Guid id, [FromQuery] bool activeOnly, CancellationToken ct) =>
        Mediator.Send(new GetUserSessionsQuery(id, activeOnly), ct);

    [HttpDelete("{id:guid}/sessions/{sessionId:guid}"), HasPermission(Permissions.Users.RevokeSessions)]
    public async Task<IActionResult> RevokeSession(Guid id, Guid sessionId, CancellationToken ct)
    {
        await Mediator.Send(new RevokeUserSessionCommand(id, sessionId), ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}/sessions"), HasPermission(Permissions.Users.RevokeSessions)]
    public async Task<IActionResult> RevokeAllSessions(Guid id, CancellationToken ct)
    {
        await Mediator.Send(new RevokeUserSessionCommand(id, null), ct);
        return NoContent();
    }
}

/// <summary>Who signed in, when, from which device and where.</summary>
public sealed class LoginActivityController : AdminControllerBase
{
    [HttpGet, HasPermission(Permissions.Users.ViewSessions)]
    public Task<PagedResult<LoginHistoryDto>> History([FromQuery] ListLoginHistoryQuery query, CancellationToken ct) => Mediator.Send(query, ct);

    [HttpGet("active-sessions"), HasPermission(Permissions.Users.ViewSessions)]
    public Task<PagedResult<ActiveSessionDto>> ActiveSessions([FromQuery] ListActiveSessionsQuery query, CancellationToken ct) => Mediator.Send(query, ct);
}

public sealed class RolesController : AdminControllerBase
{
    [HttpGet, HasPermission(Permissions.Roles.View)]
    public Task<IReadOnlyList<RoleDto>> List(CancellationToken ct) => Mediator.Send(new ListRolesQuery(), ct);

    [HttpGet("permissions"), HasPermission(Permissions.Roles.View)]
    public Task<IReadOnlyList<PermissionDto>> PermissionList(CancellationToken ct) => Mediator.Send(new ListPermissionsQuery(), ct);

    [HttpPost, HasPermission(Permissions.Roles.Manage)]
    public Task<RoleDto> Create(RoleInput input, CancellationToken ct) => Mediator.Send(new CreateRoleCommand(input), ct);

    [HttpPut("{id:guid}"), HasPermission(Permissions.Roles.Manage)]
    public Task<RoleDto> Update(Guid id, RoleInput input, CancellationToken ct) => Mediator.Send(new UpdateRoleCommand(id, input), ct);

    [HttpDelete("{id:guid}"), HasPermission(Permissions.Roles.Manage)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await Mediator.Send(new DeleteRoleCommand(id), ct);
        return NoContent();
    }
}

public sealed class SystemController : AdminControllerBase
{
    [HttpGet("modules"), HasPermission(Permissions.System.ManageModules)]
    public Task<IReadOnlyList<ModuleDto>> Modules(CancellationToken ct) => Mediator.Send(new ListModulesQuery(EnabledOnly: false), ct);

    [HttpPut("modules/{code}"), HasPermission(Permissions.System.ManageModules)]
    public Task<ModuleDto> ToggleModule(string code, ModuleToggleRequest request, CancellationToken ct) =>
        Mediator.Send(new SetModuleEnabledCommand(code, request.Enabled), ct);

    [HttpGet("settings/{group}"), HasPermission(Permissions.System.ManageSettings)]
    public Task<JsonObject> Settings(string group, CancellationToken ct) => Mediator.Send(new GetSettingsQuery(group), ct);

    [HttpPut("settings/{group}"), HasPermission(Permissions.System.ManageSettings)]
    public Task<JsonObject> UpdateSettings(string group, JsonObject values, CancellationToken ct) => Mediator.Send(new UpdateSettingsCommand(group, values), ct);

    [HttpGet("audit"), HasPermission(Permissions.System.ViewAudit)]
    public Task<PagedResult<AuditLogDto>> Audit([FromQuery] ListAuditLogsQuery query, CancellationToken ct) => Mediator.Send(query, ct);
}
