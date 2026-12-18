using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;
using Microsoft.EntityFrameworkCore;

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

    public Task InAppAndEmailAsync(Customer customer, NotificationTopic topic, string title, string message, string? link, CancellationToken ct) =>
        InAppAndEmailAsync(customer.UserId, new UserContact(customer.Email, customer.FullName), topic, title, message, link, ct);

    /// <summary>Always notifies in the app. The email is skipped if the user turned off email for this topic.</summary>
    public async Task InAppAndEmailAsync(
        Guid userId, UserContact contact, NotificationTopic topic, string title, string message, string? link, CancellationToken ct)
    {
        InApp(userId, title, message, link);
        var preference = await db.NotificationPreferences.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == userId, ct);
        if (preference is null || preference.WantsEmail(topic))
            Email(contact, title, $"{message}\n\nSign in to BankAssist to see the details.");
    }

    /// <summary>
    /// An email that is always sent, whatever the preferences, such as a password reset link or a sign-in code.
    /// </summary>
    public void Email(UserContact contact, string title, string message) =>
        db.OutboxEmails.Add(new OutboxEmail
        {
            ToAddress = contact.Email,
            Subject = $"BankAssist: {title}",
            Body = $"""
                Dear {contact.FullName},

                {message}

                We will never ask for your password or a sign-in code by email or phone.

                Regards,
                BankAssist
                """,
            CreatedAt = time.UtcNow()
        });
}
