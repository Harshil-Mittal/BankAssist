using BankAssist.Domain.Common;
using BankAssist.Domain.Enums;

namespace BankAssist.Domain.Entities;

/// <summary>Which notifications a user also wants by email. A user without a row gets every email.</summary>
public class NotificationPreference : Entity
{
    public Guid UserId { get; init; }
    public bool EmailApplications { get; set; } = true;
    public bool EmailDocuments { get; set; } = true;
    public bool EmailTickets { get; set; } = true;
    public DateTime UpdatedAt { get; set; }

    public bool WantsEmail(NotificationTopic topic) => topic switch
    {
        NotificationTopic.Applications => EmailApplications,
        NotificationTopic.Documents => EmailDocuments,
        NotificationTopic.Tickets => EmailTickets,
        _ => true
    };
}
