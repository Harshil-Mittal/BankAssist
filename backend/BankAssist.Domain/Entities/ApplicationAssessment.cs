using BankAssist.Domain.Common;
using BankAssist.Domain.Enums;

namespace BankAssist.Domain.Entities;

/// <summary>
/// One stored AI assessment of an application, kept so that a decision can later be compared with
/// what was suggested. Advisory only: it never changes the application.
/// </summary>
public class ApplicationAssessment : Entity
{
    public Guid ApplicationId { get; init; }
    public required string Summary { get; init; }
    public RiskLevel RiskLevel { get; init; }
    public AiRecommendation Recommendation { get; init; }
    public required string Reasoning { get; init; }
    public List<RiskSignal> Signals { get; init; } = [];
    public required string ModelId { get; init; }
    public int InputTokens { get; init; }
    public int OutputTokens { get; init; }
    public Guid RequestedByUserId { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class RiskSignal
{
    public required string Label { get; init; }
    public required string Detail { get; init; }
    public SignalKind Kind { get; init; }
}
