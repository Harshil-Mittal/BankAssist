namespace BankAssist.Domain.Common;

public abstract class Entity
{
    // Version 7 GUIDs are time-ordered, so they index well in PostgreSQL.
    public Guid Id { get; init; } = Guid.CreateVersion7();
}
