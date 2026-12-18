using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Infrastructure.Identity;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BankAssist.Api.Infrastructure;

internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private System.Security.Claims.ClaimsPrincipal Principal =>
        accessor.HttpContext?.User ?? throw new InvalidOperationException("There is no current request.");

    public Guid Id => Guid.Parse(Principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
        ?? throw new InvalidOperationException("The request is not authenticated."));

    public string Name => Principal.FindFirst(AppClaims.Name)?.Value ?? "";

    public bool IsAuthenticated => accessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    // UseForwardedHeaders has already replaced this with the client address that CloudFront passed on.
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public bool IsStaff => Principal.IsInRole(Roles.Agent) || Principal.IsInRole(Roles.Admin);
}
