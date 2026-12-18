using System.Text.Json;
using System.Text.Json.Serialization;
using BankAssist.Application.Abstractions;
using BankAssist.Domain.Common;
using BankAssist.Domain.Entities;
using BankAssist.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace BankAssist.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IAppDbContext, IDataProtectionKeyContext
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductApplication> Applications => Set<ProductApplication>();
    public DbSet<KycDocument> KycDocuments => Set<KycDocument>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<OutboxEmail> OutboxEmails => Set<OutboxEmail>();
    public DbSet<SupportTicket> Tickets => Set<SupportTicket>();
    public DbSet<AiInsight> AiInsights => Set<AiInsight>();
    public DbSet<ApplicationAssessment> ApplicationAssessments => Set<ApplicationAssessment>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    /// <summary>Keys for password reset links, kept here so that links survive a restart or a new server.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // Readable values in the database, and reordering an enum cannot corrupt data.
        configuration.Properties<Enum>().HaveConversion<string>().HaveMaxLength(30);
        configuration.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>().Property(u => u.FullName).HasMaxLength(100);

        builder.Entity<Customer>(e =>
        {
            e.HasIndex(c => c.UserId).IsUnique();
            e.HasOne<AppUser>().WithOne().HasForeignKey<Customer>(c => c.UserId).OnDelete(DeleteBehavior.Restrict);
            e.Property(c => c.FullName).HasMaxLength(100);
            e.Property(c => c.Email).HasMaxLength(256);
            e.Property(c => c.Phone).HasMaxLength(15);
            e.Property(c => c.AddressLine).HasMaxLength(200);
            e.Property(c => c.City).HasMaxLength(80);
            e.Property(c => c.State).HasMaxLength(80);
            e.Property(c => c.PostalCode).HasMaxLength(6);
            e.Property(c => c.PanMasked).HasMaxLength(10);
        });

        builder.Entity<Product>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(100);
            e.Property(p => p.Description).HasMaxLength(1000);
            e.Property(p => p.Eligibility).HasMaxLength(500);
        });

        builder.Entity<ProductApplication>(e =>
        {
            e.ToTable("Applications");
            e.Property(a => a.Reference).HasMaxLength(30);
            e.Property(a => a.Purpose).HasMaxLength(300);
            e.Property(a => a.Version).IsConcurrencyToken();
            e.HasIndex(a => a.Reference).IsUnique();
            e.HasIndex(a => new { a.Status, a.CreatedAt });
            e.HasIndex(a => new { a.CustomerId, a.ProductId }).IsUnique()
                .HasFilter("\"Status\" IN ('Submitted', 'UnderReview', 'KycVerified')");
            e.HasOne(a => a.Customer).WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Product).WithMany().HasForeignKey(a => a.ProductId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(a => a.History).WithOne().HasForeignKey(h => h.ApplicationId);
            e.HasMany(a => a.Documents).WithOne().HasForeignKey(d => d.ApplicationId);
        });

        builder.Entity<StatusChange>(e =>
        {
            e.Property(h => h.ChangedByName).HasMaxLength(100);
            e.Property(h => h.Remarks).HasMaxLength(500);
        });

        builder.Entity<KycDocument>(e =>
        {
            e.HasIndex(d => new { d.ApplicationId, d.Type }).IsUnique();
            e.Property(d => d.StorageKey).HasMaxLength(300);
            e.Property(d => d.OriginalFileName).HasMaxLength(150);
            e.Property(d => d.ContentType).HasMaxLength(100);
            e.Property(d => d.RejectionReason).HasMaxLength(300);
        });

        builder.Entity<Notification>(e =>
        {
            e.HasIndex(n => new { n.UserId, n.CreatedAt });
            e.Property(n => n.Title).HasMaxLength(150);
            e.Property(n => n.Message).HasMaxLength(1500);
            e.Property(n => n.Link).HasMaxLength(200);
        });

        builder.Entity<OutboxEmail>(e =>
        {
            e.HasIndex(m => new { m.Status, m.NextAttemptAt });
            e.Property(m => m.ToAddress).HasMaxLength(256);
            e.Property(m => m.Subject).HasMaxLength(200);
            e.Property(m => m.LastError).HasMaxLength(500);
        });

        builder.Entity<SupportTicket>(e =>
        {
            e.ToTable("Tickets");
            e.HasIndex(t => t.Reference).IsUnique();
            e.HasIndex(t => new { t.Status, t.UpdatedAt });
            e.Property(t => t.Reference).HasMaxLength(30);
            e.Property(t => t.Subject).HasMaxLength(150);
            e.Property(t => t.Description).HasMaxLength(4000);
            e.Property(t => t.AssignedAgentName).HasMaxLength(100);
            e.Property(t => t.RatingComment).HasMaxLength(1000);
            e.HasOne(t => t.Customer).WithMany().HasForeignKey(t => t.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(t => t.Application).WithMany().HasForeignKey(t => t.ApplicationId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(t => t.Messages).WithOne().HasForeignKey(m => m.TicketId);
            e.HasMany(t => t.Insights).WithOne().HasForeignKey(i => i.TicketId);
        });

        builder.Entity<TicketMessage>(e =>
        {
            e.Property(m => m.AuthorName).HasMaxLength(100);
            e.Property(m => m.Body).HasMaxLength(4000);
        });

        builder.Entity<AppSetting>(e =>
        {
            e.HasKey(s => s.Key);
            e.Property(s => s.Key).HasMaxLength(100);
            e.Property(s => s.Value).HasMaxLength(500);
            e.Property(s => s.UpdatedByName).HasMaxLength(200);
        });

        builder.Entity<ApplicationAssessment>(e =>
        {
            e.HasOne<ProductApplication>().WithMany().HasForeignKey(a => a.ApplicationId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(a => new { a.ApplicationId, a.CreatedAt });
            e.Property(a => a.Summary).HasMaxLength(2000);
            e.Property(a => a.Reasoning).HasMaxLength(2000);
            e.Property(a => a.ModelId).HasMaxLength(200);
            e.Property(a => a.Signals).HasColumnType("jsonb").HasConversion(
                signals => JsonSerializer.Serialize(signals, JsonOptions),
                json => JsonSerializer.Deserialize<List<RiskSignal>>(json, JsonOptions) ?? new(),
                // Assessments are written once and never edited, so comparing by reference is enough.
                ValueComparer.CreateDefault<List<RiskSignal>>(favorStructuralComparisons: false));
        });

        builder.Entity<AiInsight>(e =>
        {
            e.Property(i => i.ModelId).HasMaxLength(200);
            e.Property(i => i.NextActions).HasColumnType("jsonb").HasConversion(
                actions => JsonSerializer.Serialize(actions, JsonOptions),
                json => JsonSerializer.Deserialize<List<NextBestAction>>(json, JsonOptions) ?? new(),
                // Insights are written once and never edited, so comparing by reference is enough.
                ValueComparer.CreateDefault<List<NextBestAction>>(favorStructuralComparisons: false));
        });

        builder.Entity<RefreshToken>(e =>
        {
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => t.FamilyId);
            e.Property(t => t.TokenHash).HasMaxLength(64);
            e.Property(t => t.RevokedAt).IsConcurrencyToken();
            e.HasOne<AppUser>().WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AuditEntry>(e =>
        {
            e.ToTable("AuditLog");
            e.HasIndex(a => a.At);
            e.HasIndex(a => new { a.Action, a.At });
            e.HasIndex(a => new { a.EntityType, a.EntityId });
            e.Property(a => a.ActorName).HasMaxLength(100);
            e.Property(a => a.Action).HasMaxLength(50);
            e.Property(a => a.EntityType).HasMaxLength(30);
            e.Property(a => a.Summary).HasMaxLength(500);
            e.Property(a => a.IpAddress).HasMaxLength(45);
        });

        builder.Entity<NotificationPreference>(e =>
        {
            e.HasIndex(p => p.UserId).IsUnique();
            e.HasOne<AppUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // Ids are assigned in the entities. Without this, EF would take a new child of a tracked
        // parent for an existing row and issue an UPDATE instead of an INSERT.
        foreach (var type in builder.Model.GetEntityTypes().Where(t => typeof(Entity).IsAssignableFrom(t.ClrType)))
            builder.Entity(type.ClrType).Property(nameof(Entity.Id)).ValueGeneratedNever();
    }
}
