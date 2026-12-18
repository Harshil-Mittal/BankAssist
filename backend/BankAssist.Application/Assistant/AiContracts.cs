using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;

namespace BankAssist.Application.Assistant;

/// <summary>Analyses a support ticket. Implementations receive text whose PII is already masked.</summary>
public interface IAiAssistantService
{
    Task<AiAnalysisResult> AnalyzeAsync(AiTicketContext context, CancellationToken ct);
}

public sealed record AiTicketContext(
    string Subject, string Description, TicketPriority Priority,
    IReadOnlyList<AiMessage> Messages, IReadOnlyList<AiApplication> Applications, IReadOnlyList<string> AvailableProducts);

public sealed record AiMessage(bool IsFromAgent, string Body, DateTime SentAt);

public sealed record AiApplication(
    string Reference, string Product, ApplicationStatus Status, bool IsTicketSubject, string? LatestRemarks,
    IReadOnlyList<KycDocumentType> MissingDocuments, IReadOnlyList<AiDocument> Documents);

public sealed record AiDocument(KycDocumentType Type, VerificationStatus Status, string? RejectionReason);

public sealed record AiAnalysis(
    string Summary, Sentiment Sentiment, double SentimentScore, string SuggestedReply, IReadOnlyList<NextBestAction> NextBestActions);

public sealed record AiAnalysisResult(AiAnalysis Analysis, string ModelId, int InputTokens, int OutputTokens);

/// <param name="IsStale">True when the customer has written since the analysis.</param>
public sealed record AiInsightDto(
    Guid Id, string Summary, Sentiment Sentiment, double SentimentScore, string SuggestedReply,
    IReadOnlyList<NextBestAction> NextBestActions, string ModelId, DateTime CreatedAt, bool IsStale)
{
    public static AiInsightDto From(AiInsight i, bool isStale) => new(
        i.Id, i.Summary, i.Sentiment, i.SentimentScore, i.SuggestedReply, i.NextActions, i.ModelId, i.CreatedAt, isStale);
}
