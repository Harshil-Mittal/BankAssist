using BankAssist.Application.Abstractions;
using BankAssist.Application.Audit;
using BankAssist.Application.Common;
using BankAssist.Application.Users;
using BankAssist.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BankAssist.Infrastructure.Identity;

internal sealed class UserAdminService(
    AppDbContext db, UserManager<AppUser> users, ICurrentUser currentUser, AuditLog audit, TimeProvider time,
    ILogger<UserAdminService> logger) : IUserAdminService
{
    public Task<PagedResult<UserListItemDto>> ListAsync(UserQuery query, CancellationToken ct)
    {
        var rows =
            from user in db.Users.AsNoTracking()
            join userRole in db.UserRoles on user.Id equals userRole.UserId
            join role in db.Roles on userRole.RoleId equals role.Id
            select new { user, Role = role.Name! };

        if (!string.IsNullOrEmpty(query.Role)) rows = rows.Where(r => r.Role == query.Role);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            rows = rows.Where(r => r.user.FullName.ToLower().Contains(term) || r.user.Email!.ToLower().Contains(term));
        }
        return rows.OrderBy(r => r.user.FullName).ThenBy(r => r.user.Id)
            .Select(r => new UserListItemDto(r.user.Id, r.user.FullName, r.user.Email!, r.Role, r.user.IsActive, r.user.CreatedAt))
            .ToPagedResultAsync(query, ct);
    }

    public async Task<UserListItemDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var user = AppUser.Create(request.FullName, request.Email.Trim(), time.UtcNow());
        IdentityErrors.ThrowIfFailed(await users.CreateAsync(user, request.Password));
        IdentityErrors.ThrowIfFailed(await users.AddToRoleAsync(user, request.Role));
        audit.Record(AuditActions.StaffCreated, $"Added {request.Role.ToLowerInvariant()} {user.FullName} ({user.Email})", "User", user.Id);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation("Admin {AdminId} created {Role} {UserId}", currentUser.Id, request.Role, user.Id);
        return new UserListItemDto(user.Id, user.FullName, user.Email!, request.Role, user.IsActive, user.CreatedAt);
    }

    public async Task SetActiveAsync(Guid id, bool isActive, CancellationToken ct)
    {
        if (id == currentUser.Id) throw new ConflictException("You cannot change the status of your own account.");
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, ct) ?? throw new NotFoundException("User");

        if (user.IsActive == isActive) return;
        user.IsActive = isActive;
        audit.Record(isActive ? AuditActions.UserActivated : AuditActions.UserDeactivated,
            $"{(isActive ? "Reactivated" : "Deactivated")} {user.FullName} ({user.Email})", "User", user.Id);
        if (!isActive)
        {
            var now = time.UtcNow();
            foreach (var token in await db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null).ToListAsync(ct))
                token.RevokedAt = now;
        }
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Admin {AdminId} set user {UserId} active={IsActive}", currentUser.Id, id, isActive);
    }
}
