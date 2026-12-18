using System.Security.Cryptography;

namespace BankAssist.Application.Common;

public static class ReferenceNumber
{
    // No 0/O or 1/I, because customers read these out over the phone.
    private const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    public static string Create(string prefix, DateTime now) =>
        $"{prefix}-{now:yyMMdd}-{RandomNumberGenerator.GetString(Alphabet, 6)}";
}

public static class TimeProviderExtensions
{
    public static DateTime UtcNow(this TimeProvider time) => time.GetUtcNow().UtcDateTime;

    /// <summary>A date from a query string: a bare date counts as UTC, and one with an offset is converted.</summary>
    public static DateTime AsUtc(this DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => value
    };
}
