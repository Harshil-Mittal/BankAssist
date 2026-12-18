using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Applications;

internal static class ApplicationQueries
{
    /// <summary>
    /// Loads a full application if the caller may see it: staff see all, customers only their own.
    /// Every read and write of a single application goes through here, so ownership is checked in one place.
    /// </summary>
    public static async Task<ProductApplication> FindVisibleAsync(
        this IQueryable<ProductApplication> applications, Guid id, ICurrentUser user, CancellationToken ct) =>
        await applications
            .Include(a => a.Customer).Include(a => a.Product).Include(a => a.Documents).Include(a => a.History)
            .SingleOrDefaultAsync(a => a.Id == id && (user.IsStaff || a.Customer.UserId == user.Id), ct)
        ?? throw new NotFoundException("Application");
}
