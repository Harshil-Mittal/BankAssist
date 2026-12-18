using BankAssist.Api.Infrastructure;
using BankAssist.Application.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize(Policies.Admin)]
[Route("api/v1/settings")]
public sealed class SettingsController(AiSettingsService ai) : ControllerBase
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
}
