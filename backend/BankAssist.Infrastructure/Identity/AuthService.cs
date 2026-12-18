using BankAssist.Application.Abstractions;
using BankAssist.Application.Audit;
using BankAssist.Application.Auth;
using BankAssist.Application.Common;
using BankAssist.Application.Notifications;
using BankAssist.Application.Settings;
using BankAssist.Domain.Entities;
using BankAssist.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankAssist.Infrastructure.Identity;

internal sealed class AuthService(
    AppDbContext db, UserManager<AppUser> users, TokenFactory tokens, IOptions<JwtOptions> options,
    IOptions<AppOptions> app, ICurrentUser currentUser, NotificationPublisher publisher, AuditLog audit,
    DemoSignInSettings demo, TimeProvider time, ILogger<AuthService> logger) : IAuthService
{
    private const string BadCredentials = "The email or password is incorrect, or the account is temporarily locked.";
    private const string BadCode = "The sign-in code is incorrect or has expired. Sign in again to get a new code.";
    private const string SessionEnded = "Your session has ended. Please sign in again.";
    private const string BadResetLink = "This reset link is invalid or has expired. Ask for a new one.";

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
        audit.RecordFor(user.Id, user.FullName, AuditActions.Registered, "Registered as a customer.", "User", user.Id);

        var session = await IssueAsync(user, Guid.NewGuid(), now.AddDays(options.Value.RefreshTokenDays), ct);
        await transaction.CommitAsync(ct);
        return session;
    }

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim();
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            users.PasswordHasher.VerifyHashedPassword(new AppUser(), DummyHash, request.Password);
            await FailSignInAsync(null, email, "Unknown email.", ct);
            throw new AuthenticationFailedException(BadCredentials);
        }
        if (await users.IsLockedOutAsync(user))
        {
            await FailSignInAsync(user, email, "Account is locked.", ct);
            throw new AuthenticationFailedException(BadCredentials);
        }
        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            logger.LogWarning("Failed sign-in for user {UserId}", user.Id);
            await FailSignInAsync(user, email, "Wrong password.", ct);
            throw new AuthenticationFailedException(BadCredentials);
        }
        if (!user.IsActive)
        {
            await FailSignInAsync(user, email, "Account is deactivated.", ct);
            throw new AuthenticationFailedException("This account has been deactivated. Please contact support.");
        }

        if (user.TwoFactorEnabled)
        {
            if (request.Code is null)
            {
                // The password was right: send a code and ask for it. Codes are tied to the security stamp,
                // so a password reset makes any code already sent useless.
                var code = await users.GenerateTwoFactorTokenAsync(user, TokenOptions.DefaultEmailProvider);
                publisher.Email(Contact(user), "Your sign-in code",
                    $"Your BankAssist sign-in code is {code}. It expires in a few minutes.\n\n" +
                    "If you did not try to sign in, change your password now: someone knows it.");
                await db.SaveChangesAsync(ct);
                return new LoginResult(null);
            }
            if (!await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultEmailProvider, request.Code))
            {
                await FailSignInAsync(user, email, "Wrong sign-in code.", ct);
                throw new AuthenticationFailedException(BadCode);
            }
        }

        await users.ResetAccessFailedCountAsync(user);
        audit.RecordFor(user.Id, user.FullName, AuditActions.SignedIn,
            user.TwoFactorEnabled ? "Signed in with an emailed code." : "Signed in.", "User", user.Id);
        return new LoginResult(await IssueAsync(user, Guid.NewGuid(), time.UtcNow().AddDays(options.Value.RefreshTokenDays), ct));
    }

    public async Task<AuthSession> DemoLoginAsync(string role, CancellationToken ct)
    {
        if (!await demo.IsEnabledAsync(ct)) throw new AuthenticationFailedException("Quick demo sign-in is turned off. Sign in with an email and password.");
        var email = role.ToLowerInvariant() switch
        {
            "customer" => Persistence.DataSeeder.CustomerEmail,
            "agent" => Persistence.DataSeeder.AgentEmail,
            "admin" => Persistence.DataSeeder.AdminEmail,
            _ => throw new InvalidInputException(nameof(role), "Choose customer, agent or admin.")
        };
        var user = await users.FindByEmailAsync(email)
            ?? throw new AuthenticationFailedException("The demo account does not exist on this server.");
        if (!user.IsActive) throw new AuthenticationFailedException("This demo account has been deactivated.");

        audit.RecordFor(user.Id, user.FullName, AuditActions.SignedIn, "Signed in with quick demo sign-in.", "User", user.Id);
        return await IssueAsync(user, Guid.NewGuid(), time.UtcNow().AddDays(options.Value.RefreshTokenDays), ct);
    }

    private async Task FailSignInAsync(AppUser? user, string email, string reason, CancellationToken ct)
    {
        audit.RecordFor(user?.Id, user?.FullName ?? email, AuditActions.SignInFailed, reason, "User", user?.Id);
        // AccessFailedAsync saves through the user store, which also saves the audit entry.
        if (user is not null && reason is "Wrong password." or "Wrong sign-in code.") await users.AccessFailedAsync(user);
        else await db.SaveChangesAsync(ct);
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is not { IsActive: true }) return;

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var link = $"{app.Value.PublicUrl.TrimEnd('/')}/reset-password" +
                   $"?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
        publisher.Email(Contact(user), "Reset your password",
            $"We received a request to reset your password. Open this link within one hour to choose a new one:\n\n{link}\n\n" +
            "If you did not ask for this, ignore this email. Your password stays the same.");
        audit.RecordFor(user.Id, user.FullName, AuditActions.PasswordResetRequested, "Asked for a password reset link.", "User", user.Id);
        await db.SaveChangesAsync(ct);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is not { IsActive: true }) throw Invalid("token", BadResetLink);

        var result = await users.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))) throw Invalid("token", BadResetLink);
        ThrowIfPasswordRejected(result);

        // The person resetting may be locking out someone who stole the password: end every session.
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        publisher.Email(Contact(user), "Your password was reset",
            "Your BankAssist password was just reset and every signed-in device was signed out.\n\n" +
            "If this was not you, reset your password again at once and contact support.");
        audit.RecordFor(user.Id, user.FullName, AuditActions.PasswordReset, "Reset the password with an emailed link.", "User", user.Id);
        await RevokeAsync(db.RefreshTokens.Where(t => t.UserId == user.Id), ct);
    }

    public async Task<AuthSession> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await CurrentAsync();
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
            throw Invalid("currentPassword", "The current password is incorrect.");
        ThrowIfPasswordRejected(result);

        publisher.Email(Contact(user), "Your password was changed",
            "Your BankAssist password was just changed and your other devices were signed out.\n\n" +
            "If this was not you, reset your password at once and contact support.");
        audit.Record(AuditActions.PasswordChanged, "Changed the password.", "User", user.Id);
        await RevokeAsync(db.RefreshTokens.Where(t => t.UserId == user.Id), ct);
        return await IssueAsync(user, Guid.NewGuid(), time.UtcNow().AddDays(options.Value.RefreshTokenDays), ct);
    }

    public async Task<SecuritySettingsDto> GetSecurityAsync(CancellationToken ct) =>
        new((await CurrentAsync()).TwoFactorEnabled);

    public async Task<SecuritySettingsDto> SetTwoFactorAsync(TwoFactorRequest request, CancellationToken ct)
    {
        var user = await CurrentAsync();
        if (!await users.CheckPasswordAsync(user, request.Password)) throw Invalid("password", "The password is incorrect.");
        if (user.TwoFactorEnabled == request.Enabled) return new SecuritySettingsDto(user.TwoFactorEnabled);

        IdentityErrors.ThrowIfFailed(await users.SetTwoFactorEnabledAsync(user, request.Enabled));
        publisher.Email(Contact(user), request.Enabled ? "Two-step sign-in is on" : "Two-step sign-in is off",
            request.Enabled
                ? "From now on, after your password we will email you a code to finish signing in."
                : "You will no longer need an emailed code to sign in. If this was not you, change your password now.");
        audit.Record(request.Enabled ? AuditActions.TwoFactorEnabled : AuditActions.TwoFactorDisabled,
            request.Enabled ? "Turned on two-step sign-in." : "Turned off two-step sign-in.", "User", user.Id);
        await db.SaveChangesAsync(ct);
        return new SecuritySettingsDto(request.Enabled);
    }

    private async Task<AppUser> CurrentAsync() =>
        await users.FindByIdAsync(currentUser.Id.ToString()) is { IsActive: true } user
            ? user
            : throw new AuthenticationFailedException(SessionEnded);

    private static UserContact Contact(AppUser user) => new(user.Email!, user.FullName);

    private static InvalidInputException Invalid(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });

    private static void ThrowIfPasswordRejected(IdentityResult result)
    {
        if (result.Succeeded) return;
        throw Invalid("newPassword", string.Join(" ", result.Errors.Select(e => e.Description)));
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
