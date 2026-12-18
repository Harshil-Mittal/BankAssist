using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;
using FluentValidation;

namespace BankAssist.Application.Kyc;

public sealed record KycDocumentDto(
    Guid Id, KycDocumentType Type, string FileName, string ContentType, long SizeBytes,
    VerificationStatus Status, string? RejectionReason, DateTime UploadedAt, DateTime? ReviewedAt)
{
    public static KycDocumentDto From(KycDocument d) => new(
        d.Id, d.Type, d.OriginalFileName, d.ContentType, d.SizeBytes, d.Status, d.RejectionReason, d.UploadedAt, d.ReviewedAt);
}

/// <param name="Content">A seekable stream positioned at the start.</param>
public sealed record KycUpload(KycDocumentType Type, string FileName, long Length, Stream Content);

public sealed record ReviewDocumentRequest(bool Approve, string? Reason);
public sealed record DownloadLinkDto(string Url, DateTime ExpiresAt);

public sealed class ReviewDocumentRequestValidator : AbstractValidator<ReviewDocumentRequest>
{
    public ReviewDocumentRequestValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(300);
        RuleFor(x => x.Reason).NotEmpty().When(x => !x.Approve)
            .WithMessage("A reason is required when rejecting a document.");
    }
}
