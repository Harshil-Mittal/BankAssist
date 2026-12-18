using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;

namespace BankAssist.Application.Audit;

public static class AuditActions
{
    public const string Registered = "auth.registered";
    public const string SignedIn = "auth.signed_in";
    public const string SignInFailed = "auth.sign_in_failed";
    public const string PasswordResetRequested = "auth.password_reset_requested";
    public const string PasswordReset = "auth.password_reset";
    public const string PasswordChanged = "auth.password_changed";
    public const string TwoFactorEnabled = "auth.two_factor_enabled";
    public const string TwoFactorDisabled = "auth.two_factor_disabled";
    public const string StaffCreated = "user.staff_created";
    public const string UserActivated = "user.activated";
    public const string UserDeactivated = "user.deactivated";
    public const string ApplicationSubmitted = "application.submitted";
    public const string ApplicationStatusChanged = "application.status_changed";
    public const string ApplicationWithdrawn = "application.withdrawn";
    public const string ApplicationAssessed = "application.ai_assessed";
    public const string DocumentUploaded = "document.uploaded";
    public const string DocumentViewed = "document.viewed";
    public const string DocumentReviewed = "document.reviewed";
    public const string TicketCreated = "ticket.created";
    public const string TicketUpdated = "ticket.updated";
    public const string TicketRated = "ticket.rated";
    public const string ProductCreated = "product.created";
    public const string ProductUpdated = "product.updated";
    public const string ProductDeleted = "product.deleted";
    public const string DataExported = "data.exported";
    public const string AiProviderChanged = "settings.ai_provider_changed";
    public const string DemoSignInChanged = "settings.demo_sign_in_changed";

    public static readonly IReadOnlyList<string> All =
    [
        Registered, SignedIn, SignInFailed, PasswordResetRequested, PasswordReset, PasswordChanged,
        TwoFactorEnabled, TwoFactorDisabled, StaffCreated, UserActivated, UserDeactivated,
        ApplicationSubmitted, ApplicationStatusChanged, ApplicationWithdrawn, ApplicationAssessed, DocumentUploaded, DocumentViewed, DocumentReviewed,
        TicketCreated, TicketUpdated, TicketRated, ProductCreated, ProductUpdated, ProductDeleted, DataExported, AiProviderChanged, DemoSignInChanged
    ];
}

/// <summary>
/// Adds audit entries to the current unit of work, so an entry is saved together with the change it
/// describes. The caller saves.
/// </summary>
public sealed class AuditLog(IAppDbContext db, ICurrentUser user, TimeProvider time)
{
    /// <summary>Records an action by the signed-in user.</summary>
    public void Record(string action, string summary, string? entityType = null, Guid? entityId = null) =>
        Add(user.IsAuthenticated ? user.Id : null, user.IsAuthenticated ? user.Name : "Anonymous",
            action, summary, entityType, entityId);

    /// <summary>Records an action by someone who is not signed in yet, such as a sign-in or a password reset.</summary>
    public void RecordFor(Guid? actorId, string actorName, string action, string summary, string? entityType = null, Guid? entityId = null) =>
        Add(actorId, actorName, action, summary, entityType, entityId);

    private void Add(Guid? actorId, string actorName, string action, string summary, string? entityType, Guid? entityId) =>
        db.AuditEntries.Add(new AuditEntry
        {
            At = time.UtcNow(),
            ActorId = actorId,
            ActorName = Truncate(actorName, 100),
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Summary = Truncate(summary, 500),
            IpAddress = user.IpAddress
        });

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
