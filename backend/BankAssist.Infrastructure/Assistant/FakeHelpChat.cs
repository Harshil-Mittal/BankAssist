using BankAssist.Application.Assistant;
using BankAssist.Application.Common;
using BankAssist.Application.Kyc;
using BankAssist.Domain.Enums;

namespace BankAssist.Infrastructure.Assistant;

/// <summary>
/// Keyword-based stand-in for the help assistant. It answers from the same data the model would get, so the
/// chat can be tried without Bedrock. Its model id is "fake", which the chat shows.
/// </summary>
internal sealed class FakeHelpChat : IAiHelpChat
{
    public Task<HelpChatResult> AnswerAsync(HelpChatContext context, CancellationToken ct)
    {
        var question = context.Conversation.LastOrDefault(t => t.FromCustomer)?.Text ?? "";
        bool Asks(params string[] words) => words.Any(w => question.Contains(w, StringComparison.OrdinalIgnoreCase));

        var answer =
            Asks("otp", "pin", "cvv", "password") ? new HelpAnswer(
                "Please never share your password, PIN, OTP or CVV with anyone, including BankAssist staff or this chat. " +
                "If you think one of them has been misused, open a support request now and we will help you secure your account.",
                true, "Possible misuse of my security details")
            : Asks("fraud", "stolen", "unauthori", "complain", "refund", "charged", "agent", "human", "person") ? new HelpAnswer(
                "I'm sorry about this. A member of our team should look into it. You can open a support request with this conversation attached, and an agent will reply.",
                true, "Help needed: " + Shorten(question))
            : Asks("document", "kyc", "upload", "pan", "aadhaar", "address") ? Documents(context)
            : Asks("status", "application", "applied", "approved", "rejected", "pending", "track") ? Status(context)
            : Asks("ticket", "request", "support") ? Tickets(context)
            : Asks("fd", "fixed deposit", "deposit") ? Product(context, ProductType.FixedDeposit)
            : Asks("loan", "emi", "borrow") ? Product(context, ProductType.PersonalLoan)
            : Asks("card", "credit") ? Product(context, ProductType.CreditCard)
            : Asks("saving", "account") ? Product(context, ProductType.SavingsAccount)
            : Asks("rate", "interest", "product") ? Rates(context)
            : Asks("hi", "hello", "hey", "namaste") ? new HelpAnswer(
                "Hello! I can tell you about our products and rates, the status of your applications, and which documents are still needed. What would you like to know?",
                false, null)
            : new HelpAnswer(
                "I can't answer that from the information I have. You can open a support request and one of our agents will help.",
                true, Shorten(question));

        return Task.FromResult(new HelpChatResult(answer, "fake", 0, 0));
    }

    private static HelpAnswer Documents(HelpChatContext context)
    {
        var open = context.Applications.Where(a => a.Status is ApplicationStatus.Submitted or ApplicationStatus.UnderReview).ToList();
        if (open.Count == 0)
            return new HelpAnswer("You have no applications waiting for documents. When you apply, you can upload your PAN card, Aadhaar card and address proof on the application's page.", false, null);

        var lines = open.Select(a =>
        {
            var rejected = a.Documents.Where(d => d.Status == VerificationStatus.Rejected).Select(d => KycService.Label(d.Type)).ToList();
            var parts = new List<string>();
            if (a.MissingDocuments.Count > 0) parts.Add("still needs " + string.Join(", ", a.MissingDocuments.Select(KycService.Label)));
            if (rejected.Count > 0) parts.Add("needs a new " + string.Join(", ", rejected));
            return $"{a.Reference} ({a.Product}): " + (parts.Count > 0 ? string.Join(" and ", parts) : "all documents are uploaded and with our team") + ".";
        });
        return new HelpAnswer(string.Join("\n", lines) + "\nYou can upload documents on each application's page.", false, null);
    }

    private static HelpAnswer Status(HelpChatContext context)
    {
        if (context.Applications.Count == 0)
            return new HelpAnswer("You haven't applied for anything yet. You can browse our products on the Products page.", false, null);
        var lines = context.Applications.Select(a => $"{a.Reference} ({a.Product}): {StatusText(a.Status)}, last updated {a.UpdatedAt:d MMM}.");
        return new HelpAnswer(string.Join("\n", lines), false, null);
    }

    private static HelpAnswer Tickets(HelpChatContext context) => context.OpenTickets.Count == 0
        ? new HelpAnswer("You have no open support requests. If you need help with something, you can open one from Support.", false, null)
        : new HelpAnswer(string.Join("\n", context.OpenTickets.Select(t => $"{t.Reference}: \"{t.Subject}\" is {TicketText(t.Status)}.")), false, null);

    private static HelpAnswer Product(HelpChatContext context, ProductType type)
    {
        var products = context.Products.Where(p => p.Type == type).ToList();
        if (products.Count == 0) return Rates(context);
        var lines = products.Select(p => $"{p.Name}: {p.InterestRatePercent:0.##}% a year" + Limits(p) + $". {p.Eligibility}");
        var tail = type == ProductType.PersonalLoan ? "\nTo see your monthly instalment, use the calculator on the Products page." : "";
        return new HelpAnswer(string.Join("\n", lines) + tail, false, null);
    }

    private static HelpAnswer Rates(HelpChatContext context) =>
        new(string.Join("\n", context.Products.Select(p => $"{p.Name}: {p.InterestRatePercent:0.##}% a year" + Limits(p) + ".")), false, null);

    private static string Limits(HelpProduct p) => (p.MinAmount, p.MaxAmount) switch
    {
        ({ } min, { } max) => $", from {Money.Rupees(min)} to {Money.Rupees(max)}",
        ({ } min, null) => $", from {Money.Rupees(min)}",
        (null, { } max) => $", up to {Money.Rupees(max)}",
        _ => ""
    };

    private static string Shorten(string text)
    {
        var line = text.ReplaceLineEndings(" ").Trim();
        return line.Length <= 70 ? line : line[..70].TrimEnd() + "…";
    }

    private static string StatusText(ApplicationStatus status) => status switch
    {
        ApplicationStatus.UnderReview => "under review",
        ApplicationStatus.KycVerified => "KYC verified, waiting for a decision",
        _ => status.ToString().ToLowerInvariant()
    };

    private static string TicketText(TicketStatus status) => status switch
    {
        TicketStatus.InProgress => "being worked on",
        TicketStatus.AwaitingCustomer => "waiting for your reply",
        _ => "open"
    };
}
