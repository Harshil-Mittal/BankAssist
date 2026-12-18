using System.Diagnostics.CodeAnalysis;
using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BankAssist.Application.Assistant;

/// <summary>Answers a customer's question. Implementations receive text whose PII is already masked.</summary>
public interface IAiHelpChat
{
    Task<HelpChatResult> AnswerAsync(HelpChatContext context, CancellationToken ct);
}

/// <summary>What the assistant may draw on: the bank's products and this customer's own requests, nothing else.</summary>
public sealed record HelpChatContext(
    IReadOnlyList<HelpProduct> Products, IReadOnlyList<HelpApplication> Applications,
    IReadOnlyList<HelpTicket> OpenTickets, IReadOnlyList<ChatTurn> Conversation);

public sealed record HelpProduct(
    string Name, ProductType Type, decimal InterestRatePercent, decimal? MinAmount, decimal? MaxAmount, string Description, string Eligibility);

public sealed record HelpApplication(
    string Reference, string Product, ApplicationStatus Status, IReadOnlyList<KycDocumentType> MissingDocuments,
    IReadOnlyList<AiDocument> Documents, DateTime UpdatedAt);

public sealed record HelpTicket(string Reference, string Subject, TicketStatus Status);

public sealed record ChatTurn(bool FromCustomer, string Text);

/// <param name="SuggestTicket">True when a person should take this up, so the app offers to open a support request.</param>
public sealed record HelpAnswer(string Reply, bool SuggestTicket, string? TicketSubject);

public sealed record HelpChatResult(HelpAnswer Answer, string ModelId, int InputTokens, int OutputTokens);

/// <summary>The conversation so far, oldest first. The browser keeps it; the server stores none of it.</summary>
public sealed record ChatRequest(IReadOnlyList<ChatMessageDto> Messages);

public sealed record ChatMessageDto(bool FromCustomer, string Text);

public sealed record ChatReplyDto(string Reply, bool SuggestTicket, string? TicketSubject, string ModelId);

public sealed class ChatRequestValidator : AbstractValidator<ChatRequest>
{
    public const int MaxMessages = 20;
    public const int MaxLength = 1000;

    public ChatRequestValidator()
    {
        RuleFor(x => x.Messages).NotEmpty().Must(m => m.Count <= MaxMessages)
            .WithMessage($"Send at most {MaxMessages} messages.")
            .Must(m => m.Count > 0 && m[^1].FromCustomer).WithMessage("The last message must be the customer's question.");
        RuleForEach(x => x.Messages).ChildRules(m => m.RuleFor(x => x.Text).NotEmpty().MaximumLength(MaxLength));
    }
}

public static class HelpAnswerParser
{
    public static bool TryParse(string? text, [NotNullWhen(true)] out HelpAnswer? answer, out string error)
    {
        answer = null;
        if (!AiJson.TryRead<Payload>(text, out var payload, out error)) return false;
        if (string.IsNullOrWhiteSpace(payload.Reply)) { error = "reply is missing."; return false; }

        var suggest = payload.SuggestTicket ?? false;
        var subject = suggest && !string.IsNullOrWhiteSpace(payload.TicketSubject) ? AiJson.Limit(payload.TicketSubject, 150) : null;
        answer = new HelpAnswer(AiJson.Limit(payload.Reply, 2000), suggest, subject);
        return true;
    }

    private sealed record Payload(string? Reply, bool? SuggestTicket, string? TicketSubject);
}

/// <summary>
/// Gathers what the help assistant may use, masks personal data and asks it. Conversations are not stored:
/// they stay in the customer's browser.
/// </summary>
public sealed class HelpChatService(IAppDbContext db, ICurrentUser user, IAiHelpChat chat, ILogger<HelpChatService> logger)
{
    private const int MaxTurns = 12;
    private const int MaxApplications = 5;

    public async Task<ChatReplyDto> AnswerAsync(ChatRequest request, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.UserId == user.Id, ct)
            ?? throw new NotFoundException("Profile");
        string Mask(string text) => PiiMasker.Mask(text, customer.FullName);

        var products = await db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Type).ThenBy(p => p.Name).ToListAsync(ct);
        var applications = await db.Applications.AsNoTracking().Include(a => a.Product).Include(a => a.Documents)
            .Where(a => a.CustomerId == customer.Id).OrderByDescending(a => a.CreatedAt).Take(MaxApplications).ToListAsync(ct);
        var tickets = await db.Tickets.AsNoTracking()
            .Where(t => t.CustomerId == customer.Id && t.Status != TicketStatus.Resolved)
            .OrderByDescending(t => t.CreatedAt).Take(MaxApplications)
            .Select(t => new { t.Reference, t.Subject, t.Status }).ToListAsync(ct);

        var context = new HelpChatContext(
            [.. products.Select(p => new HelpProduct(p.Name, p.Type, p.InterestRate, p.MinAmount, p.MaxAmount, p.Description, p.Eligibility))],
            [.. applications.Select(a => new HelpApplication(a.Reference, a.Product.Name, a.Status, [.. a.MissingDocuments],
                [.. a.Documents.Select(d => new AiDocument(d.Type, d.Status, d.RejectionReason is null ? null : Mask(d.RejectionReason)))],
                a.UpdatedAt))],
            [.. tickets.Select(t => new HelpTicket(t.Reference, Mask(t.Subject), t.Status))],
            [.. request.Messages.TakeLast(MaxTurns).Select(m => new ChatTurn(m.FromCustomer, Mask(m.Text.Trim())))]);

        var result = await chat.AnswerAsync(context, ct);
        logger.LogInformation("Help chat answer by {ModelId}: {InputTokens} input and {OutputTokens} output tokens",
            result.ModelId, result.InputTokens, result.OutputTokens);
        return new ChatReplyDto(result.Answer.Reply, result.Answer.SuggestTicket, result.Answer.TicketSubject, result.ModelId);
    }
}
