using BankAssist.Application.Common;
using Microsoft.AspNetCore.Identity;

namespace BankAssist.Infrastructure.Identity;

internal static class IdentityErrors
{
    public static void ThrowIfFailed(IdentityResult result)
    {
        if (result.Succeeded) return;
        if (result.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail"))
            throw new ConflictException("An account with this email already exists.");

        throw new InvalidInputException(result.Errors
            .GroupBy(e => e.Code.StartsWith("Password", StringComparison.Ordinal) ? "password" : "email")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
    }
}
