using BankAssist.Api.Infrastructure;
using BankAssist.Application.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize(Policies.Admin)]
[Route("api/v1/settings")]
public sealed class SettingsController(AiSettingsService ai, DemoSignInSettings demo) : ControllerBase
{
    /// <summary>The AI provider in use, and what the server knows about each one.</summary>
    [HttpGet("ai")]
    public Task<AiSettingsDto> GetAi(CancellationToken ct) => ai.GetAsync(ct);

    /// <summary>Switches the AI provider. Takes effect with the next AI request, with no restart.</summary>
    [HttpPut("ai")]
    public Task<AiSettingsDto> SetAi(SetAiProviderRequest request, CancellationToken ct) => ai.SetAsync(request, ct);

    /// <summary>Sends one short question to a provider and reports whether it answered. Nothing is saved.</summary>
    [HttpPost("ai/test"), EnableRateLimiting(RateLimits.Ai)]
    public Task<AiTestResult> TestAi(SetAiProviderRequest request, CancellationToken ct) => ai.TestAsync(request, ct);

    /// <summary>Whether the sign-in page offers quick demo sign-in.</summary>
    [HttpGet("demo-sign-in")]
    public Task<DemoSignInDto> GetDemoSignIn(CancellationToken ct) => demo.GetAsync(ct);

    /// <summary>Turns quick demo sign-in on or off.</summary>
    [HttpPut("demo-sign-in")]
    public Task<DemoSignInDto> SetDemoSignIn(SetDemoSignInRequest request, CancellationToken ct) => demo.SetAsync(request, ct);
}
