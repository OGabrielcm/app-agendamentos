using System.Security.Claims;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/particular/servicos"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalServicesController(ContextServiceService services) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<IReadOnlyList<ContextServiceDto>> List(CancellationToken ct) => services.PersonalListAsync(Actor, ct);

    [HttpGet("{id:guid}")]
    public Task<ContextServiceDto> Get(Guid id, CancellationToken ct) => services.PersonalGetAsync(Actor, id, ct);

    [HttpPost]
    public async Task<IActionResult> Create(CreateContextServiceInput input, CancellationToken ct)
    {
        var result = await services.PersonalCreateAsync(Actor, input, ct);
        return Created($"/api/v2/particular/servicos/{result.Id}", result);
    }

    [HttpPut("{id:guid}")]
    public Task<ContextServiceDto> Update(Guid id, UpdateContextServiceInput input, CancellationToken ct) =>
        services.PersonalUpdateAsync(Actor, id, input, ct);
}

[ApiController, Route("api/v2/empresas/{companyId:guid}/servicos"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyServicesController(ContextServiceService services) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw BusinessException.Forbidden();

    [HttpGet("acesso")]
    public Task<ContextCatalogAccessDto> Access(Guid companyId, CancellationToken ct) =>
        services.CompanyAccessAsync(Actor, companyId, ct);

    [HttpGet]
    public Task<IReadOnlyList<ContextServiceDto>> List(Guid companyId, CancellationToken ct) =>
        services.CompanyListAsync(Actor, companyId, ct);

    [HttpGet("{id:guid}")]
    public Task<ContextServiceDto> Get(Guid companyId, Guid id, CancellationToken ct) =>
        services.CompanyGetAsync(Actor, companyId, id, ct);

    [HttpPost]
    public async Task<IActionResult> Create(Guid companyId, CreateContextServiceInput input, CancellationToken ct)
    {
        var result = await services.CompanyCreateAsync(Actor, companyId, input, ct);
        return Created($"/api/v2/empresas/{companyId}/servicos/{result.Id}", result);
    }

    [HttpPut("{id:guid}")]
    public Task<ContextServiceDto> Update(Guid companyId, Guid id, UpdateContextServiceInput input, CancellationToken ct) =>
        services.CompanyUpdateAsync(Actor, companyId, id, input, ct);
}
