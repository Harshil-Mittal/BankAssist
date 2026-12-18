namespace BankAssist.Infrastructure.Identity;

public sealed class AppOptions
{
    public const string Section = "App";
    /// <summary>Address of the web app, used in links sent by email.</summary>
    public string PublicUrl { get; init; } = "http://localhost:4200";
}
