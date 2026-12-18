using System.Diagnostics.CodeAnalysis;
using BankAssist.Application.Abstractions;
using BankAssist.Application.Audit;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BankAssist.Application.Assistant;

/// <summary>Assesses an application for the agent. Implementations receive no name, contact details or ID numbers.</summary>
public interface IAiApplicationReviewer
{
    Task<AssessmentResult> AssessAsync(AiApplicationContext context, CancellationToken ct);
}

/// <summary>
/// The facts of one application. The figures in <see cref="Affordability"/> are worked out here, so the
/// model never has to do arithmetic.
/// </summary>
public sealed record AiApplicationContext(
    AiProductTerms Product, decimal? RequestedAmount, int? TenureMonths, decimal AnnualIncome, EmploymentType EmploymentType,
    string? Purpose, int? ApplicantAge, int CustomerForDays, ApplicationStatus Status,
    IReadOnlyList<AiDocument> Documents, IReadOnlyList<KycDocumentType> MissingDocuments,
    AiAffordability Affordability, IReadOnlyList<AiOtherApplication> OtherApplications);

public sealed record AiProductTerms(
    string Name, ProductType Type, decimal InterestRatePercent, decimal? MinAmount, decimal? MaxAmount, string Eligibility);

/// <param name="ExistingMonthlyInstalments">For the customer's approved loans, at their products' current rates.</param>
/// <param name="InstalmentsToIncomePercent">New and existing instalments as a share of monthly income.</param>
/// <param name="AmountToAnnualIncome">The amount asked for, or deposited, divided by the yearly income.</param>
public sealed record AiAffordability(
    decimal MonthlyIncome, decimal? NewMonthlyInstalment, decimal ExistingMonthlyInstalments,
    decimal? InstalmentsToIncomePercent, decimal? AmountToAnnualIncome);

public sealed record AiOtherApplication(string Product, ProductType Type, ApplicationStatus Status, decimal? Amount, int? TenureMonths);

public sealed record AiAssessment(
    string Summary, RiskLevel RiskLevel, AiRecommendation Recommendation, string Reasoning, IReadOnlyList<RiskSignal> Signals);

public sealed record AssessmentResult(AiAssessment Assessment, string ModelId, int InputTokens, int OutputTokens);

/// <param name="IsStale">True when the application has changed since the assessment, for example a document was verified.</param>
public sealed record AssessmentDto(
    Guid Id, string Summary, RiskLevel RiskLevel, AiRecommendation Recommendation, string Reasoning,
    IReadOnlyList<RiskSignal> Signals, string ModelId, DateTime CreatedAt, bool IsStale)
{
    public static AssessmentDto From(ApplicationAssessment a, DateTime applicationUpdatedAt) => new(
        a.Id, a.Summary, a.RiskLevel, a.Recommendation, a.Reasoning, a.Signals, a.ModelId, a.CreatedAt, applicationUpdatedAt > a.CreatedAt);
}

public static class AssessmentParser
{
    private const int MaxSignals = 8;

    public static bool TryParse(string? text, [NotNullWhen(true)] out AiAssessment? assessment, out string error)
    {
        assessment = null;
        if (!AiJson.TryRead<Payload>(text, out var payload, out error)) return false;
        if (string.IsNullOrWhiteSpace(payload.Summary)) { error = "summary is missing."; return false; }
        if (string.IsNullOrWhiteSpace(payload.Reasoning)) { error = "reasoning is missing."; return false; }
        if (!AiJson.TryParseName<RiskLevel>(payload.RiskLevel, out var risk)) { error = "riskLevel must be low, medium or high."; return false; }
        if (!AiJson.TryParseName<AiRecommendation>(payload.Recommendation, out var recommendation))
        {
            error = "recommendation must be approve, needs_information or reject.";
            return false;
        }

        var signals = (payload.Signals ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s?.Label) && !string.IsNullOrWhiteSpace(s.Detail))
            .Take(MaxSignals)
            .Select(s => new RiskSignal
            {
                Label = AiJson.Limit(s!.Label!, 80),
                Detail = AiJson.Limit(s.Detail!, 300),
                Kind = AiJson.TryParseName<SignalKind>(s.Kind, out var kind) ? kind : SignalKind.Caution
            })
            .ToList();
        if (signals.Count == 0) { error = "signals needs at least one item."; return false; }

        assessment = new AiAssessment(AiJson.Limit(payload.Summary, 1000), risk, recommendation, AiJson.Limit(payload.Reasoning, 1000), signals);
        return true;
    }

    private sealed record Payload(string? Summary, string? RiskLevel, string? Recommendation, string? Reasoning, List<SignalPayload?>? Signals);

    private sealed record SignalPayload(string? Label, string? Detail, string? Kind);
}

/// <summary>
/// Builds the facts of an application, asks the reviewer and stores the answer. The agent still decides:
/// nothing here changes the application.
/// </summary>
public sealed class ApplicationAssessmentService(
    IAppDbContext db, ICurrentUser user, IAiApplicationReviewer reviewer, AuditLog audit, TimeProvider time,
    ILogger<ApplicationAssessmentService> logger)
{
    public async Task<AssessmentDto> AssessAsync(Guid applicationId, CancellationToken ct)
    {
        var startedAt = time.UtcNow();
        var application = await db.Applications.AsNoTracking()
            .Include(a => a.Customer).Include(a => a.Product).Include(a => a.Documents)
            .SingleOrDefaultAsync(a => a.Id == applicationId, ct) ?? throw new NotFoundException("Application");
        if (application.IsClosed) throw new ConflictException($"This application is already {application.Status}, so there is nothing to assess.");

        var result = await reviewer.AssessAsync(await BuildContextAsync(application, startedAt, ct), ct);

        var assessment = new ApplicationAssessment
        {
            ApplicationId = application.Id,
            Summary = result.Assessment.Summary,
            RiskLevel = result.Assessment.RiskLevel,
            Recommendation = result.Assessment.Recommendation,
            Reasoning = result.Assessment.Reasoning,
            Signals = [.. result.Assessment.Signals],
            ModelId = result.ModelId,
            InputTokens = result.InputTokens,
            OutputTokens = result.OutputTokens,
            RequestedByUserId = user.Id,
            CreatedAt = startedAt
        };
        db.ApplicationAssessments.Add(assessment);
        audit.Record(AuditActions.ApplicationAssessed,
            $"AI assessment of {application.Reference}: {Describe(assessment.Recommendation)}, {assessment.RiskLevel.ToString().ToLowerInvariant()} risk",
            "Application", application.Id);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("AI assessment of application {ApplicationId} by {ModelId}: {InputTokens} input and {OutputTokens} output tokens",
            application.Id, result.ModelId, result.InputTokens, result.OutputTokens);
        return AssessmentDto.From(assessment, application.UpdatedAt);
    }

    public async Task<AssessmentDto?> LatestAsync(Guid applicationId, CancellationToken ct)
    {
        var updatedAt = await db.Applications.Where(a => a.Id == applicationId).Select(a => (DateTime?)a.UpdatedAt).SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("Application");
        var latest = await db.ApplicationAssessments.AsNoTracking().Where(a => a.ApplicationId == applicationId)
            .OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(ct);
        return latest is null ? null : AssessmentDto.From(latest, updatedAt);
    }

    /// <summary>"approve", "more information" or "reject", for audit entries.</summary>
    public static string Describe(AiRecommendation recommendation) => recommendation switch
    {
        AiRecommendation.Approve => "approve",
        AiRecommendation.NeedsInformation => "more information",
        _ => "reject"
    };

    private async Task<AiApplicationContext> BuildContextAsync(ProductApplication a, DateTime now, CancellationToken ct)
    {
        var others = await db.Applications.AsNoTracking().Include(o => o.Product)
            .Where(o => o.CustomerId == a.CustomerId && o.Id != a.Id)
            .OrderByDescending(o => o.CreatedAt).Take(10).ToListAsync(ct);

        var monthlyIncome = Math.Round(a.AnnualIncome / 12, 2);
        var existing = others
            .Where(o => o is { Status: ApplicationStatus.Approved, Product.Type: ProductType.PersonalLoan, RequestedAmount: not null, TenureMonths: not null })
            .Sum(o => Money.MonthlyInstalment(o.RequestedAmount!.Value, o.Product.InterestRate, o.TenureMonths!.Value));
        decimal? instalment = a is { Product.Type: ProductType.PersonalLoan, RequestedAmount: { } amount, TenureMonths: { } months }
            ? Money.MonthlyInstalment(amount, a.Product.InterestRate, months)
            : null;
        decimal? burden = monthlyIncome > 0 && (instalment is not null || existing > 0)
            ? Math.Round(((instalment ?? 0) + existing) / monthlyIncome * 100, 1)
            : null;
        decimal? amountToIncome = a.RequestedAmount is { } requested && a.AnnualIncome > 0 ? Math.Round(requested / a.AnnualIncome, 2) : null;

        return new AiApplicationContext(
            new AiProductTerms(a.Product.Name, a.Product.Type, a.Product.InterestRate, a.Product.MinAmount, a.Product.MaxAmount, a.Product.Eligibility),
            a.RequestedAmount, a.TenureMonths, a.AnnualIncome, a.EmploymentType,
            a.Purpose is null ? null : PiiMasker.Mask(a.Purpose, a.Customer.FullName),
            AgeOn(a.Customer.DateOfBirth, now), Math.Max(0, (int)(now - a.Customer.CreatedAt).TotalDays), a.Status,
            [.. a.Documents.OrderBy(d => d.Type).Select(d => new AiDocument(d.Type, d.Status,
                d.RejectionReason is null ? null : PiiMasker.Mask(d.RejectionReason, a.Customer.FullName)))],
            [.. a.MissingDocuments],
            new AiAffordability(monthlyIncome, instalment, Math.Round(existing, 2), burden, amountToIncome),
            [.. others.Select(o => new AiOtherApplication(o.Product.Name, o.Product.Type, o.Status, o.RequestedAmount, o.TenureMonths))]);
    }

    private static int? AgeOn(DateOnly? birth, DateTime now)
    {
        if (birth is not { } b) return null;
        var today = DateOnly.FromDateTime(now);
        var age = today.Year - b.Year;
        return b > today.AddYears(-age) ? age - 1 : age;
    }
}
