using BankAssist.Api.Infrastructure;
using BankAssist.Application.Common;
using BankAssist.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize(Policies.Admin)]
[Route("api/v1/users")]
public sealed class UsersController(IUserAdminService users) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<UserListItemDto>> List([FromQuery] UserQuery query, CancellationToken ct) => users.ListAsync(query, ct);

    /// <summary>Creates an agent or admin account.</summary>
    [HttpPost]
    public async Task<ActionResult<UserListItemDto>> CreateStaff(CreateStaffRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await users.CreateStaffAsync(request, ct));

    /// <summary>Activates or deactivates an account. Deactivating stops new access tokens at once; a current one lasts at most 15 minutes.</summary>
    [HttpPut("{id:guid}/active")]
    public async Task<IActionResult> SetActive(Guid id, SetUserActiveRequest request, CancellationToken ct)
    {
        await users.SetActiveAsync(id, request.IsActive, ct);
        return NoContent();
    }
}
