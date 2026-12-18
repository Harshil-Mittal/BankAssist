using BankAssist.Infrastructure.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

/// <summary>Serves locally stored files in development. With S3, the pre-signed URL goes straight to the bucket and this always gives 404.</summary>
[ApiController, AllowAnonymous]
[Route("api/v1/files")]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class FilesController(IServiceProvider services) : ControllerBase
{
    [HttpGet("{token}")]
    public IActionResult Get(string token)
    {
        if (services.GetService<LocalFileStorage>()?.Open(token) is not { } file) return NotFound();
        Response.Headers.ContentDisposition = $"inline; filename*=UTF-8''{Uri.EscapeDataString(file.FileName)}";
        return PhysicalFile(file.FullPath, file.ContentType);
    }
}
