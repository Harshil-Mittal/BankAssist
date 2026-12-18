using BankAssist.Application.Abstractions;
using BankAssist.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Infrastructure.Identity;

internal sealed class UserDirectory(AppDbContext db) : IUserDirectory
{
    public Task<UserContact?> FindActiveAsync(Guid userId, CancellationToken ct) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive && u.Email != null)
            .Select(u => new UserContact(u.Email!, u.FullName))
            .SingleOrDefaultAsync(ct);
}
