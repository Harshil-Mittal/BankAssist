namespace BankAssist.Application.Abstractions;

/// <summary>The authenticated caller, read from the validated access token.</summary>
public interface ICurrentUser
{
    Guid Id { get; }
    string Name { get; }
    /// <summary>True for agents and admins.</summary>
    bool IsStaff { get; }
    bool IsAuthenticated { get; }
    /// <summary>The caller's IP address, when known.</summary>
    string? IpAddress { get; }
}
