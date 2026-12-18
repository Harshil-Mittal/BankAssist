using BankAssist.Domain.Common;
using BankAssist.Domain.Enums;

namespace BankAssist.Domain.Entities;

public class SupportTicket : Entity
{
    private readonly List<TicketMessage> _messages = [];
    private readonly List<AiInsight> _insights = [];

    public required string Reference { get; init; }
    public Guid CustomerId { get; init; }
    public Customer Customer { get; init; } = null!;
    /// <summary>The application the ticket is about, if any.</summary>
    public Guid? ApplicationId { get; init; }
    public ProductApplication? Application { get; init; }
    public required string Subject { get; init; }
    public required string Description { get; init; }
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; private set; } = TicketStatus.Open;
    public Guid? AssignedAgentId { get; private set; }
    public string? AssignedAgentName { get; private set; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<TicketMessage> Messages => _messages;
    public IReadOnlyCollection<AiInsight> Insights => _insights;

    public TicketMessage AddCustomerMessage(Guid userId, string name, string body, DateTime now)
    {
        // A customer reply reopens a resolved ticket; otherwise it goes back to the agent's court.
        Status = AssignedAgentId is null ? TicketStatus.Open : TicketStatus.InProgress;
        return AddMessage(userId, name, isFromAgent: false, body, now);
    }

    public TicketMessage AddAgentMessage(Guid agentId, string name, string body, DateTime now)
    {
        if (Status == TicketStatus.Resolved)
            throw new DomainRuleException("This ticket is resolved. Reopen it before replying.");

        // The first agent to reply takes ownership.
        if (AssignedAgentId is null) (AssignedAgentId, AssignedAgentName) = (agentId, name);
        Status = TicketStatus.AwaitingCustomer;
        return AddMessage(agentId, name, isFromAgent: true, body, now);
    }

    public void ChangeStatus(TicketStatus status, DateTime now)
    {
        Status = status;
        UpdatedAt = now;
    }

    public void AddInsight(AiInsight insight) => _insights.Add(insight);

    private TicketMessage AddMessage(Guid userId, string name, bool isFromAgent, string body, DateTime now)
    {
        var message = new TicketMessage
        {
            TicketId = Id,
            AuthorUserId = userId,
            AuthorName = name,
            IsFromAgent = isFromAgent,
            Body = body.Trim(),
            CreatedAt = now
        };
        _messages.Add(message);
        UpdatedAt = now;
        return message;
    }
}
