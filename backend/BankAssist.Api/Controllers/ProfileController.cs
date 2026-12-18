using BankAssist.Api.Infrastructure;
using BankAssist.Application.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BankAssist.Api.Controllers;

[ApiController, Authorize(Policies.Customer)]
[Route("api/v1/profile/me")]
public sealed class ProfileController(ProfileService profiles) : ControllerBase
{
    [HttpGet]
    public Task<ProfileDto> Get(CancellationToken ct) => profiles.GetAsync(ct);

    /// <summary>Updates the profile. Only a masked PAN is stored.</summary>
    [HttpPut]
    public Task<ProfileDto> Update(UpdateProfileRequest request, CancellationToken ct) => profiles.UpdateAsync(request, ct);
}
