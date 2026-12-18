using BankAssist.Api.Infrastructure;
using BankAssist.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankAssist.Api.Controllers;

/// <summary>Send AccessToken as "Authorization: Bearer" and keep it in memory only.</summary>
public sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, UserDto User);

[ApiController, AllowAnonymous]
[Route("api/v1/auth")]
public sealed class AuthController(IAuthService auth, IWebHostEnvironment environment) : ControllerBase
{
    private const string CookieName = "bankassist_refresh";

    /// <summary>Registers a customer and signs them in.</summary>
    [HttpPost("register"), EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<AuthResponse>> Register(RegisterRequest request, CancellationToken ct) =>
        Respond(await auth.RegisterAsync(request, ct));

    /// <summary>Signs in. The refresh token is set as an HttpOnly cookie.</summary>
    [HttpPost("login"), EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct) =>
        Respond(await auth.LoginAsync(request, ct));

    /// <summary>Swaps the refresh cookie for a new access token. Each refresh token works once.</summary>
    [HttpPost("refresh"), EnableRateLimiting(RateLimits.Session)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken ct)
    {
        if (Request.Cookies[CookieName] is not { Length: > 0 } token)
            return Problem(statusCode: 401, title: "Authentication failed.", detail: "Please sign in.");
        return Respond(await auth.RefreshAsync(token, ct));
    }

    /// <summary>Ends the session on the server and clears the cookie.</summary>
    [HttpPost("logout"), EnableRateLimiting(RateLimits.Session)]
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
