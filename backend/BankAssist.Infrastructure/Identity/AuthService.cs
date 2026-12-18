using BankAssist.Application.Auth;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using BankAssist.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankAssist.Infrastructure.Identity;

internal sealed class AuthService(
    AppDbContext db, UserManager<AppUser> users, TokenFactory tokens,
    IOptions<JwtOptions> options, TimeProvider time, ILogger<AuthService> logger) : IAuthService
{
    private const string BadCredentials = "The email or password is incorrect, or the account is temporarily locked.";
    private const string SessionEnded = "Your session has ended. Please sign in again.";

    // Verified when the email is unknown, so that response time does not reveal which emails are registered.
    private static readonly string DummyHash = new PasswordHasher<AppUser>().HashPassword(new AppUser(), Guid.NewGuid().ToString());

    public async Task<AuthSession> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        // The login and the customer profile must both exist or neither.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var now = time.UtcNow();
        var user = AppUser.Create(request.FullName, request.Email.Trim(), now);
        IdentityErrors.ThrowIfFailed(await users.CreateAsync(user, request.Password));
        IdentityErrors.ThrowIfFailed(await users.AddToRoleAsync(user, Roles.Customer));
        db.Customers.Add(new Customer
        {
            UserId = user.Id, FullName = user.FullName, Email = user.Email!, CreatedAt = now, UpdatedAt = now
        });

        var session = await IssueAsync(user, Guid.NewGuid(), now.AddDays(options.Value.RefreshTokenDays), ct);
        await transaction.CommitAsync(ct);
        return session;
    }

    public async Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
        {
            users.PasswordHasher.VerifyHashedPassword(new AppUser(), DummyHash, request.Password);
            throw new AuthenticationFailedException(BadCredentials);
        }
        if (await users.IsLockedOutAsync(user)) throw new AuthenticationFailedException(BadCredentials);
        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            logger.LogWarning("Failed sign-in for user {UserId}", user.Id);
            throw new AuthenticationFailedException(BadCredentials);
        }
        if (!user.IsActive) throw new AuthenticationFailedException("This account has been deactivated. Please contact support.");

        await users.ResetAccessFailedCountAsync(user);
        return await IssueAsync(user, Guid.NewGuid(), time.UtcNow().AddDays(options.Value.RefreshTokenDays), ct);
    }

    public async Task<AuthSession> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var now = time.UtcNow();
        var hash = TokenFactory.Hash(refreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct)
            ?? throw new AuthenticationFailedException(SessionEnded);

        if (stored.RevokedAt is not null)
        {
            // An already used token came back, so it may have been stolen. End every session descended from that login.
            logger.LogWarning("Refresh token reuse detected for user {UserId}", stored.UserId);
            await RevokeAsync(db.RefreshTokens.Where(t => t.FamilyId == stored.FamilyId), ct);
            throw new AuthenticationFailedException(SessionEnded);
        }

        var user = await users.FindByIdAsync(stored.UserId.ToString());
        if (!stored.IsActive(now) || user is not { IsActive: true }) throw new AuthenticationFailedException(SessionEnded);

        stored.RevokedAt = now;
        try
        {
            // Keeps the original expiry: a session ends a fixed time after sign-in, however active it is.
            return await IssueAsync(user, stored.FamilyId, stored.ExpiresAt, ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AuthenticationFailedException(SessionEnded);
        }
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenFactory.Hash(refreshToken);
        var stored = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is not null) await RevokeAsync(db.RefreshTokens.Where(t => t.FamilyId == stored.FamilyId), ct);
    }

    private async Task RevokeAsync(IQueryable<RefreshToken> query, CancellationToken ct)
    {
        var now = time.UtcNow();
        foreach (var token in await query.Where(t => t.RevokedAt == null).ToListAsync(ct)) token.RevokedAt = now;
        await db.SaveChangesAsync(ct);
    }

    private async Task<AuthSession> IssueAsync(AppUser user, Guid familyId, DateTime refreshExpiresAt, CancellationToken ct)
    {
        var role = (await users.GetRolesAsync(user)).Single();
        var (accessToken, accessExpiresAt) = tokens.CreateAccessToken(user, role);
        var refreshToken = TokenFactory.CreateRefreshToken();

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id, TokenHash = TokenFactory.Hash(refreshToken), FamilyId = familyId,
            CreatedAt = time.UtcNow(), ExpiresAt = refreshExpiresAt
        });
        await db.SaveChangesAsync(ct);

        return new AuthSession(accessToken, accessExpiresAt, refreshToken, refreshExpiresAt,
            new UserDto(user.Id, user.FullName, user.Email!, role));
    }
}
