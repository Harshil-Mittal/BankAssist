using BankAssist.Domain.Common;
using BankAssist.Domain.Enums;

namespace BankAssist.Domain.Entities;

/// <summary>
/// An email saved in the same transaction as the change that caused it and delivered later by a
/// background worker, so a mail outage can neither lose the email nor fail the business operation.
/// </summary>
public class OutboxEmail : Entity
{
    public const int MaxAttempts = 5;

    public required string ToAddress { get; init; }
    public required string Subject { get; init; }
    public required string Body { get; init; }
    public EmailStatus Status { get; private set; } = EmailStatus.Pending;
    public int Attempts { get; private set; }
    public DateTime NextAttemptAt { get; private set; }
    public string? LastError { get; private set; }
    public DateTime CreatedAt { get; init; }
    public DateTime? SentAt { get; private set; }

    public void MarkSent(DateTime now)
    {
        Attempts++;
        Status = EmailStatus.Sent;
        SentAt = now;
        LastError = null;
    }

    public void MarkFailed(string error, DateTime now)
    {
        Attempts++;
        LastError = error.Length > 500 ? error[..500] : error;
        if (Attempts >= MaxAttempts) Status = EmailStatus.Failed;
        else NextAttemptAt = now.AddMinutes(Math.Pow(2, Attempts));
    }
}
