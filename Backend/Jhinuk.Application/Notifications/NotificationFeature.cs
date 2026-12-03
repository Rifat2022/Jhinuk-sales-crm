using Jhinuk.Application.Common.Interfaces;
using Jhinuk.Application.Common.Models;
using Jhinuk.Domain.Platform;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Jhinuk.Application.Notifications;

public sealed record NotificationDto(Guid Id, NotificationType Type, string Title, string? Body, string? Link, DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt);

public sealed record NotificationPageDto(PagedResult<NotificationDto> Page, int UnreadCount);

public sealed record ListMyNotificationsQuery : PageQuery, IRequest<NotificationPageDto>
{
    public bool UnreadOnly { get; init; }
}

public sealed record GetUnreadCountQuery : IRequest<int>;
public sealed record MarkNotificationReadCommand(Guid Id) : IRequest;
public sealed record MarkAllNotificationsReadCommand : IRequest;

public sealed class NotificationService(IApplicationDbContext db, TimeProvider clock) : INotificationService
{
    public void Add(Guid userId, NotificationType type, string title, string? body, string? link) =>
        db.Notifications.Add(new Notification
        {
            UserId = userId, Type = type, Title = title.Length > 200 ? title[..200] : title, Body = body, Link = link,
            CreatedAt = clock.GetUtcNow()
        });
}

public sealed class NotificationHandlers(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider clock) :
    IRequestHandler<ListMyNotificationsQuery, NotificationPageDto>,
    IRequestHandler<GetUnreadCountQuery, int>,
    IRequestHandler<MarkNotificationReadCommand>,
    IRequestHandler<MarkAllNotificationsReadCommand>
{
    public async Task<NotificationPageDto> Handle(ListMyNotificationsQuery request, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var query = db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        if (request.UnreadOnly) query = query.Where(n => n.ReadAt == null);
        var page = await query.OrderByDescending(n => n.CreatedAt)
            .Select(n => new NotificationDto(n.Id, n.Type, n.Title, n.Body, n.Link, n.CreatedAt, n.ReadAt))
            .ToPagedAsync(request, ct);
        return new NotificationPageDto(page, await db.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null, ct));
    }

    public Task<int> Handle(GetUnreadCountQuery request, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        return db.Notifications.CountAsync(n => n.UserId == userId && n.ReadAt == null, ct);
    }

    public async Task Handle(MarkNotificationReadCommand request, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var now = clock.GetUtcNow();
        await db.Notifications.Where(n => n.Id == request.Id && n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
    }

    public async Task Handle(MarkAllNotificationsReadCommand request, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var now = clock.GetUtcNow();
        await db.Notifications.Where(n => n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
    }
}
