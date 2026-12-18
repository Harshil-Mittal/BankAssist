using BankAssist.Api.Infrastructure;
using BankAssist.Application.Analytics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize(Policies.Staff)]
[Route("api/v1/analytics")]
public sealed class AnalyticsController(AnalyticsService analytics) : ControllerBase
{
    /// <summary>Key figures and trends for the last 7, 30 or 90 days.</summary>
    [HttpGet]
    public Task<AnalyticsDto> Get([FromQuery] AnalyticsQuery query, CancellationToken ct) => analytics.GetAsync(query, ct);
}
