namespace BankAssist.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string Section = "Email";
    /// <summary>"Local" or "Ses".</summary>
    public string Provider { get; init; } = "Local";
    public string LocalPath { get; init; } = "App_Data/emails";
    /// <summary>A sender verified in SES.</summary>
    public string? FromAddress { get; init; }
    public int PollSeconds { get; init; } = 10;
}
