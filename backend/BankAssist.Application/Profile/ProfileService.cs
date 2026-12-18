using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Profile;

public sealed class ProfileService(IAppDbContext db, ICurrentUser user, TimeProvider time)
{
    public async Task<ProfileDto> GetAsync(CancellationToken ct) => ToDto(await FindAsync(ct));

    public async Task<ProfileDto> UpdateAsync(UpdateProfileRequest request, CancellationToken ct)
    {
        var customer = await FindAsync(ct);
        if (string.IsNullOrEmpty(request.Pan) && customer.PanMasked is null)
            throw new InvalidInputException("pan", "PAN is required.");

        customer.FullName = request.FullName.Trim();
        customer.DateOfBirth = request.DateOfBirth;
        customer.Phone = request.Phone;
        customer.AddressLine = request.AddressLine.Trim();
        customer.City = request.City.Trim();
        customer.State = request.State.Trim();
        customer.PostalCode = request.PostalCode;
        if (!string.IsNullOrEmpty(request.Pan)) customer.SetPan(request.Pan.ToUpperInvariant());
        customer.UpdatedAt = time.UtcNow();

        await db.SaveChangesAsync(ct);
        return ToDto(customer);
    }

    private async Task<Customer> FindAsync(CancellationToken ct) =>
        await db.Customers.SingleOrDefaultAsync(c => c.UserId == user.Id, ct) ?? throw new NotFoundException("Profile");

    private static ProfileDto ToDto(Customer c) => new(
        c.Id, c.FullName, c.Email, c.DateOfBirth, c.Phone, c.AddressLine, c.City, c.State, c.PostalCode, c.PanMasked, c.IsComplete);
}
