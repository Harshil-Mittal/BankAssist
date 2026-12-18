using BankAssist.Domain.Common;

namespace BankAssist.Domain.Entities;

/// <summary>A record of who did what and when. Written in the same transaction as the change, and never edited.</summary>
public class AuditEntry : Entity
{
    public DateTime At { get; init; }
    /// <summary>Null when nobody was signed in, such as a failed sign-in for an unknown email.</summary>
    public Guid? ActorId { get; init; }
    public required string ActorName { get; init; }
    /// <summary>A stable code such as "application.status_changed", used for filtering.</summary>
    public required string Action { get; init; }
    public string? EntityType { get; init; }
    public Guid? EntityId { get; init; }
    public required string Summary { get; init; }
    public string? IpAddress { get; init; }
}
