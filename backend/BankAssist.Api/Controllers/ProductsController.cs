using BankAssist.Api.Infrastructure;
using BankAssist.Application.Common;
using BankAssist.Application.Products;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize(Policies.Admin)]
[Route("api/v1/products")]
public sealed class ProductsController(ProductService products) : ControllerBase
{
    /// <summary>Lists products. Admins also see inactive ones.</summary>
    [HttpGet, AllowAnonymous]
    public Task<IReadOnlyList<ProductDto>> List(CancellationToken ct) => products.ListAsync(User.IsInRole(Roles.Admin), ct);

    [HttpGet("{id:guid}"), AllowAnonymous]
    public Task<ProductDto> Get(Guid id, CancellationToken ct) => products.GetAsync(id, User.IsInRole(Roles.Admin), ct);

    [HttpPost]
    public async Task<ActionResult<ProductDto>> Create(SaveProductRequest request, CancellationToken ct)
    {
        var product = await products.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { product.Id }, product);
    }

    [HttpPut("{id:guid}")]
    public Task<ProductDto> Update(Guid id, SaveProductRequest request, CancellationToken ct) => products.UpdateAsync(id, request, ct);

    /// <summary>Deletes a product nobody has applied for. Otherwise deactivate it.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await products.DeleteAsync(id, ct);
        return NoContent();
    }
}
