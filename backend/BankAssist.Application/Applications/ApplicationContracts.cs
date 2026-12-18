using BankAssist.Application.Common;
using BankAssist.Application.Kyc;
using BankAssist.Domain.Enums;
using FluentValidation;

namespace BankAssist.Application.Applications;

public sealed record CreateApplicationRequest(
    Guid ProductId, decimal? RequestedAmount, int? TenureMonths, decimal AnnualIncome,
    EmploymentType EmploymentType, string? Purpose);

public sealed record ChangeStatusRequest(ApplicationStatus Status, string? Remarks);

public sealed record WithdrawApplicationRequest(string? Reason);

public sealed record ApplicationQuery : PageQuery
{
    public ApplicationStatus? Status { get; init; }
    public ProductType? ProductType { get; init; }
    /// <summary>Matches the reference or the customer's name.</summary>
    public string? Search { get; init; }
}

public sealed record ApplicationListItemDto(
    Guid Id, string Reference, string CustomerName, string ProductName, ProductType ProductType,
    ApplicationStatus Status, decimal? RequestedAmount, DateTime CreatedAt, DateTime UpdatedAt);

public sealed record StatusChangeDto(
    ApplicationStatus? FromStatus, ApplicationStatus ToStatus, string ChangedBy, string? Remarks, DateTime ChangedAt);

/// <summary>Applicant details shown to staff while they review an application.</summary>
public sealed record ApplicantDto(
    Guid Id, string FullName, string Email, string? Phone, DateOnly? DateOfBirth,
    string? AddressLine, string? City, string? State, string? PostalCode, string? PanMasked);

public sealed record ApplicationDetailDto(
    Guid Id, string Reference, Guid ProductId, string ProductName, ProductType ProductType, ApplicationStatus Status,
    decimal? RequestedAmount, int? TenureMonths, decimal AnnualIncome, EmploymentType EmploymentType, string? Purpose,
    DateTime CreatedAt, DateTime UpdatedAt, bool AcceptsDocuments, bool CanWithdraw,
    IReadOnlyList<KycDocumentType> MissingDocuments,
    IReadOnlyList<ApplicationStatus> AllowedTransitions,
    IReadOnlyList<KycDocumentDto> Documents,
    IReadOnlyList<StatusChangeDto> History,
    ApplicantDto? Applicant);

public sealed class CreateApplicationRequestValidator : AbstractValidator<CreateApplicationRequest>
{
    public CreateApplicationRequestValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.RequestedAmount).GreaterThan(0).LessThanOrEqualTo(1_000_000_000);
        RuleFor(x => x.TenureMonths).InclusiveBetween(1, 360);
        RuleFor(x => x.AnnualIncome).InclusiveBetween(0, 10_000_000_000);
        RuleFor(x => x.EmploymentType).IsInEnum();
        RuleFor(x => x.Purpose).MaximumLength(300);
    }
}

public sealed class ChangeStatusRequestValidator : AbstractValidator<ChangeStatusRequest>
{
    public ChangeStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Remarks).MaximumLength(500);
        RuleFor(x => x.Remarks).NotEmpty().When(x => x.Status == ApplicationStatus.Rejected)
            .WithMessage("Remarks are required when rejecting an application.");
    }
}

public sealed class ApplicationQueryValidator : PageQueryValidator<ApplicationQuery>
{
    public ApplicationQueryValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.ProductType).IsInEnum();
        RuleFor(x => x.Search).MaximumLength(100);
    }
}

public sealed class WithdrawApplicationRequestValidator : AbstractValidator<WithdrawApplicationRequest>
{
    public WithdrawApplicationRequestValidator() => RuleFor(x => x.Reason).MaximumLength(500);
}
