using BankAssist.Domain.Common;
using BankAssist.Domain.Enums;

namespace BankAssist.Domain.Entities;

/// <summary>
/// A customer's application for a product. This is the aggregate root for its status
/// history and KYC documents, so every status rule lives here and nowhere else.
/// </summary>
public class ProductApplication : Entity
{
    public static readonly IReadOnlyList<KycDocumentType> RequiredDocuments = Enum.GetValues<KycDocumentType>();

    private static readonly Dictionary<ApplicationStatus, ApplicationStatus[]> Transitions = new()
    {
        [ApplicationStatus.Submitted] = [ApplicationStatus.UnderReview],
        [ApplicationStatus.UnderReview] = [ApplicationStatus.KycVerified, ApplicationStatus.Rejected],
        [ApplicationStatus.KycVerified] = [ApplicationStatus.Approved, ApplicationStatus.Rejected],
        [ApplicationStatus.Approved] = [],
        [ApplicationStatus.Rejected] = [],
        [ApplicationStatus.Withdrawn] = []
    };

    private readonly List<StatusChange> _history = [];
    private readonly List<KycDocument> _documents = [];

    private ProductApplication() { }

    public string Reference { get; private set; } = null!;
    public Guid CustomerId { get; private set; }
    public Customer Customer { get; private set; } = null!;
    public Guid ProductId { get; private set; }
    public Product Product { get; private set; } = null!;

    public decimal? RequestedAmount { get; private set; }
    public int? TenureMonths { get; private set; }
    public decimal AnnualIncome { get; private set; }
    public EmploymentType EmploymentType { get; private set; }
    public string? Purpose { get; private set; }

    public ApplicationStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    /// <summary>Optimistic concurrency token: two agents cannot both decide the same application.</summary>
    public Guid Version { get; private set; }

    public IReadOnlyCollection<StatusChange> History => _history;
    public IReadOnlyCollection<KycDocument> Documents => _documents;

    public bool IsClosed => Transitions[Status].Length == 0;
    public bool AcceptsDocuments => Status is ApplicationStatus.Submitted or ApplicationStatus.UnderReview;

    public IEnumerable<KycDocumentType> MissingDocuments => RequiredDocuments
        .Where(type => !_documents.Any(d => d.Type == type && d.Status != VerificationStatus.Rejected));

    public bool IsKycComplete => RequiredDocuments
        .All(type => _documents.Any(d => d.Type == type && d.Status == VerificationStatus.Verified));

    public IReadOnlyList<ApplicationStatus> AllowedTransitions => Transitions[Status];

    /// <summary>The customer can take an application back at any point before a decision.</summary>
    public bool CanWithdraw => !IsClosed;

    public static ProductApplication Submit(
        string reference, Customer customer, Product product, decimal? requestedAmount, int? tenureMonths,
        decimal annualIncome, EmploymentType employmentType, string? purpose, DateTime now)
    {
        if (!product.IsActive) throw new DomainRuleException("This product is not open for applications.");
        if (!customer.IsComplete) throw new DomainRuleException("Complete your profile before applying.");

        var application = new ProductApplication
        {
            Reference = reference,
            CustomerId = customer.Id,
            Customer = customer,
            ProductId = product.Id,
            Product = product,
            RequestedAmount = requestedAmount,
            TenureMonths = tenureMonths,
            AnnualIncome = annualIncome,
            EmploymentType = employmentType,
            Purpose = purpose,
            CreatedAt = now
        };
        application.Record(null, ApplicationStatus.Submitted, customer.UserId, customer.FullName, "Application submitted", now);
        return application;
    }

    public StatusChange ChangeStatus(ApplicationStatus next, Guid actorId, string actorName, string? remarks, DateTime now)
    {
        if (!Transitions[Status].Contains(next))
            throw new DomainRuleException($"An application cannot move from {Status} to {next}.");
        if (next == ApplicationStatus.KycVerified && !IsKycComplete)
            throw new DomainRuleException("Every required KYC document must be verified first.");
        if (next == ApplicationStatus.Rejected && string.IsNullOrWhiteSpace(remarks))
            throw new DomainRuleException("Remarks are required when rejecting an application.");

        return Record(Status, next, actorId, actorName, remarks?.Trim(), now);
    }

    /// <summary>The customer takes the application back. Staff cannot do this for them.</summary>
    public StatusChange Withdraw(Guid actorId, string actorName, string? reason, DateTime now)
    {
        if (!CanWithdraw)
            throw new DomainRuleException($"An application that is {Status} cannot be withdrawn.");
        var remarks = string.IsNullOrWhiteSpace(reason) ? "Withdrawn by the customer" : reason.Trim();
        return Record(Status, ApplicationStatus.Withdrawn, actorId, actorName, remarks, now);
    }

    /// <summary>Adds a document, replacing an earlier one of the same type. Returns the replaced document.</summary>
    public KycDocument? AttachDocument(KycDocument document, DateTime now)
    {
        if (!AcceptsDocuments)
            throw new DomainRuleException($"Documents cannot be uploaded while the application is {Status}.");

        var existing = _documents.SingleOrDefault(d => d.Type == document.Type);
        if (existing is { Status: VerificationStatus.Verified })
            throw new DomainRuleException("This document has already been verified.");

        if (existing is not null) _documents.Remove(existing);
        _documents.Add(document);
        Touch(now);
        return existing;
    }

    public KycDocument ReviewDocument(Guid documentId, bool approve, string? reason, Guid actorId, DateTime now)
    {
        if (Status != ApplicationStatus.UnderReview)
            throw new DomainRuleException("Documents can only be reviewed while the application is UnderReview.");

        var document = _documents.SingleOrDefault(d => d.Id == documentId)
            ?? throw new DomainRuleException("The document does not belong to this application.");
        document.Review(approve, reason, actorId, now);
        Touch(now);
        return document;
    }

    private StatusChange Record(
        ApplicationStatus? from, ApplicationStatus to, Guid actorId, string actorName, string? remarks, DateTime now)
    {
        var change = new StatusChange
        {
            ApplicationId = Id,
            FromStatus = from,
            ToStatus = to,
            ChangedByUserId = actorId,
            ChangedByName = actorName,
            Remarks = remarks,
            ChangedAt = now
        };
        _history.Add(change);
        Status = to;
        Touch(now);
        return change;
    }

    private void Touch(DateTime now)
    {
        UpdatedAt = now;
        Version = Guid.NewGuid();
    }
}
