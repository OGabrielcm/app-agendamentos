using Agendamentos.Api.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfessionalProfileController(ProfessionalProfileService profiles) : ControllerBase
{
    [HttpGet("api/v2/minha-conta/perfil")]
    public Task<ProfessionalProfileDto> Profile(CancellationToken ct) =>
        profiles.GetAsync(PersonalExportCredential.FromPrincipal(User), ct);

    [HttpPut("api/v2/minha-conta/perfil")]
    public Task<ProfessionalProfileDto> UpdateProfile(UpdateProfessionalProfileInput input, CancellationToken ct) =>
        profiles.UpdateAsync(PersonalExportCredential.FromPrincipal(User), input, ct);
}
