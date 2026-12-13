using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MonitoringPlatform.Application.Interfaces;
using MonitoringPlatform.Domain.Entities;
using MonitoringPlatform.Infrastructure.Persistence.Firebase;

namespace MonitoringPlatform.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly IFirestoreStore _store;
    private readonly ICurrentUserContext _currentUser;

    public NotificationsController(IFirestoreStore store, ICurrentUserContext currentUser)
    {
        _store = store;
        _currentUser = currentUser;
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken)
    {
        var unread = await _store.QueryAsync<UserNotification>(
            FirestoreCollections.UserNotifications,
            n => n.UserId == _currentUser.UserId && !n.IsRead,
            cancellationToken);

        return Ok(new { count = unread.Count });
    }

    [HttpPost("{id}/mark-read")]
    public async Task<IActionResult> MarkAsRead(Guid id, CancellationToken cancellationToken)
    {
        var notification = await _store.GetByIdAsync<UserNotification>(
            FirestoreCollections.UserNotifications,
            id.ToString(),
            cancellationToken);

        if (notification == null || notification.UserId != _currentUser.UserId)
        {
            return NotFound();
        }

        notification.IsRead = true;
        notification.ReadAtUtc = DateTime.UtcNow;

        await _store.UpsertAsync(
            FirestoreCollections.UserNotifications,
            notification.Id.ToString(),
            notification,
            cancellationToken);

        return Ok();
    }

    [HttpPost("mark-all-read")]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken)
    {
        var notifications = await _store.QueryAsync<UserNotification>(
            FirestoreCollections.UserNotifications,
            n => n.UserId == _currentUser.UserId && !n.IsRead,
            cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var notification in notifications)
        {
            notification.IsRead = true;
            notification.ReadAtUtc = now;
        }

        if (notifications.Count > 0)
        {
            await _store.UpsertBatchAsync(
                FirestoreCollections.UserNotifications,
                notifications.Select(n => (n.Id.ToString(), n)),
                cancellationToken);
        }

        return Ok(new { count = notifications.Count });
    }

    [HttpPost("create")]
    public async Task<IActionResult> CreateNotification(
        [FromBody] CreateNotificationRequest request,
        CancellationToken cancellationToken)
    {
        var user = await _store.GetByIdAsync<FirebaseUserRecord>(
            FirestoreCollections.Users,
            _currentUser.UserId.ToString(),
            cancellationToken);

        if (user == null)
        {
            return NotFound();
        }

        var notification = new UserNotification
        {
            Id = Guid.NewGuid(),
            UserId = _currentUser.UserId,
            TenantId = user.TenantId,
            NotificationType = request.NotificationType,
            ResourceId = request.ResourceId,
            ResourceTitle = request.ResourceTitle,
            ResourceUrl = request.ResourceUrl,
            IsRead = false,
            CreatedAtUtc = DateTime.UtcNow,
        };

        await _store.UpsertAsync(
            FirestoreCollections.UserNotifications,
            notification.Id.ToString(),
            notification,
            cancellationToken);

        return Ok(new { id = notification.Id });
    }

    public class CreateNotificationRequest
    {
        public string NotificationType { get; set; } = string.Empty;
        public string? ResourceId { get; set; }
        public string? ResourceTitle { get; set; }
        public string? ResourceUrl { get; set; }
    }
}
