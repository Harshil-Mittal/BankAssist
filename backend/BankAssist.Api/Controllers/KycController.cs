using BankAssist.Api.Infrastructure;
using BankAssist.Application.Common;
using BankAssist.Application.Kyc;
using BankAssist.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize]
[Route("api/v1/applications/{applicationId:guid}/documents")]
public sealed class KycController(KycService kyc) : ControllerBase
{
    // The file limit plus room for the multipart wrapping, so that the service can give the clear "5 MB" message.
    private const long MaxRequestSize = KycService.MaxFileSize + 512 * 1024;

    [HttpGet]
    public Task<IReadOnlyList<KycDocumentDto>> List(Guid applicationId, CancellationToken ct) => kyc.ListAsync(applicationId, ct);

    /// <summary>Uploads a PDF, JPG or PNG of up to 5 MB. Replaces an earlier document of the same type unless that is verified.</summary>
    [HttpPost, Authorize(Policies.Customer), RequestSizeLimit(MaxRequestSize), RequestFormLimits(MultipartBodyLengthLimit = MaxRequestSize)]
    public async Task<KycDocumentDto> Upload(
        Guid applicationId, [FromForm] KycDocumentType? type, IFormFile? file, CancellationToken ct)
    {
        if (type is null) throw new InvalidInputException("type", "Choose the document type.");
        if (file is null) throw new InvalidInputException("file", "Choose a file.");
        await using var stream = file.OpenReadStream();
        return await kyc.UploadAsync(applicationId, new KycUpload(type.Value, file.FileName, file.Length, stream), ct);
    }

    /// <summary>Returns a link to the file that works for five minutes.</summary>
    [HttpGet("{documentId:guid}/download-link")]
    public Task<DownloadLinkDto> DownloadLink(Guid applicationId, Guid documentId, CancellationToken ct) =>
        kyc.CreateDownloadLinkAsync(applicationId, documentId, ct);

    /// <summary>Verifies or rejects a document. A rejection notifies the customer.</summary>
    [HttpPost("{documentId:guid}/review"), Authorize(Policies.Staff)]
    public Task<KycDocumentDto> Review(Guid applicationId, Guid documentId, ReviewDocumentRequest request, CancellationToken ct) =>
        kyc.ReviewAsync(applicationId, documentId, request, ct);
}
