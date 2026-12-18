using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;
using BankAssist.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BankAssist.Infrastructure.Persistence;

/// <summary>Creates roles, products and demo accounts if they are missing. Safe to run on every start.</summary>
public sealed class DataSeeder(
    AppDbContext db, UserManager<AppUser> users, RoleManager<IdentityRole<Guid>> roles,
    IConfiguration configuration, TimeProvider time, ILogger<DataSeeder> logger)
{
    public const string AdminEmail = "admin@bankassist.example";
    public const string AgentEmail = "agent@bankassist.example";
    public const string CustomerEmail = "customer@bankassist.example";

    public async Task SeedAsync(CancellationToken ct = default)
    {
        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                Ensure(await roles.CreateAsync(new IdentityRole<Guid>(role)));

        await SeedProductsAsync(ct);

        // The password comes from user-secrets or Secrets Manager, never from source control.
        var password = configuration["Seed:DemoPassword"];
        if (string.IsNullOrEmpty(password))
        {
            logger.LogWarning("Seed:DemoPassword is not set, so demo accounts were not created");
            return;
        }

        await CreateUserAsync("BankAssist Admin", AdminEmail, Roles.Admin, password);
        await CreateUserAsync("Asha Agent", AgentEmail, Roles.Agent, password);
        if (await CreateUserAsync("Demo Customer", CustomerEmail, Roles.Customer, password) is { } user)
        {
            var now = time.UtcNow();
            var customer = new Customer
            {
                UserId = user.Id, FullName = user.FullName, Email = CustomerEmail,
                DateOfBirth = new DateOnly(1995, 6, 15), Phone = "9876543210",
                AddressLine = "12 MG Road", City = "Bengaluru", State = "Karnataka", PostalCode = "560001",
                CreatedAt = now, UpdatedAt = now
            };
            customer.SetPan("ABCDE1234F");
            db.Customers.Add(customer);
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task SeedProductsAsync(CancellationToken ct)
    {
        if (await db.Products.AnyAsync(ct)) return;
        var now = time.UtcNow();

        Product New(string name, ProductType type, decimal rate, decimal? min, decimal? max, string description, string eligibility) => new()
        {
            Name = name, Type = type, InterestRate = rate, MinAmount = min, MaxAmount = max,
            Description = description, Eligibility = eligibility, CreatedAt = now, UpdatedAt = now
        };

        db.Products.AddRange(
            New("Everyday Savings Account", ProductType.SavingsAccount, 3.5m, null, null,
                "A zero-balance savings account with a free debit card, UPI and mobile banking.",
                "Indian residents aged 18 or over with a valid PAN and Aadhaar."),
            New("Rewards Credit Card", ProductType.CreditCard, 42m, 25_000, 500_000,
                "Earn 2 reward points for every ₹100 spent, with up to 45 days interest-free.",
                "Age 21 to 60 with an annual income of at least ₹3,00,000."),
            New("Flexi Personal Loan", ProductType.PersonalLoan, 11.25m, 50_000, 2_000_000,
                "An unsecured loan for any purpose, repaid in fixed monthly instalments.",
                "Salaried or self-employed, age 21 to 58, annual income of at least ₹3,60,000."),
            New("Secure Fixed Deposit", ProductType.FixedDeposit, 7.1m, 10_000, 10_000_000,
                "Guaranteed returns on your savings, with premature withdrawal if you need it.",
                "Indian residents aged 18 or over with a valid PAN."));
        await db.SaveChangesAsync(ct);
    }

    private async Task<AppUser?> CreateUserAsync(string name, string email, string role, string password)
    {
        if (await users.FindByEmailAsync(email) is not null) return null;
        var user = AppUser.Create(name, email, time.UtcNow());
        Ensure(await users.CreateAsync(user, password));
        Ensure(await users.AddToRoleAsync(user, role));
        return user;
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException("Seeding failed: " + string.Join(" ", result.Errors.Select(e => e.Description)));
    }
}
