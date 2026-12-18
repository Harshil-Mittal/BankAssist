using BankAssist.Api.Infrastructure;
using BankAssist.Application.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

/// <summary>CSV downloads for reporting. Each export is itself recorded in the audit log.</summary>
[ApiController, Authorize(Policies.Admin)]
[Route("api/v1/exports")]
public sealed class ExportsController(ExportService exports) : ControllerBase
{
    [HttpGet("applications.csv")]
    public async Task<IActionResult> Applications([FromQuery] ExportQuery query, CancellationToken ct) =>
        Csv(await exports.ApplicationsAsync(query, ct));

    [HttpGet("tickets.csv")]
    public async Task<IActionResult> Tickets([FromQuery] ExportQuery query, CancellationToken ct) =>
        Csv(await exports.TicketsAsync(query, ct));

    [HttpGet("audit.csv")]
    public async Task<IActionResult> Audit([FromQuery] AuditQuery query, CancellationToken ct) =>
        Csv(await exports.AuditLogAsync(query, ct));

    private FileContentResult Csv(CsvFile file) => File(file.Content, "text/csv; charset=utf-8", file.FileName);
}
