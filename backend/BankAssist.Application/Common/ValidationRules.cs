using FluentValidation;

namespace BankAssist.Application.Common;

public static class ValidationRules
{
    public static IRuleBuilderOptions<T, string> PersonName<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty().Length(2, 100)
        .Matches(@"^[\p{L}\p{M}][\p{L}\p{M} .'\-]*$")
        .WithMessage("Use letters, spaces, dots, apostrophes and hyphens only.");
}
