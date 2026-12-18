using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BankAssist.Application.Assistant;

/// <summary>
/// Gathers the context for one ticket, masks personal data, asks the assistant and stores the answer.
/// Masking happens here, not in the Bedrock client, so it applies whichever provider is configured.
/// </summary>
public sealed class TicketAnalysisService(
    IAppDbContext db, ICurrentUser user, IAiAssistantService assistant, TimeProvider time, ILogger<TicketAnalysisService> logger)
{
    /// <summary>The model writes this instead of a name, because it is never told the customer's name.</summary>
    public const string CustomerNamePlaceholder = "{{CUSTOMER_NAME}}";

    private const int MaxMessages = 30;
    private const int MaxApplications = 5;

    public async Task<AiInsightDto> AnalyzeAsync(Guid ticketId, CancellationToken ct)
    {
        // Everything the model sees was written before this moment, so later messages make the insight stale.
        var startedAt = time.UtcNow();
        var ticket = await db.Tickets.AsNoTracking().Include(t => t.Customer).Include(t => t.Messages)
            .SingleOrDefaultAsync(t => t.Id == ticketId, ct) ?? throw new NotFoundException("Ticket");

        var result = await assistant.AnalyzeAsync(await BuildContextAsync(ticket, ct), ct);

        var insight = new AiInsight
        {
            TicketId = ticket.Id,
            Summary = result.Analysis.Summary,
            Sentiment = result.Analysis.Sentiment,
            SentimentScore = result.Analysis.SentimentScore,
            SuggestedReply = result.Analysis.SuggestedReply.Replace(CustomerNamePlaceholder, ticket.Customer.FullName),
            NextActions = [.. result.Analysis.NextBestActions],
            ModelId = result.ModelId,
            InputTokens = result.InputTokens,
            OutputTokens = result.OutputTokens,
            RequestedByUserId = user.Id,
            CreatedAt = startedAt
        };
        db.AiInsights.Add(insight);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("AI analysis of ticket {TicketId} by {ModelId}: {InputTokens} input and {OutputTokens} output tokens",
            ticket.Id, result.ModelId, result.InputTokens, result.OutputTokens);
        return AiInsightDto.From(insight, isStale: false);
    }

    private async Task<AiTicketContext> BuildContextAsync(SupportTicket ticket, CancellationToken ct)
    {
        string Mask(string text) => PiiMasker.Mask(text, ticket.Customer.FullName);

        var applications = await db.Applications.AsNoTracking()
            .Include(a => a.Product).Include(a => a.Documents).Include(a => a.History)
            .Where(a => a.CustomerId == ticket.CustomerId)
            .OrderByDescending(a => a.Id == ticket.ApplicationId).ThenByDescending(a => a.CreatedAt)
            .Take(MaxApplications).ToListAsync(ct);
        var products = await db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Name).Select(p => p.Name).ToListAsync(ct);

        return new AiTicketContext(
            Mask(ticket.Subject), Mask(ticket.Description), ticket.Priority,
            [.. ticket.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).TakeLast(MaxMessages)
                .Select(m => new AiMessage(m.IsFromAgent, Mask(m.Body), m.CreatedAt))],
            [.. applications.Select(a => new AiApplication(
                a.Reference, a.Product.Name, a.Status, a.Id == ticket.ApplicationId,
                a.History.OrderByDescending(h => h.ChangedAt).Select(h => h.Remarks).FirstOrDefault() is { } remarks ? Mask(remarks) : null,
                [.. a.MissingDocuments],
                [.. a.Documents.Select(d => new AiDocument(d.Type, d.Status, d.RejectionReason is null ? null : Mask(d.RejectionReason)))]))],
            products);
    }
}
