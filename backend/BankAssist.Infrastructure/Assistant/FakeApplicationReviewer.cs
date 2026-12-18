using BankAssist.Application.Assistant;
using BankAssist.Application.Common;
using BankAssist.Application.Kyc;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;

namespace BankAssist.Infrastructure.Assistant;

/// <summary>
/// Rule-based stand-in for the AI assessment, so the review screen works without Bedrock. Its model id is
/// "fake", which the screen shows. The thresholds are simple illustrations, not credit policy.
/// </summary>
internal sealed class FakeApplicationReviewer : IAiApplicationReviewer
{
    public Task<AssessmentResult> AssessAsync(AiApplicationContext c, CancellationToken ct)
    {
        var signals = new List<RiskSignal>();
        void Add(SignalKind kind, string label, string detail) => signals.Add(new RiskSignal { Kind = kind, Label = label, Detail = detail });

        // KYC
        var rejected = c.Documents.Where(d => d.Status == VerificationStatus.Rejected).ToList();
        var pending = c.Documents.Where(d => d.Status == VerificationStatus.Pending).ToList();
        var kycIssue = c.MissingDocuments.Count > 0 || rejected.Count > 0;
        if (c.MissingDocuments.Count > 0)
            Add(SignalKind.Concern, "KYC incomplete", "Not uploaded yet: " + string.Join(", ", c.MissingDocuments.Select(KycService.Label)) + ".");
        if (rejected.Count > 0)
            Add(SignalKind.Concern, "Document rejected", string.Join(" ", rejected.Select(d => $"The {KycService.Label(d.Type)} was rejected" + (d.RejectionReason is null ? "." : $": {d.RejectionReason}."))));
        if (pending.Count > 0)
            Add(SignalKind.Caution, "Documents to verify", "Waiting for review: " + string.Join(", ", pending.Select(d => KycService.Label(d.Type))) + ".");
        if (!kycIssue && pending.Count == 0 && c.Documents.Count > 0)
            Add(SignalKind.Positive, "KYC verified", "Every required document has been verified.");

        // Affordability and limits, by product
        var type = c.Product.Type;
        if (c.RequestedAmount is { } amount && (amount < c.Product.MinAmount || amount > c.Product.MaxAmount))
            Add(SignalKind.Concern, "Outside product limits",
                $"{Money.Rupees(amount)} is outside the {c.Product.Name} range of {Money.Rupees(c.Product.MinAmount ?? 0)} to {Money.Rupees(c.Product.MaxAmount ?? 0)}.");

        if (type == ProductType.PersonalLoan && c.Affordability.InstalmentsToIncomePercent is { } burden)
        {
            var detail = $"Instalments would take {burden:0.#}% of the monthly income of {Money.Rupees(c.Affordability.MonthlyIncome)}" +
                (c.Affordability.ExistingMonthlyInstalments > 0 ? $", including {Money.Rupees(c.Affordability.ExistingMonthlyInstalments)} for existing loans." : ".");
            if (burden > 50) Add(SignalKind.Concern, "High repayment burden", detail);
            else if (burden > 35) Add(SignalKind.Caution, "Moderate repayment burden", detail);
            else Add(SignalKind.Positive, "Affordable instalment", detail);
        }
        if (type == ProductType.CreditCard && c.Affordability.AmountToAnnualIncome is { } limitRatio)
        {
            var detail = $"The requested limit is {limitRatio:0.##} times the yearly income.";
            if (limitRatio > 0.5m) Add(SignalKind.Concern, "Limit high for income", detail);
            else if (limitRatio > 0.3m) Add(SignalKind.Caution, "Limit fairly high for income", detail);
            else Add(SignalKind.Positive, "Limit suits income", detail);
        }
        if (type == ProductType.FixedDeposit && c.Affordability.AmountToAnnualIncome is > 3m)
            Add(SignalKind.Caution, "Large deposit", $"The deposit is {c.Affordability.AmountToAnnualIncome:0.#} times the yearly income, so the source of funds may need a check.");
        if (type is ProductType.FixedDeposit or ProductType.SavingsAccount && signals.All(s => s.Kind != SignalKind.Concern))
            Add(SignalKind.Positive, "Low-risk product", "A deposit product carries no credit risk for the bank.");

        // Profile
        var credit = type is ProductType.PersonalLoan or ProductType.CreditCard;
        if (credit && c.EmploymentType is EmploymentType.Student or EmploymentType.Other)
            Add(SignalKind.Caution, "Income may be irregular", $"Employment is recorded as {c.EmploymentType.ToString().ToLowerInvariant()}.");
        if (credit && c.ApplicantAge is < 21 or > 60)
            Add(SignalKind.Caution, "Age outside the usual range", $"The applicant is {c.ApplicantAge}, so check the product's age criteria.");
        if (c.CustomerForDays < 30)
            Add(SignalKind.Caution, "New customer", $"The customer joined {c.CustomerForDays} days ago, so there is little history with the bank.");
        var rejectedBefore = c.OtherApplications.Count(o => o.Status == ApplicationStatus.Rejected && o.Type == type);
        if (rejectedBefore > 0)
            Add(SignalKind.Caution, "Earlier rejection", $"{rejectedBefore} earlier application for this kind of product was rejected.");

        var risk = signals.Any(s => s.Kind == SignalKind.Concern) ? RiskLevel.High
            : signals.Any(s => s.Kind == SignalKind.Caution) ? RiskLevel.Medium : RiskLevel.Low;
        var recommendation = kycIssue || pending.Count > 0 ? AiRecommendation.NeedsInformation
            : risk == RiskLevel.High ? AiRecommendation.Reject : AiRecommendation.Approve;

        var asked = c.RequestedAmount is { } requested
            ? $"{Money.Rupees(requested)}" + (c.TenureMonths is { } months ? $" over {months} months" : "")
            : "an account";
        var summary = $"Application for {c.Product.Name}: {asked}. The applicant is {c.EmploymentType.ToString().ToLowerInvariant()} " +
            $"with a yearly income of {Money.Rupees(c.AnnualIncome)}.";
        var reasoning = recommendation switch
        {
            AiRecommendation.NeedsInformation => "KYC is not complete, so a decision should wait until every document is uploaded and verified.",
            AiRecommendation.Reject => "At least one serious concern stands against this application: " +
                string.Join("; ", signals.Where(s => s.Kind == SignalKind.Concern).Select(s => s.Label.ToLowerInvariant())) + ".",
            _ when risk == RiskLevel.Medium => "Documents are in order and nothing rules the application out, but the cautions above are worth a look before approving.",
            _ => "Documents are verified and the figures are within comfortable limits."
        };

        var assessment = new AiAssessment(summary, risk, recommendation, reasoning, signals.Take(8).ToList());
        return Task.FromResult(new AssessmentResult(assessment, "fake", 0, 0));
    }
}
