using BankAssist.Api.Infrastructure;
using BankAssist.Application.Applications;
using BankAssist.Application.Common;
using BankAssist.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize]
[Route("api/v1/applications")]
public sealed class ApplicationsController(ApplicationService applications) : ControllerBase
{
    [HttpPost, Authorize(Policies.Customer)]
    public async Task<ActionResult<ApplicationDetailDto>> Create(CreateApplicationRequest request, CancellationToken ct)
    {
        var application = await applications.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { application.Id }, application);
    }

    /// <summary>The signed-in customer's own applications, newest first.</summary>
    [HttpGet("mine"), Authorize(Policies.Customer)]
    public Task<PagedResult<ApplicationListItemDto>> Mine([FromQuery] PageQuery page, CancellationToken ct) =>
        applications.ListMineAsync(page, ct);

    /// <summary>The staff queue, oldest first.</summary>
    [HttpGet, Authorize(Policies.Staff)]
    public Task<PagedResult<ApplicationListItemDto>> Queue([FromQuery] ApplicationQuery query, CancellationToken ct) =>
        applications.QueueAsync(query, ct);

    /// <summary>The number of applications in each status. Takes the queue's filters and ignores the status.</summary>
    [HttpGet("counts"), Authorize(Policies.Staff)]
    public Task<Dictionary<ApplicationStatus, int>> Counts([FromQuery] ApplicationQuery query, CancellationToken ct) =>
        applications.CountByStatusAsync(query, ct);

    /// <summary>One application with its history and documents. Customers get 404 for anyone else's.</summary>
    [HttpGet("{id:guid}")]
    public Task<ApplicationDetailDto> Get(Guid id, CancellationToken ct) => applications.GetAsync(id, ct);

    /// <summary>Moves an application on, records who did it, and notifies the customer in the app and by email.</summary>
    [HttpPost("{id:guid}/status"), Authorize(Policies.Staff)]
    public Task<ApplicationDetailDto> ChangeStatus(Guid id, ChangeStatusRequest request, CancellationToken ct) =>
        applications.ChangeStatusAsync(id, request, ct);

    /// <summary>The customer takes back an application that has not been decided yet.</summary>
    [HttpPost("{id:guid}/withdraw"), Authorize(Policies.Customer)]
    public Task<ApplicationDetailDto> Withdraw(Guid id, WithdrawApplicationRequest? request, CancellationToken ct) =>
        applications.WithdrawAsync(id, request ?? new WithdrawApplicationRequest(null), ct);
}
