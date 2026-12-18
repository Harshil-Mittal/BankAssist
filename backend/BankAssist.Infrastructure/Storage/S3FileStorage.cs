using Amazon.S3;
using Amazon.S3.Model;
using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using Microsoft.Extensions.Options;

namespace BankAssist.Infrastructure.Storage;

internal sealed class S3FileStorage(IAmazonS3 s3, IOptions<StorageOptions> options, TimeProvider time) : IFileStorage
{
    private readonly string _bucket = options.Value.BucketName
        ?? throw new InvalidOperationException("Storage:BucketName is required when Storage:Provider is S3.");

    public Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct) =>
        s3.PutObjectAsync(new PutObjectRequest
        {
            BucketName = _bucket,
            Key = key,
            InputStream = content,
            AutoCloseStream = false,
            ContentType = contentType,
            ServerSideEncryptionMethod = ServerSideEncryptionMethod.AWSKMS
        }, ct);

    public Task DeleteAsync(string key, CancellationToken ct) => s3.DeleteObjectAsync(_bucket, key, ct);

    public Task<string> CreateDownloadUrlAsync(string key, string fileName, string contentType, TimeSpan lifetime) =>
        s3.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = _bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = time.UtcNow().Add(lifetime),
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                ContentType = contentType,
                ContentDisposition = $"inline; filename*=UTF-8''{Uri.EscapeDataString(fileName)}",
                CacheControl = "no-store"
            }
        });
}
