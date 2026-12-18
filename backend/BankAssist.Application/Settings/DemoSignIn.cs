using BankAssist.Application.Abstractions;
using BankAssist.Application.Audit;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Settings;

public sealed record DemoSignInDto(bool Enabled, DateTime? ChangedAt, string? ChangedBy);

public sealed record SetDemoSignInRequest(bool Enabled);

/// <summary>
/// Quick demo sign-in: buttons on the sign-in page that open the seeded customer, agent and admin accounts
/// without a password, so someone evaluating the app can look around. Off until an administrator turns it on.
/// </summary>
public sealed class DemoSignInSettings(IAppDbContext db, AuditLog audit, ICurrentUser user, TimeProvider time)
{
    public const string Key = "demo.quick_sign_in";

    public async Task<bool> IsEnabledAsync(CancellationToken ct) =>
        await db.AppSettings.AsNoTracking().Where(s => s.Key == Key).Select(s => s.Value).SingleOrDefaultAsync(ct) == bool.TrueString;

    public async Task<DemoSignInDto> GetAsync(CancellationToken ct)
    {
        var setting = await db.AppSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Key == Key, ct);
        return new DemoSignInDto(setting?.Value == bool.TrueString, setting?.UpdatedAt, setting?.UpdatedByName);
    }

    public async Task<DemoSignInDto> SetAsync(SetDemoSignInRequest request, CancellationToken ct)
    {
        var setting = await db.AppSettings.SingleOrDefaultAsync(s => s.Key == Key, ct);
        if (setting is null) db.AppSettings.Add(setting = new AppSetting { Key = Key, Value = "" });
        setting.Value = request.Enabled.ToString();
        setting.UpdatedAt = time.UtcNow();
        setting.UpdatedByUserId = user.Id;
        setting.UpdatedByName = user.Name;

        audit.Record(AuditActions.DemoSignInChanged, request.Enabled ? "Turned on quick demo sign-in" : "Turned off quick demo sign-in");
        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }
}
