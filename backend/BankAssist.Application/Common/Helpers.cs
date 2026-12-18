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
}
