using BankAssist.Domain.Common;
using BankAssist.Domain.Enums;

namespace BankAssist.Domain.Entities;

/// <summary>Append-only audit record: who changed an application, when and why.</summary>
public class StatusChange : Entity
{
    public Guid ApplicationId { get; init; }
    public ApplicationStatus? FromStatus { get; init; }
    public ApplicationStatus ToStatus { get; init; }
    public Guid ChangedByUserId { get; init; }
    public required string ChangedByName { get; init; }
    public string? Remarks { get; init; }
    public DateTime ChangedAt { get; init; }
}
