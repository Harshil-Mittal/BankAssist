namespace BankAssist.Domain.Entities;

/// <summary>A setting that an administrator can change while the app runs, such as the AI provider.</summary>
public class AppSetting
{
    public required string Key { get; init; }
    public required string Value { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public string? UpdatedByName { get; set; }
}
