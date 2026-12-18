using BankAssist.Api.Infrastructure;
using BankAssist.Application.Audit;
using BankAssist.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize(Policies.Admin)]
[Route("api/v1/audit")]
public sealed class AuditController(AuditQueries audit) : ControllerBase
{
    /// <summary>Who did what and when, newest first.</summary>
    [HttpGet]
    public Task<PagedResult<AuditEntryDto>> List([FromQuery] AuditQuery query, CancellationToken ct) => audit.ListAsync(query, ct);

    /// <summary>The action names the log can hold, for filtering.</summary>
    [HttpGet("actions")]
    public IReadOnlyList<string> Actions() => AuditActions.All;
}
