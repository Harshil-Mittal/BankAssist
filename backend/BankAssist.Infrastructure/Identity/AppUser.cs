using Microsoft.AspNetCore.Identity;

namespace BankAssist.Infrastructure.Identity;

public sealed class AppUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; init; }

    public static AppUser Create(string fullName, string email, DateTime now) => new()
    {
        Id = Guid.CreateVersion7(), FullName = fullName.Trim(), UserName = email, Email = email, CreatedAt = now
    };
}
