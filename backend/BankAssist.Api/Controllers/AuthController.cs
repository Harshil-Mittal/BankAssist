using BankAssist.Api.Infrastructure;
using BankAssist.Application.Auth;
using BankAssist.Application.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankAssist.Api.Controllers;

/// <summary>Send AccessToken as "Authorization: Bearer" and keep it in memory only.</summary>
public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, UserDto User);

/// <summary>
/// The result of a sign-in. When CodeRequired is true a code was emailed: send login again with it.
/// Otherwise Session holds the new session.
/// </summary>
public sealed record LoginResponse(bool CodeRequired, AuthResponse? Session);

public sealed record DemoSignInStatus(bool Enabled);

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(IAuthService auth, DemoSignInSettings demo, IWebHostEnvironment environment) : ControllerBase
{
    private const string CookieName = "bankassist_refresh";

    /// <summary>Registers a customer and signs them in.</summary>
    [HttpPost("register"), AllowAnonymous, EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct) =>
        Respond(await auth.RegisterAsync(request, ct));

    /// <summary>
    /// Signs in. The refresh token is set as an HttpOnly cookie. With two-step sign-in on, the first call
    /// emails a code and returns CodeRequired; the second call sends the code.
    /// </summary>
    [HttpPost("login"), AllowAnonymous, EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct) =>
        await auth.LoginAsync(request, ct) is { Session: { } session }
            ? new LoginResponse(false, Respond(session))
            : new LoginResponse(true, null);

    /// <summary>Whether the sign-in page shows the quick demo sign-in buttons.</summary>
    [HttpGet("demo"), AllowAnonymous]
    public async Task<DemoSignInStatus> DemoStatus(CancellationToken ct) => new(await demo.IsEnabledAsync(ct));

    /// <summary>Signs in to the seeded customer, agent or admin account with no password. Only while quick demo sign-in is on.</summary>
    [HttpPost("demo/{role}"), AllowAnonymous, EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<AuthResponse>> DemoLogin(string role, CancellationToken ct) => Respond(await auth.DemoLoginAsync(role, ct));

    /// <summary>Emails a password reset link if the account exists. The response is the same either way.</summary>
    [HttpPost("forgot-password"), AllowAnonymous, EnableRateLimiting(RateLimits.Login)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        await auth.ForgotPasswordAsync(request, ct);
        return Accepted();
    }

    /// <summary>Sets a new password with the token from the reset email. Every session of the account ends.</summary>
    [HttpPost("reset-password"), AllowAnonymous, EnableRateLimiting(RateLimits.Login)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        await auth.ResetPasswordAsync(request, ct);
        return NoContent();
    }

    /// <summary>Changes the password. Other sessions end; this one gets new tokens.</summary>
    [HttpPost("change-password"), Authorize, EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken ct) =>
        Respond(await auth.ChangePasswordAsync(request, ct));

    [HttpGet("security"), Authorize]
    public Task<SecuritySettingsDto> Security(CancellationToken ct) => auth.GetSecurityAsync(ct);

    /// <summary>Turns two-step sign-in (a code emailed at each sign-in) on or off. Needs the password.</summary>
    [HttpPut("security/two-factor"), Authorize, EnableRateLimiting(RateLimits.Login)]
    public Task<SecuritySettingsDto> SetTwoFactor(TwoFactorRequest request, CancellationToken ct) => auth.SetTwoFactorAsync(request, ct);

    /// <summary>Swaps the refresh cookie for a new access token. Each refresh token works once.</summary>
    [HttpPost("refresh"), AllowAnonymous, EnableRateLimiting(RateLimits.Session)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken ct)
    {
        if (Request.Cookies[CookieName] is not { Length: > 0 } token)
            return Problem(statusCode: 401, title: "Authentication failed.", detail: "Please sign in.");
        return Respond(await auth.RefreshAsync(token, ct));
    }

    /// <summary>Ends the session on the server and clears the cookie.</summary>
    [HttpPost("logout"), AllowAnonymous, EnableRateLimiting(RateLimits.Session)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (Request.Cookies[CookieName] is { Length: > 0 } token) await auth.LogoutAsync(token, ct);
        Response.Cookies.Delete(CookieName, CookieOptions(expires: null));
        return NoContent();
    }

    private AuthResponse Respond(AuthSession session)
    {
        Response.Cookies.Append(CookieName, session.RefreshToken, CookieOptions(session.RefreshTokenExpiresAt));
        return new AuthResponse(session.AccessToken, session.AccessTokenExpiresAt, session.User);
    }

    // SameSite=Strict keeps other sites from sending the cookie, which is the CSRF protection for refresh and logout.
    private CookieOptions CookieOptions(DateTime? expires) => new()
    {
        HttpOnly = true, Secure = !environment.IsDevelopment(), SameSite = SameSiteMode.Strict, Path = "/api/v1/auth", Expires = expires
    };
}
