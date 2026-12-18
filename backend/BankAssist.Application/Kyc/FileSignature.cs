namespace BankAssist.Application.Kyc;

public sealed record DetectedFileType(string ContentType, string Extension);

/// <summary>
/// Identifies a file from its first bytes. The browser-supplied content type and the extension are
/// both under the sender's control, so neither can be trusted.
/// </summary>
public static class FileSignature
{
    public const int HeaderLength = 8;

    private static readonly DetectedFileType Pdf = new("application/pdf", ".pdf");
    private static readonly DetectedFileType Jpeg = new("image/jpeg", ".jpg");
    private static readonly DetectedFileType Png = new("image/png", ".png");

    public static DetectedFileType? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith("%PDF-"u8)) return Pdf;
        if (header.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return Jpeg;
        if (header.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return Png;
        return null;
    }

    public static bool ExtensionMatches(DetectedFileType type, string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension == type.Extension || (type == Jpeg && extension == ".jpeg");
    }
}
