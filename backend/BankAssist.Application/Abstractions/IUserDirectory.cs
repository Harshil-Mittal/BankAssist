namespace BankAssist.Application.Abstractions;

public sealed record UserContact(string Email, string FullName);

/// <summary>Contact details of any signed-up user, including staff, who have no customer profile.</summary>
public interface IUserDirectory
{
    /// <summary>Null when the user does not exist or is deactivated.</summary>
    Task<UserContact?> FindActiveAsync(Guid userId, CancellationToken ct);
}
