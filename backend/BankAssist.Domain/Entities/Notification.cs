using BankAssist.Domain.Common;

namespace BankAssist.Domain.Entities;

public class Notification : Entity
{
    public Guid UserId { get; init; }
    public required string Title { get; init; }
    public required string Message { get; init; }
    /// <summary>Front-end route to open, e.g. /app/applications/{id}.</summary>
    public string? Link { get; init; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; init; }
}
