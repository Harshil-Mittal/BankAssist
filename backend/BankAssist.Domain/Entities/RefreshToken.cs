using BankAssist.Domain.Common;

namespace BankAssist.Domain.Entities;

/// <summary>A refresh token, stored only as a SHA-256 hash and replaced each time it is used.</summary>
public class RefreshToken : Entity
{
    public Guid UserId { get; init; }
    public required string TokenHash { get; init; }
    /// <summary>Shared by all tokens descended from one login, so reuse can revoke the whole session.</summary>
    public Guid FamilyId { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime ExpiresAt { get; init; }
    /// <summary>Concurrency token: a refresh token can be redeemed only once, even by parallel requests.</summary>
    public DateTime? RevokedAt { get; set; }

    public bool IsActive(DateTime now) => RevokedAt is null && now < ExpiresAt;
}
