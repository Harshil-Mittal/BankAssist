using BankAssist.Application.Common;
using FluentValidation;

namespace BankAssist.Application.Profile;

public sealed record ProfileDto(
    Guid Id, string FullName, string Email, DateOnly? DateOfBirth, string? Phone, string? AddressLine,
    string? City, string? State, string? PostalCode, string? PanMasked, bool IsComplete);

/// <param name="Pan">Full PAN. Only needed the first time or to change it; only the masked form is stored.</param>
public sealed record UpdateProfileRequest(
    string FullName, DateOnly DateOfBirth, string Phone, string AddressLine,
    string City, string State, string PostalCode, string? Pan);

public sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator(TimeProvider time)
    {
        RuleFor(x => x.FullName).PersonName();
        RuleFor(x => x.DateOfBirth)
            .Must(dob => dob <= DateOnly.FromDateTime(time.UtcNow()).AddYears(-18))
            .WithMessage("You must be at least 18 years old.")
            .Must(dob => dob.Year >= 1900).WithMessage("Enter a valid date of birth.");
        RuleFor(x => x.Phone).NotEmpty().Matches(@"^(\+91)?[6-9]\d{9}$")
            .WithMessage("Enter a valid 10-digit Indian mobile number.");
        RuleFor(x => x.AddressLine).NotEmpty().MaximumLength(200);
        RuleFor(x => x.City).NotEmpty().MaximumLength(80);
        RuleFor(x => x.State).NotEmpty().MaximumLength(80);
        RuleFor(x => x.PostalCode).NotEmpty().Matches(@"^[1-9]\d{5}$").WithMessage("Enter a valid 6-digit PIN code.");
        RuleFor(x => x.Pan).Matches(@"^[A-Za-z]{5}\d{4}[A-Za-z]$")
            .When(x => !string.IsNullOrEmpty(x.Pan))
            .WithMessage("Enter a valid PAN, for example ABCDE1234F.");
    }
}
