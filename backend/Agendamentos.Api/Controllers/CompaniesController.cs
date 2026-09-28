using System.Security.Claims;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/empresas"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompaniesController(CompanyService companies) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<IReadOnlyList<EmpresaDto>> List(CancellationToken ct) => companies.ListAsync(Actor, ct);

    [HttpPost]
    public async Task<IActionResult> Create(CriarEmpresaInput input, CancellationToken ct)
    {
        var result = await companies.CreateAsync(Actor, input, ct);
        return Created($"/api/v2/empresas/{result.Id}", result);
    }

    [HttpGet("{companyId:guid}")]
    public Task<EmpresaDto> Get(Guid companyId, CancellationToken ct) => companies.GetAsync(Actor, companyId, ct);

    [HttpGet("{companyId:guid}/espacos")]
    public Task<IReadOnlyList<EspacoDto>> Spaces(Guid companyId, CancellationToken ct) => companies.SpacesAsync(Actor, companyId, ct);

    [HttpPost("{companyId:guid}/espacos")]
    public async Task<IActionResult> AddSpace(Guid companyId, CriarEspacoInput input, CancellationToken ct)
    {
        var result = await companies.AddSpaceAsync(Actor, companyId, input, ct);
        return Created($"/api/v2/empresas/{companyId}/espacos/{result.Id}", result);
    }

    [HttpPut("{companyId:guid}/espacos/{spaceId:guid}")]
    public Task<EspacoDto> UpdateSpace(Guid companyId, Guid spaceId, AtualizarEspacoInput input, CancellationToken ct) =>
        companies.UpdateSpaceAsync(Actor, companyId, spaceId, input, ct);

    [HttpGet("{companyId:guid}/vinculos")]
    public Task<IReadOnlyList<VinculoDto>> Members(Guid companyId, CancellationToken ct) => companies.MembersAsync(Actor, companyId, ct);

    [HttpPut("{companyId:guid}/catalogo/configuracao")]
    public Task<EmpresaDto> SetCatalogMode(Guid companyId, AlterarModoCatalogoInput input, CancellationToken ct) =>
        companies.SetCatalogModeAsync(Actor, companyId, input, ct);

    [HttpGet("{companyId:guid}/agenda/configuracao")]
    public Task<CompanyBookingSettingsDto> BookingSettings(Guid companyId, CancellationToken ct) =>
        companies.BookingSettingsAsync(Actor, companyId, ct);

    [HttpPut("{companyId:guid}/agenda/configuracao")]
    public Task<CompanyBookingSettingsDto> SetBookingSettings(Guid companyId,
        UpdateCompanyBookingSettingsInput input, CancellationToken ct) =>
        companies.SetBookingSettingsAsync(Actor, companyId, input, ct);

    [HttpPut("{companyId:guid}/vinculos/{membershipId:guid}/funcoes/{function}")]
    public Task<VinculoDto> SetPermission(Guid companyId, Guid membershipId, string function,
        AlterarPermissaoInput input, CancellationToken ct) =>
        companies.SetPermissionAsync(Actor, companyId, membershipId, function,
            input.Conceder ?? throw BusinessException.Invalid(), ct);
}
