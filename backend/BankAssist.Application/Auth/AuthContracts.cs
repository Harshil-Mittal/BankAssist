using BankAssist.Application.Common;
using FluentValidation;

namespace BankAssist.Application.Auth;

public sealed record RegisterRequest(string FullName, string Email, string Password);
/// <param name="Code">The emailed sign-in code, for accounts with two-step sign-in. Leave out on the first attempt.</param>
public sealed record LoginRequest(string Email, string Password, string? Code = null);
public sealed record ForgotPasswordRequest(string Email);
public sealed record ResetPasswordRequest(string Email, string Token, string NewPassword);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public sealed record TwoFactorRequest(bool Enabled, string Password);
public sealed record SecuritySettingsDto(bool TwoFactorEnabled);
public sealed record UserDto(Guid Id, string FullName, string Email, string Role);

/// <param name="RefreshToken">Raw token. It goes into an HttpOnly cookie and is never returned in the body.</param>
public sealed record AuthSession(
    string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, DateTime RefreshTokenExpiresAt, UserDto User);

/// <summary>Either a session, or, for two-step sign-in, a code was emailed and the caller must send it.</summary>
public sealed record LoginResult(AuthSession? Session)
{
    public bool CodeRequired => Session is null;
}

public interface IAuthService
{
    Task<AuthSession> RegisterAsync(RegisterRequest request, CancellationToken ct);
    Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken ct);
    /// <summary>Signs in to a seeded demo account ("Customer", "Agent" or "Admin") with no password, when quick demo sign-in is on.</summary>
    Task<AuthSession> DemoLoginAsync(string role, CancellationToken ct);
    /// <summary>Emails a reset link if the account exists. Says nothing either way, so emails cannot be probed.</summary>
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct);
    /// <summary>Sets a new password and ends every session of the account.</summary>
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct);
    /// <summary>Changes the signed-in user's password, ends their other sessions and starts a new one here.</summary>
    Task<AuthSession> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct);
    Task<SecuritySettingsDto> GetSecurityAsync(CancellationToken ct);
    Task<SecuritySettingsDto> SetTwoFactorAsync(TwoFactorRequest request, CancellationToken ct);
    Task<AuthSession> RefreshAsync(string refreshToken, CancellationToken ct);
    Task LogoutAsync(string refreshToken, CancellationToken ct);
}

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.FullName).PersonName();
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        // Composition rules are enforced by ASP.NET Core Identity's password policy.
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Code).Matches("^[0-9]{6}$").WithMessage("Enter the 6-digit code.").When(x => x.Code is not null);
    }
}

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Token).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(128);
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(128)
            .NotEqual(x => x.CurrentPassword).WithMessage("Choose a password different from the current one.");
    }
}

public sealed class TwoFactorRequestValidator : AbstractValidator<TwoFactorRequest>
{
    public TwoFactorRequestValidator() => RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
}
