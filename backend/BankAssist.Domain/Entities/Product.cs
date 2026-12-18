using BankAssist.Domain.Common;
using BankAssist.Domain.Enums;

namespace BankAssist.Domain.Entities;

public class Product : Entity
{
    public required string Name { get; set; }
    public ProductType Type { get; set; }
    public required string Description { get; set; }
    public required string Eligibility { get; set; }
    /// <summary>Annual rate in percent.</summary>
    public decimal InterestRate { get; set; }
    public decimal? MinAmount { get; set; }
    public decimal? MaxAmount { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; set; }
}
