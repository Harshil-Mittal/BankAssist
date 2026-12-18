using BankAssist.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<Customer> Customers { get; }
    DbSet<Product> Products { get; }
    DbSet<ProductApplication> Applications { get; }
    DbSet<KycDocument> KycDocuments { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<OutboxEmail> OutboxEmails { get; }
    DbSet<SupportTicket> Tickets { get; }
    DbSet<AiInsight> AiInsights { get; }
    DbSet<ApplicationAssessment> ApplicationAssessments { get; }
    DbSet<AppSetting> AppSettings { get; }
    DbSet<AuditEntry> AuditEntries { get; }
    DbSet<NotificationPreference> NotificationPreferences { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
