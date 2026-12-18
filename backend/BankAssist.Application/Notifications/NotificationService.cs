using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Notifications;

public sealed record NotificationDto(Guid Id, string Title, string Message, string? Link, bool IsRead, DateTime CreatedAt);
public sealed record UnreadCountDto(int Count);

public sealed class NotificationService(IAppDbContext db, ICurrentUser user)
{
    public Task<PagedResult<NotificationDto>> ListAsync(PageQuery page, CancellationToken ct) =>
        db.Notifications.AsNoTracking()
            .Where(n => n.UserId == user.Id)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.Link, n.IsRead, n.CreatedAt))
            .ToPagedResultAsync(page, ct);

    public async Task<UnreadCountDto> UnreadCountAsync(CancellationToken ct) =>
        new(await db.Notifications.CountAsync(n => n.UserId == user.Id && !n.IsRead, ct));

    public async Task MarkReadAsync(Guid id, CancellationToken ct)
    {
        var notification = await db.Notifications.SingleOrDefaultAsync(n => n.Id == id && n.UserId == user.Id, ct)
            ?? throw new NotFoundException("Notification");
        notification.IsRead = true;
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkAllReadAsync(CancellationToken ct)
    {
        var unread = await db.Notifications.Where(n => n.UserId == user.Id && !n.IsRead).ToListAsync(ct);
        unread.ForEach(n => n.IsRead = true);
        await db.SaveChangesAsync(ct);
    }
}
