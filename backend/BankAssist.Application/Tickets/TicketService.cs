using System.Linq.Expressions;
using BankAssist.Application.Abstractions;
using BankAssist.Application.Assistant;
using BankAssist.Application.Audit;
using BankAssist.Application.Common;
using BankAssist.Application.Notifications;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Tickets;

public sealed class TicketService(
    IAppDbContext db, ICurrentUser user, IUserDirectory users, NotificationPublisher notifications, AuditLog audit, TimeProvider time)
{
    private static readonly Expression<Func<SupportTicket, TicketListItemDto>> ListProjection = t =>
        new TicketListItemDto(t.Id, t.Reference, t.Subject, t.Customer.FullName, t.Status, t.Priority,
            t.AssignedAgentName, t.CreatedAt, t.UpdatedAt);

    public async Task<TicketDetailDto> CreateAsync(CreateTicketRequest request, CancellationToken ct)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(c => c.UserId == user.Id, ct)
            ?? throw new NotFoundException("Profile");
        if (request.ApplicationId is { } applicationId &&
            !await db.Applications.AnyAsync(a => a.Id == applicationId && a.CustomerId == customer.Id, ct))
            throw new NotFoundException("Application");

        var now = time.UtcNow();
        var ticket = new SupportTicket
        {
            Reference = ReferenceNumber.Create("TKT", now),
            CustomerId = customer.Id,
            ApplicationId = request.ApplicationId,
            Subject = request.Subject.Trim(),
            Description = request.Description.Trim(),
            Priority = TicketPriority.Medium,
            CreatedAt = now
        };
        ticket.ChangeStatus(TicketStatus.Open, now);
        db.Tickets.Add(ticket);
        audit.Record(AuditActions.TicketCreated, $"Opened {ticket.Reference}: {ticket.Subject}", "Ticket", ticket.Id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(ticket.Id, ct);
    }

    public Task<PagedResult<TicketListItemDto>> ListMineAsync(PageQuery page, CancellationToken ct) =>
        db.Tickets.AsNoTracking()
            .Where(t => t.Customer.UserId == user.Id)
            .OrderByDescending(t => t.UpdatedAt).ThenByDescending(t => t.Id)
            .Select(t => new TicketListItemDto(t.Id, t.Reference, t.Subject, t.Customer.FullName, t.Status, t.Priority,
                null, t.CreatedAt, t.UpdatedAt))
            .ToPagedResultAsync(page, ct);

    public Task<PagedResult<TicketListItemDto>> InboxAsync(TicketQuery query, CancellationToken ct) =>
        Filter(query).OrderByDescending(t => t.UpdatedAt).ThenByDescending(t => t.Id)
            .Select(ListProjection).ToPagedResultAsync(query, ct);

    /// <summary>How many tickets are in each status, for the same filters as the inbox apart from the status itself.</summary>
    public Task<Dictionary<TicketStatus, int>> CountByStatusAsync(TicketQuery query, CancellationToken ct) =>
        Filter(query with { Status = null }).GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, ct);

    private IQueryable<SupportTicket> Filter(TicketQuery query)
    {
        var tickets = db.Tickets.AsNoTracking();
        if (query.Status is { } status) tickets = tickets.Where(t => t.Status == status);
        if (query.Priority is { } priority) tickets = tickets.Where(t => t.Priority == priority);
        if (query.AssignedToMe) tickets = tickets.Where(t => t.AssignedAgentId == user.Id);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            tickets = tickets.Where(t => t.Reference.ToLower().Contains(term) ||
                t.Subject.ToLower().Contains(term) || t.Customer.FullName.ToLower().Contains(term));
        }
        return tickets;
    }

    public async Task<TicketDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var ticket = await Visible(db.Tickets.AsNoTracking(), id)
            .Include(t => t.Customer).Include(t => t.Application).Include(t => t.Messages)
            .SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Ticket");

        var insight = user.IsStaff
            ? await db.AiInsights.AsNoTracking().Where(i => i.TicketId == id)
                .OrderByDescending(i => i.CreatedAt).FirstOrDefaultAsync(ct)
            : null;

        return new TicketDetailDto(
            ticket.Id, ticket.Reference, ticket.Subject, ticket.Description, ticket.Customer.FullName,
            ticket.Status, ticket.Priority, user.IsStaff ? ticket.AssignedAgentName : null,
            ticket.ApplicationId, ticket.Application?.Reference, ticket.CreatedAt, ticket.UpdatedAt,
            [.. ticket.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).Select(m => new TicketMessageDto(
                m.Id, m.IsFromAgent && !user.IsStaff ? "BankAssist support" : m.AuthorName, m.IsFromAgent, m.Body, m.CreatedAt))],
            insight is null ? null : AiInsightDto.From(insight, isStale: ticket.Messages.Any(m => !m.IsFromAgent && m.CreatedAt > insight.CreatedAt)),
            ticket.Rating, ticket.RatingComment);
    }

    public async Task<TicketDetailDto> ReplyAsync(Guid id, ReplyRequest request, CancellationToken ct)
    {
        var ticket = await Visible(db.Tickets, id).Include(t => t.Customer).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("Ticket");

        var now = time.UtcNow();
        if (user.IsStaff)
        {
            ticket.AddAgentMessage(user.Id, user.Name, request.Body, now);
            await notifications.InAppAndEmailAsync(ticket.Customer, NotificationTopic.Tickets, "New reply from support",
                $"We have replied to your ticket {ticket.Reference}: {ticket.Subject}", $"/app/tickets/{ticket.Id}", ct);
        }
        else
        {
            ticket.AddCustomerMessage(user.Id, ticket.Customer.FullName, request.Body, now);
            if (ticket.AssignedAgentId is { } agentId)
            {
                const string title = "Customer replied";
                var message = $"{ticket.Customer.FullName} replied to ticket {ticket.Reference}: {ticket.Subject}";
                var link = $"/agent/tickets/{ticket.Id}";
                // A deactivated agent still gets the in-app note, so it is there if the account is restored.
                if (await users.FindActiveAsync(agentId, ct) is { } agent)
                    await notifications.InAppAndEmailAsync(agentId, agent, NotificationTopic.Tickets, title, message, link, ct);
                else
                    notifications.InApp(agentId, title, message, link);
            }
        }
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<TicketDetailDto> UpdateAsync(Guid id, UpdateTicketRequest request, CancellationToken ct)
    {
        var ticket = await Visible(db.Tickets, id).Include(t => t.Customer).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("Ticket");
        var (oldStatus, oldPriority) = (ticket.Status, ticket.Priority);
        ticket.Priority = request.Priority;
        ticket.ChangeStatus(request.Status, time.UtcNow());

        if (oldStatus == ticket.Status && oldPriority == ticket.Priority) return await GetAsync(id, ct);
        if (ticket.Status == TicketStatus.Resolved && oldStatus != TicketStatus.Resolved)
            await notifications.InAppAndEmailAsync(ticket.Customer, NotificationTopic.Tickets, "Ticket resolved",
                $"We have marked your ticket {ticket.Reference} ({ticket.Subject}) as resolved. If you still need help, reply to it and we will reopen it.",
                $"/app/tickets/{ticket.Id}", ct);
        audit.Record(AuditActions.TicketUpdated,
            $"{ticket.Reference}: status {oldStatus} to {ticket.Status}, priority {oldPriority} to {ticket.Priority}", "Ticket", ticket.Id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<TicketDetailDto> RateAsync(Guid id, RateTicketRequest request, CancellationToken ct)
    {
        var ticket = await Visible(db.Tickets, id).SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Ticket");
        ticket.Rate(request.Rating, request.Comment, time.UtcNow());

        if (ticket.AssignedAgentId is { } agentId)
            notifications.InApp(agentId, "Customer rated a request",
                $"{ticket.Reference} ({ticket.Subject}) was rated {request.Rating} out of 5.", $"/agent/tickets/{ticket.Id}");
        audit.Record(AuditActions.TicketRated, $"Rated {ticket.Reference} {request.Rating} out of 5", "Ticket", ticket.Id);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private IQueryable<SupportTicket> Visible(IQueryable<SupportTicket> tickets, Guid id) =>
        tickets.Where(t => t.Id == id && (user.IsStaff || t.Customer.UserId == user.Id));
}
