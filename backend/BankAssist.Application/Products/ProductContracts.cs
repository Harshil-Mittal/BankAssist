using BankAssist.Domain.Enums;
using FluentValidation;

namespace BankAssist.Application.Products;

public sealed record ProductDto(
    Guid Id, string Name, ProductType Type, string Description, string Eligibility,
    decimal InterestRate, decimal? MinAmount, decimal? MaxAmount, bool IsActive);

public sealed record SaveProductRequest(
    string Name, ProductType Type, string Description, string Eligibility,
    decimal InterestRate, decimal? MinAmount, decimal? MaxAmount, bool IsActive);

public sealed class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public SaveProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Eligibility).NotEmpty().MaximumLength(500);
        RuleFor(x => x.InterestRate).InclusiveBetween(0, 60);
        RuleFor(x => x.MinAmount).GreaterThanOrEqualTo(0).LessThanOrEqualTo(1_000_000_000);
        RuleFor(x => x.MaxAmount).GreaterThan(0).LessThanOrEqualTo(1_000_000_000);
        RuleFor(x => x.MaxAmount).GreaterThanOrEqualTo(x => x.MinAmount)
            .When(x => x.MinAmount is not null && x.MaxAmount is not null);
    }
}
