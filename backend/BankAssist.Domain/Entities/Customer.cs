using BankAssist.Domain.Common;

namespace BankAssist.Domain.Entities;

public class Customer : Entity
{
    /// <summary>Id of the ASP.NET Core Identity user that owns this profile.</summary>
    public Guid UserId { get; init; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Phone { get; set; }
    public string? AddressLine { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }

    /// <summary>Only the masked form is ever stored, e.g. XXXXX1234X.</summary>
    public string? PanMasked { get; private set; }

    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; set; }

    public bool IsComplete =>
        DateOfBirth is not null && Phone is not null && AddressLine is not null &&
        City is not null && State is not null && PostalCode is not null && PanMasked is not null;

    public void SetPan(string pan)
    {
        if (pan.Length != 10) throw new DomainRuleException("PAN must be 10 characters long.");
        PanMasked = $"XXXXX{pan[5..9]}X";
    }
}
