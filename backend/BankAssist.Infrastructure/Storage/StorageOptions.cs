namespace BankAssist.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string Section = "Storage";
    /// <summary>"Local" or "S3".</summary>
    public string Provider { get; init; } = "Local";
    public string LocalPath { get; init; } = "App_Data/files";
    public string? BucketName { get; init; }
}
