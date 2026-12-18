using BankAssist.Application.Assistant;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;

namespace BankAssist.Infrastructure.Assistant;

/// <summary>
/// Rule-based stand-in for Bedrock: free, offline and predictable. Its model id is "fake", which the
/// agent screen shows, so its output cannot be mistaken for a real model's.
/// </summary>
internal sealed class FakeAiAssistantService : IAiAssistantService
{
    private static readonly string[] NegativeWords =
        ["angry", "upset", "frustrat", "unacceptable", "worst", "terrible", "complain", "delay", "still waiting", "no response", "not happy", "disappointed"];
    private static readonly string[] PositiveWords = ["thank", "great", "happy", "excellent", "appreciate", "helpful", "wonderful"];

    public Task<AiAnalysisResult> AnalyzeAsync(AiTicketContext context, CancellationToken ct)
    {
        var customerText = string.Join(' ', context.Messages.Where(m => !m.IsFromAgent).Select(m => m.Body)
            .Prepend(context.Description).Prepend(context.Subject));
        int Count(string[] words) => words.Count(w => customerText.Contains(w, StringComparison.OrdinalIgnoreCase));

        var score = Math.Clamp((Count(PositiveWords) - Count(NegativeWords)) * 0.35, -0.95, 0.95);
        var sentiment = score > 0.2 ? Sentiment.Positive : score < -0.2 ? Sentiment.Negative : Sentiment.Neutral;

        var application = context.Applications.FirstOrDefault(a => a.IsTicketSubject) ?? context.Applications.FirstOrDefault();
        var missing = application is { Status: ApplicationStatus.Submitted or ApplicationStatus.UnderReview }
            ? application.MissingDocuments : [];
        var missingText = string.Join(", ", missing.Select(Application.Kyc.KycService.Label));

        var actions = new List<NextBestAction>();
        if (sentiment == Sentiment.Negative)
            actions.Add(new() { Action = "Escalate to a supervisor", Reason = "The customer is unhappy and needs a quick answer.", Priority = TicketPriority.High });
        if (missing.Count > 0)
            actions.Add(new() { Action = "Request missing KYC", Reason = $"Application {application!.Reference} still needs: {missingText}.", Priority = TicketPriority.High });
        if (sentiment != Sentiment.Negative && context.Applications.Count == 0 && context.AvailableProducts.Count > 0)
            actions.Add(new() { Action = $"Offer product: {context.AvailableProducts[0]}", Reason = "The customer has no applications yet.", Priority = TicketPriority.Low });
        if (actions.Count == 0)
            actions.Add(new() { Action = "Reply with the current status", Reason = "Nothing is missing from the customer's side.", Priority = TicketPriority.Medium });

        var status = application is null ? "" : $" Your application {application.Reference} for {application.Product} is currently {StatusText(application.Status)}.";
        var request = missing.Count > 0 ? $" To move ahead, please upload the following in the BankAssist app: {missingText}." : "";
        var reply = $"""
            Dear {TicketAnalysisService.CustomerNamePlaceholder},

            Thank you for contacting us about "{context.Subject}".{(sentiment == Sentiment.Negative ? " We are sorry for the trouble this has caused." : "")}{status}{request}

            Regards,
            BankAssist Support
            """;
        var summary = $"The customer contacted support about \"{context.Subject}\"" + (context.Messages.Count switch { 0 => ".", 1 => " and there is 1 follow-up message.", var n => $" and there are {n} follow-up messages." }) +
            (application is null ? " They have no applications." : $" Application {application.Reference} is {StatusText(application.Status)}.") +
            (missing.Count > 0 ? $" Missing documents: {missingText}." : "");

        return Task.FromResult(new AiAnalysisResult(new AiAnalysis(summary, sentiment, score, reply, actions), "fake", 0, 0));
    }

    private static string StatusText(ApplicationStatus status) => status switch
    {
        ApplicationStatus.UnderReview => "under review",
        ApplicationStatus.KycVerified => "KYC verified and awaiting a decision",
        _ => status.ToString().ToLowerInvariant()
    };
}
