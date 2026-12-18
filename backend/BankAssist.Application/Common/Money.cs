using System.Globalization;

namespace BankAssist.Application.Common;

public static class Money
{
    /// <summary>Rupees with Indian digit grouping, such as ₹12,50,000. Done by hand so it does not depend on the server's culture data.</summary>
    public static string Rupees(decimal amount)
    {
        var digits = Math.Round(Math.Abs(amount), MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
        if (digits.Length > 3)
        {
            var head = digits[..^3];
            var groups = new List<string>();
            for (var end = head.Length; end > 0; end -= 2) groups.Insert(0, head[Math.Max(0, end - 2)..end]);
            digits = $"{string.Join(',', groups)},{digits[^3..]}";
        }
        return (amount < 0 ? "-₹" : "₹") + digits;
    }

    /// <summary>Monthly instalment by the reducing-balance formula. The web app's calculator uses the same one.</summary>
    public static decimal MonthlyInstalment(decimal principal, decimal annualRatePercent, int months)
    {
        if (principal <= 0 || months <= 0) return 0;
        var r = (double)annualRatePercent / 12 / 100;
        if (r == 0) return principal / months;
        var growth = Math.Pow(1 + r, months);
        return Math.Round((decimal)((double)principal * r * growth / (growth - 1)), 2);
    }
}
