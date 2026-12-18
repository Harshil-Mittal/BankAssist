using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Notifications;

/// <summary>Which notifications also come by email. Security emails, such as password resets, are always sent.</summary>
public sealed record NotificationPreferencesDto(bool Applications, bool Documents, bool Tickets);

public sealed class NotificationPreferenceService(IAppDbContext db, ICurrentUser user, TimeProvider time)
{
    public async Task<NotificationPreferencesDto> GetAsync(CancellationToken ct) =>
        await db.NotificationPreferences.AsNoTracking().Where(p => p.UserId == user.Id)
            .Select(p => new NotificationPreferencesDto(p.EmailApplications, p.EmailDocuments, p.EmailTickets))
            .SingleOrDefaultAsync(ct)
        ?? new NotificationPreferencesDto(true, true, true);

    public async Task<NotificationPreferencesDto> SaveAsync(NotificationPreferencesDto request, CancellationToken ct)
    {
        var preference = await db.NotificationPreferences.SingleOrDefaultAsync(p => p.UserId == user.Id, ct);
        if (preference is null)
        {
            preference = new NotificationPreference { UserId = user.Id };
            db.NotificationPreferences.Add(preference);
        }
        preference.EmailApplications = request.Applications;
        preference.EmailDocuments = request.Documents;
        preference.EmailTickets = request.Tickets;
        preference.UpdatedAt = time.UtcNow();
        await db.SaveChangesAsync(ct);
        return request;
    }
}
