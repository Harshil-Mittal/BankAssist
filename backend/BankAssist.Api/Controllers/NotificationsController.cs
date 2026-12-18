using BankAssist.Application.Common;
using BankAssist.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

/// <summary>The signed-in user's own notifications.</summary>
[ApiController, Authorize]
[Route("api/v1/notifications")]
public sealed class NotificationsController(NotificationService notifications, NotificationPreferenceService preferences) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<NotificationDto>> List([FromQuery] PageQuery page, CancellationToken ct) => notifications.ListAsync(page, ct);

    [HttpGet("unread-count")]
    public Task<UnreadCountDto> UnreadCount(CancellationToken ct) => notifications.UnreadCountAsync(ct);

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct)
    {
        await notifications.MarkReadAsync(id, ct);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        await notifications.MarkAllReadAsync(ct);
        return NoContent();
    }

    /// <summary>Which notifications are also sent by email. In-app notifications are always on.</summary>
    [HttpGet("preferences")]
    public Task<NotificationPreferencesDto> Preferences(CancellationToken ct) => preferences.GetAsync(ct);

    [HttpPut("preferences")]
    public Task<NotificationPreferencesDto> SavePreferences(NotificationPreferencesDto request, CancellationToken ct) =>
        preferences.SaveAsync(request, ct);
}
