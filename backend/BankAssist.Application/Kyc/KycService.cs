using BankAssist.Application.Abstractions;
using BankAssist.Application.Applications;
using BankAssist.Application.Audit;
using BankAssist.Application.Common;
using BankAssist.Application.Notifications;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace BankAssist.Application.Kyc;

public sealed class KycService(
    IAppDbContext db, ICurrentUser user, IFileStorage storage, NotificationPublisher notifications,
    AuditLog audit, TimeProvider time, ILogger<KycService> logger)
{
    public const long MaxFileSize = 5 * 1024 * 1024;
    private static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(5);

    public async Task<IReadOnlyList<KycDocumentDto>> ListAsync(Guid applicationId, CancellationToken ct)
    {
        var application = await db.Applications.FindVisibleAsync(applicationId, user, ct);
        return [.. application.Documents.OrderBy(d => d.Type).Select(KycDocumentDto.From)];
    }

    public async Task<KycDocumentDto> UploadAsync(Guid applicationId, KycUpload upload, CancellationToken ct)
    {
        var application = await db.Applications.FindVisibleAsync(applicationId, user, ct);
        var fileType = await ValidateAsync(upload, ct);

        var now = time.UtcNow();
        var document = new KycDocument
        {
            ApplicationId = application.Id,
            Type = upload.Type,
            // The key never contains anything the user typed.
            StorageKey = $"kyc/{application.CustomerId}/{application.Id}/{Guid.NewGuid():N}{fileType.Extension}",
            OriginalFileName = CleanFileName(upload.FileName),
            ContentType = fileType.ContentType,
            SizeBytes = upload.Length,
            UploadedAt = now
        };
        var replaced = application.AttachDocument(document, now);
        audit.Record(AuditActions.DocumentUploaded, $"Uploaded {Label(document.Type)} for {application.Reference}", "Application", application.Id);

        await storage.SaveAsync(document.StorageKey, upload.Content, document.ContentType, ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            await TryDeleteAsync(document.StorageKey);
            throw;
        }

        // Only remove the old file once nothing in the database points to it.
        if (replaced is not null) await TryDeleteAsync(replaced.StorageKey);
        return KycDocumentDto.From(document);
    }

    public async Task<DownloadLinkDto> CreateDownloadLinkAsync(Guid applicationId, Guid documentId, CancellationToken ct)
    {
        var application = await db.Applications.FindVisibleAsync(applicationId, user, ct);
        var document = application.Documents.SingleOrDefault(d => d.Id == documentId)
            ?? throw new NotFoundException("Document");

        var url = await storage.CreateDownloadUrlAsync(document.StorageKey, document.OriginalFileName, document.ContentType, LinkLifetime);
        logger.LogInformation("User {UserId} opened KYC document {DocumentId}", user.Id, document.Id);
        // Who looked at identity documents matters in a bank, so a view is recorded too.
        audit.Record(AuditActions.DocumentViewed, $"Opened the {Label(document.Type)} of {application.Reference}", "Application", application.Id);
        await db.SaveChangesAsync(ct);
        return new DownloadLinkDto(url, time.UtcNow().Add(LinkLifetime));
    }

    public async Task<KycDocumentDto> ReviewAsync(Guid applicationId, Guid documentId, ReviewDocumentRequest request, CancellationToken ct)
    {
        var application = await db.Applications.FindVisibleAsync(applicationId, user, ct);
        if (application.Documents.All(d => d.Id != documentId)) throw new NotFoundException("Document");

        var document = application.ReviewDocument(documentId, request.Approve, request.Reason, user.Id, time.UtcNow());
        if (!request.Approve)
        {
            await notifications.InAppAndEmailAsync(application.Customer, NotificationTopic.Documents, "Document needs attention",
                $"We could not accept the {Label(document.Type)} for application {application.Reference}. " +
                $"Reason: {document.RejectionReason} Please upload it again.",
                ApplicationService.LinkTo(application), ct);
        }
        audit.Record(AuditActions.DocumentReviewed,
            $"{(request.Approve ? "Verified" : "Rejected")} the {Label(document.Type)} of {application.Reference}" +
            (request.Approve ? "" : $": {document.RejectionReason}"), "Application", application.Id);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("User {UserId} marked KYC document {DocumentId} as {Status}", user.Id, document.Id, document.Status);
        return KycDocumentDto.From(document);
    }

    public static string Label(KycDocumentType type) => type switch
    {
        KycDocumentType.Pan => "PAN card",
        KycDocumentType.Aadhaar => "Aadhaar card",
        _ => "address proof"
    };

    private static async Task<DetectedFileType> ValidateAsync(KycUpload upload, CancellationToken ct)
    {
        if (!Enum.IsDefined(upload.Type)) throw new InvalidInputException("type", "Unknown document type.");
        if (upload.Length == 0) throw new InvalidInputException("file", "The file is empty.");
        if (upload.Length > MaxFileSize) throw new InvalidInputException("file", "The file must be 5 MB or smaller.");

        var header = new byte[FileSignature.HeaderLength];
        var read = await upload.Content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        upload.Content.Position = 0;

        var type = FileSignature.Detect(header.AsSpan(0, read))
            ?? throw new InvalidInputException("file", "Only PDF, JPG and PNG files are accepted.");
        if (!FileSignature.ExtensionMatches(type, upload.FileName))
            throw new InvalidInputException("file", "The file extension does not match its content.");
        return type;
    }

    private static string CleanFileName(string fileName)
    {
        var name = new string([.. Path.GetFileName(fileName.Replace('\\', '/')).Where(c => !char.IsControl(c) && c != '"')]);
        return name.Length <= 150 ? name : name[^150..];
    }

    private async Task TryDeleteAsync(string key)
    {
        try
        {
            await storage.DeleteAsync(key, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // The user's request already has its outcome. A leftover private file is only worth a warning.
            logger.LogWarning(ex, "Could not delete stored file {Key}", key);
        }
    }
}
