using BankAssist.Api.Infrastructure;
using BankAssist.Application.Assistant;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize]
[Route("api/v1/ai")]
public sealed class AiController : ControllerBase
{
    /// <summary>Summarises a ticket, scores its sentiment, drafts a reply and suggests next steps. Nothing is sent to the customer.</summary>
    [HttpPost("tickets/{id:guid}/analyze"), Authorize(Policies.Staff), EnableRateLimiting(RateLimits.Ai)]
    public Task<AiInsightDto> Analyze(Guid id, [FromServices] TicketAnalysisService analysis, CancellationToken ct) =>
        analysis.AnalyzeAsync(id, ct);

    /// <summary>Assesses an application: risk signals and a suggested decision. The agent still decides.</summary>
    [HttpPost("applications/{id:guid}/assess"), Authorize(Policies.Staff), EnableRateLimiting(RateLimits.Ai)]
    public Task<AssessmentDto> Assess(Guid id, [FromServices] ApplicationAssessmentService assessments, CancellationToken ct) =>
        assessments.AssessAsync(id, ct);

    /// <summary>The latest assessment of an application, or 204 when there is none.</summary>
    [HttpGet("applications/{id:guid}/assessment"), Authorize(Policies.Staff)]
    public Task<AssessmentDto?> LatestAssessment(Guid id, [FromServices] ApplicationAssessmentService assessments, CancellationToken ct) =>
        assessments.LatestAsync(id, ct);

    /// <summary>Answers a customer's question from the bank's products and their own applications and requests.</summary>
    [HttpPost("chat"), Authorize(Policies.Customer), EnableRateLimiting(RateLimits.Ai)]
    public Task<ChatReplyDto> Chat(ChatRequest request, [FromServices] HelpChatService chat, CancellationToken ct) =>
        chat.AnswerAsync(request, ct);
}
