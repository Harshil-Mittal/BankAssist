using BankAssist.Domain.Common;
using BankAssist.Domain.Enums;

namespace BankAssist.Domain.Entities;

/// <summary>One stored AI analysis of a ticket. Advisory only: it never changes a ticket or application.</summary>
public class AiInsight : Entity
{
    public Guid TicketId { get; init; }
    public required string Summary { get; init; }
    public Sentiment Sentiment { get; init; }
    /// <summary>From -1 (very negative) to 1 (very positive).</summary>
    public double SentimentScore { get; init; }
    public required string SuggestedReply { get; init; }
    public List<NextBestAction> NextActions { get; init; } = [];
    public required string ModelId { get; init; }
    public int InputTokens { get; init; }
    public int OutputTokens { get; init; }
    public Guid RequestedByUserId { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class NextBestAction
{
    public required string Action { get; init; }
    public required string Reason { get; init; }
    public TicketPriority Priority { get; init; }
}
