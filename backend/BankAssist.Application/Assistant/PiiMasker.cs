using System.Text.RegularExpressions;

namespace BankAssist.Application.Assistant;

/// <summary>
/// Replaces personal identifiers with labels before text leaves our systems. The labels keep their
/// meaning, so the model can still tell that a customer sent, say, their PAN.
/// </summary>
public static partial class PiiMasker
{
    public static string Mask(string text, string? customerName = null)
    {
        // Longest number formats first, so that a card number is not half-masked as an Aadhaar number.
        text = Email().Replace(text, "[EMAIL]");
        text = Pan().Replace(text, "[PAN]");
        text = Card().Replace(text, "[CARD_OR_ACCOUNT]");
        text = Phone().Replace(text, "[PHONE]");
        text = Aadhaar().Replace(text, "[AADHAAR]");
        text = LongNumber().Replace(text, "[CARD_OR_ACCOUNT]");
        if (!string.IsNullOrWhiteSpace(customerName))
            text = text.Replace(customerName.Trim(), "[CUSTOMER]", StringComparison.OrdinalIgnoreCase);
        return text;
    }

    [GeneratedRegex(@"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase)]
    private static partial Regex Email();

    [GeneratedRegex(@"\b[A-Z]{5}[ \-]?\d{4}[ \-]?[A-Z]\b", RegexOptions.IgnoreCase)]
    private static partial Regex Pan();

    [GeneratedRegex(@"(?<!\d)\d(?:[ \-]?\d){12,18}(?!\d)")]
    private static partial Regex Card();

    [GeneratedRegex(@"(?<!\d)(?:\+?91[ \-]?|0)?[6-9]\d{4}[ \-]?\d{5}(?!\d)")]
    private static partial Regex Phone();

    [GeneratedRegex(@"(?<!\d)\d{4}[ \-]?\d{4}[ \-]?\d{4}(?!\d)")]
    private static partial Regex Aadhaar();

    [GeneratedRegex(@"(?<!\d)\d(?:[ \-]?\d){8,11}(?!\d)")]
    private static partial Regex LongNumber();
}
