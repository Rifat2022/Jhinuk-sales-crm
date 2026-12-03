using Jhinuk.Application.Account;
using Jhinuk.Application.Admin;
using Jhinuk.Application.Common.Models;
using Jhinuk.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jhinuk.WebApi.Controllers;

/// <summary>The signed-in user's own profile, devices and login history.</summary>
[Authorize]
public sealed class AccountController : ApiControllerBase
{
    [HttpGet("profile")]
    public Task<ProfileDto> Profile(CancellationToken ct) => Mediator.Send(new GetMyProfileQuery(), ct);

    [HttpPut("profile")]
    public Task<ProfileDto> UpdateProfile(UpdateProfileInput input, CancellationToken ct) => Mediator.Send(new UpdateMyProfileCommand(input), ct);

    [HttpPost("avatar"), RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<ProfileDto> Avatar(IFormFile file, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        return await Mediator.Send(new UploadAvatarCommand(stream, file.FileName), ct);
    }

    [HttpGet("sessions")]
    public Task<IReadOnlyList<SessionDto>> Sessions(CancellationToken ct) => Mediator.Send(new GetMySessionsQuery(), ct);

    [HttpDelete("sessions/{id:guid}")]
    public async Task<IActionResult> RevokeSession(Guid id, CancellationToken ct)
    {
        await Mediator.Send(new RevokeMySessionCommand(id), ct);
        return NoContent();
    }

    [HttpPost("sessions/revoke-others")]
    public Task<int> RevokeOthers(CancellationToken ct) => Mediator.Send(new RevokeMyOtherSessionsCommand(), ct);

    [HttpGet("login-history")]
    public Task<PagedResult<LoginHistoryDto>> LoginHistory([FromQuery] GetMyLoginHistoryQuery query, CancellationToken ct) => Mediator.Send(query, ct);
}

[Authorize]
public sealed class NotificationsController : ApiControllerBase
{
    [HttpGet]
    public Task<NotificationPageDto> List([FromQuery] ListMyNotificationsQuery query, CancellationToken ct) => Mediator.Send(query, ct);

    [HttpGet("unread-count")]
    public Task<int> UnreadCount(CancellationToken ct) => Mediator.Send(new GetUnreadCountQuery(), ct);

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await Mediator.Send(new MarkNotificationReadCommand(id), ct);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await Mediator.Send(new MarkAllNotificationsReadCommand(), ct);
        return NoContent();
    }
}

/// <summary>Enabled business modules; the app builds its menu from these plus the user's permissions.</summary>
[Authorize]
public sealed class ModulesController : ApiControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ModuleDto>> List(CancellationToken ct) => Mediator.Send(new ListModulesQuery(EnabledOnly: true), ct);
}
