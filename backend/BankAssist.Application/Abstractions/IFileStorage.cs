namespace BankAssist.Application.Abstractions;

/// <summary>Private object storage. S3 in AWS, a local folder in development.</summary>
public interface IFileStorage
{
    Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct);
    Task DeleteAsync(string key, CancellationToken ct);
    /// <summary>Creates a short-lived link that needs no further authentication.</summary>
    Task<string> CreateDownloadUrlAsync(string key, string fileName, string contentType, TimeSpan lifetime);
}
