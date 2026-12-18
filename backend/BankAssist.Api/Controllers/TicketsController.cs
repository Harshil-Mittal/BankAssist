using BankAssist.Api.Infrastructure;
using BankAssist.Application.Common;
using BankAssist.Application.Tickets;
using BankAssist.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize]
[Route("api/v1/tickets")]
public sealed class TicketsController(TicketService tickets) : ControllerBase
{
    [HttpPost, Authorize(Policies.Customer)]
    public async Task<ActionResult<TicketDetailDto>> Create(CreateTicketRequest request, CancellationToken ct)
    {
        var ticket = await tickets.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { ticket.Id }, ticket);
    }

    /// <summary>The signed-in customer's own tickets.</summary>
    [HttpGet("mine"), Authorize(Policies.Customer)]
    public Task<PagedResult<TicketListItemDto>> Mine([FromQuery] PageQuery page, CancellationToken ct) => tickets.ListMineAsync(page, ct);

    /// <summary>The staff inbox, most recently updated first.</summary>
    [HttpGet, Authorize(Policies.Staff)]
    public Task<PagedResult<TicketListItemDto>> Inbox([FromQuery] TicketQuery query, CancellationToken ct) => tickets.InboxAsync(query, ct);

    /// <summary>The number of tickets in each status. Takes the inbox's filters and ignores the status.</summary>
    [HttpGet("counts"), Authorize(Policies.Staff)]
    public Task<Dictionary<TicketStatus, int>> Counts([FromQuery] TicketQuery query, CancellationToken ct) =>
        tickets.CountByStatusAsync(query, ct);

    [HttpGet("{id:guid}")]
    public Task<TicketDetailDto> Get(Guid id, CancellationToken ct) => tickets.GetAsync(id, ct);

    /// <summary>Adds a reply from the customer or from staff. The first agent to reply is assigned the ticket.</summary>
    [HttpPost("{id:guid}/replies")]
    public Task<TicketDetailDto> Reply(Guid id, ReplyRequest request, CancellationToken ct) => tickets.ReplyAsync(id, request, ct);

    [HttpPut("{id:guid}"), Authorize(Policies.Staff)]
    public Task<TicketDetailDto> Update(Guid id, UpdateTicketRequest request, CancellationToken ct) => tickets.UpdateAsync(id, request, ct);

    /// <summary>The customer rates a resolved request from 1 to 5.</summary>
    [HttpPost("{id:guid}/rating"), Authorize(Policies.Customer)]
    public Task<TicketDetailDto> Rate(Guid id, RateTicketRequest request, CancellationToken ct) => tickets.RateAsync(id, request, ct);
}
