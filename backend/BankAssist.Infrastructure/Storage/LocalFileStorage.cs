using System.Security.Cryptography;
using System.Text.Json;
using BankAssist.Application.Abstractions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BankAssist.Infrastructure.Storage;

public sealed record LocalFile(string FullPath, string FileName, string ContentType);

/// <summary>
/// Development stand-in for S3. An encrypted, expiring token plays the part of the pre-signed URL,
/// so the download flow is the same as in production.
/// </summary>
public sealed class LocalFileStorage(IOptions<StorageOptions> options, IHostEnvironment environment, IDataProtectionProvider protection)
    : IFileStorage
{
    private readonly string _root = Path.GetFullPath(options.Value.LocalPath, environment.ContentRootPath);
    private readonly ITimeLimitedDataProtector _protector =
        protection.CreateProtector("BankAssist.LocalFileLinks").ToTimeLimitedDataProtector();

    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct)
    {
        var path = PathFor(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = File.Create(path);
        await content.CopyToAsync(file, ct);
    }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        var path = PathFor(key);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    public Task<string> CreateDownloadUrlAsync(string key, string fileName, string contentType, TimeSpan lifetime)
    {
        var token = _protector.Protect(JsonSerializer.Serialize(new Link(key, fileName, contentType)), lifetime);
        return Task.FromResult($"/api/v1/files/{token}");
    }

    /// <summary>Returns null when the token is invalid or expired, or the file is gone.</summary>
    public LocalFile? Open(string token)
    {
        try
        {
            var link = JsonSerializer.Deserialize<Link>(_protector.Unprotect(token))!;
            var path = PathFor(link.Key);
            return File.Exists(path) ? new LocalFile(path, link.FileName, link.ContentType) : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private string PathFor(string key)
    {
        var path = Path.GetFullPath(key, _root);
        return path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? path : throw new InvalidOperationException("The storage key points outside the storage folder.");
    }

    private sealed record Link(string Key, string FileName, string ContentType);
}
