using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;

namespace BankAssist.Application.Notifications;

/// <summary>
/// Adds notifications to the current unit of work. The caller saves, so the notification, the queued
/// email and the change they describe are committed together or not at all.
/// </summary>
public sealed class NotificationPublisher(IAppDbContext db, TimeProvider time)
{
    public void InApp(Guid userId, string title, string message, string? link) =>
        db.Notifications.Add(new Notification
        {
            UserId = userId, Title = title, Message = message, Link = link, CreatedAt = time.UtcNow()
        });

    public void InAppAndEmail(Customer customer, string title, string message, string? link) =>
        InAppAndEmail(customer.UserId, new UserContact(customer.Email, customer.FullName), title, message, link);

    public void InAppAndEmail(Guid userId, UserContact contact, string title, string message, string? link)
    {
        InApp(userId, title, message, link);
        db.OutboxEmails.Add(new OutboxEmail
        {
            ToAddress = contact.Email,
            Subject = $"BankAssist: {title}",
            Body = $"""
                Dear {contact.FullName},

                {message}

                Sign in to BankAssist to see the details. We will never ask for your password or OTP by email.

                Regards,
                BankAssist
                """,
            CreatedAt = time.UtcNow()
        });
    }
}
