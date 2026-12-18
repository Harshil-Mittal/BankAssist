using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace BankAssist.Infrastructure.Identity;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    /// <summary>At least 32 characters, because HMAC-SHA256 needs a 256-bit key. Comes from secrets only.</summary>
    [Required, MinLength(32)] public string Key { get; init; } = "";
    [Required] public string Issuer { get; init; } = "";
    [Required] public string Audience { get; init; } = "";
    [Range(1, 60)] public int AccessTokenMinutes { get; init; } = 15;
    [Range(1, 30)] public int RefreshTokenDays { get; init; } = 7;

    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(Key));
}
