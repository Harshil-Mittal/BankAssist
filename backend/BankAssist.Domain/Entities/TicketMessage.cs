using BankAssist.Domain.Common;

namespace BankAssist.Domain.Entities;

public class TicketMessage : Entity
{
    public Guid TicketId { get; init; }
    public Guid AuthorUserId { get; init; }
    public required string AuthorName { get; init; }
    public bool IsFromAgent { get; init; }
    public required string Body { get; init; }
    public DateTime CreatedAt { get; init; }
}
