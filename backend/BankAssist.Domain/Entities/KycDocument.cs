using BankAssist.Domain.Common;
using BankAssist.Domain.Enums;

namespace BankAssist.Domain.Entities;

public class KycDocument : Entity
{
    public Guid ApplicationId { get; init; }
    public KycDocumentType Type { get; init; }
    public required string StorageKey { get; init; }
    public required string OriginalFileName { get; init; }
    public required string ContentType { get; init; }
    public long SizeBytes { get; init; }
    public DateTime UploadedAt { get; init; }

    public VerificationStatus Status { get; private set; } = VerificationStatus.Pending;
    public string? RejectionReason { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public DateTime? ReviewedAt { get; private set; }

    internal void Review(bool approve, string? reason, Guid actorId, DateTime now)
    {
        if (Status != VerificationStatus.Pending)
            throw new DomainRuleException($"This document is already {Status}.");
        if (!approve && string.IsNullOrWhiteSpace(reason))
            throw new DomainRuleException("A reason is required when rejecting a document.");

        Status = approve ? VerificationStatus.Verified : VerificationStatus.Rejected;
        RejectionReason = approve ? null : reason!.Trim();
        ReviewedByUserId = actorId;
        ReviewedAt = now;
    }
}
