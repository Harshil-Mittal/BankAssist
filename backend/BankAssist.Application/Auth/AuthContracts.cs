using BankAssist.Application.Common;
using FluentValidation;

namespace BankAssist.Application.Auth;

public sealed record RegisterRequest(string FullName, string Email, string Password);
public sealed record LoginRequest(string Email, string Password);
public sealed record UserDto(Guid Id, string FullName, string Email, string Role);

/// <param name="RefreshToken">Raw token. It goes into an HttpOnly cookie and is never returned in the body.</param>
public sealed record AuthSession(
    string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, DateTime RefreshTokenExpiresAt, UserDto User);

public interface IAuthService
{
    Task<AuthSession> RegisterAsync(RegisterRequest request, CancellationToken ct);
    Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken ct);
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
    }
}
