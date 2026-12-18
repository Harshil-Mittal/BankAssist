using BankAssist.Application.Audit;
using System.Linq.Expressions;
using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Products;

public sealed class ProductService(IAppDbContext db, AuditLog audit, TimeProvider time)
{
    private static readonly Expression<Func<Product, ProductDto>> Projection = p => new ProductDto(
        p.Id, p.Name, p.Type, p.Description, p.Eligibility, p.InterestRate, p.MinAmount, p.MaxAmount, p.IsActive);

    private static readonly Func<Product, ProductDto> ToDto = Projection.Compile();

    public async Task<IReadOnlyList<ProductDto>> ListAsync(bool includeInactive, CancellationToken ct) =>
        await db.Products.AsNoTracking()
            .Where(p => includeInactive || p.IsActive)
            .OrderBy(p => p.Type).ThenBy(p => p.Name)
            .Select(Projection).ToListAsync(ct);

    public async Task<ProductDto> GetAsync(Guid id, bool includeInactive, CancellationToken ct) =>
        await db.Products.AsNoTracking()
            .Where(p => p.Id == id && (includeInactive || p.IsActive))
            .Select(Projection).SingleOrDefaultAsync(ct) ?? throw new NotFoundException("Product");

    public async Task<ProductDto> CreateAsync(SaveProductRequest request, CancellationToken ct)
    {
        var now = time.UtcNow();
        var product = new Product
        {
            Name = request.Name, Description = request.Description, Eligibility = request.Eligibility, CreatedAt = now
        };
        Apply(product, request, now);
        db.Products.Add(product);
        audit.Record(AuditActions.ProductCreated, $"Created product {product.Name}", "Product", product.Id);
        await db.SaveChangesAsync(ct);
        return ToDto(product);
    }

    public async Task<ProductDto> UpdateAsync(Guid id, SaveProductRequest request, CancellationToken ct)
    {
        var product = await FindAsync(id, ct);
        Apply(product, request, time.UtcNow());
        audit.Record(AuditActions.ProductUpdated, $"Updated product {product.Name}" + (product.IsActive ? "" : " (inactive)"), "Product", product.Id);
        await db.SaveChangesAsync(ct);
        return ToDto(product);
    }

    /// <summary>Deletes an unused product. One with applications must be deactivated instead, to keep their history.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var product = await FindAsync(id, ct);
        if (await db.Applications.AnyAsync(a => a.ProductId == id, ct))
            throw new ConflictException("This product has applications. Deactivate it instead of deleting it.");
        db.Products.Remove(product);
        audit.Record(AuditActions.ProductDeleted, $"Deleted product {product.Name}", "Product", product.Id);
        await db.SaveChangesAsync(ct);
    }

    private async Task<Product> FindAsync(Guid id, CancellationToken ct) =>
        await db.Products.SingleOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException("Product");

    private static void Apply(Product product, SaveProductRequest request, DateTime now)
    {
        product.Name = request.Name.Trim();
        product.Type = request.Type;
        product.Description = request.Description.Trim();
        product.Eligibility = request.Eligibility.Trim();
        product.InterestRate = request.InterestRate;
        product.MinAmount = request.MinAmount;
        product.MaxAmount = request.MaxAmount;
        product.IsActive = request.IsActive;
        product.UpdatedAt = now;
    }
}
