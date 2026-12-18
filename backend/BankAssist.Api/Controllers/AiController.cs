using BankAssist.Api.Infrastructure;
using BankAssist.Application.Assistant;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize(Policies.Staff)]
[Route("api/v1/ai")]
public sealed class AiController(TicketAnalysisService analysis) : ControllerBase
{
    /// <summary>Summarises a ticket, scores its sentiment, drafts a reply and suggests next steps. Nothing is sent to the customer.</summary>
    [HttpPost("tickets/{id:guid}/analyze"), EnableRateLimiting(RateLimits.Ai)]
    public Task<AiInsightDto> Analyze(Guid id, CancellationToken ct) => analysis.AnalyzeAsync(id, ct);
}
