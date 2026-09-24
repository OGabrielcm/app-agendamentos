using System.Security.Claims;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/particular/clientes"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalCustomersController(ContextCustomerService customers) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<IReadOnlyList<ContextCustomerDto>> List(CancellationToken ct) => customers.PersonalListAsync(Actor, ct);

    [HttpGet("{id:guid}")]
    public Task<ContextCustomerDto> Get(Guid id, CancellationToken ct) => customers.PersonalGetAsync(Actor, id, ct);

    [HttpPost]
    public async Task<IActionResult> Create(CreateContextCustomerInput input, CancellationToken ct)
    {
        var result = await customers.PersonalCreateAsync(Actor, input, ct);
        return Created($"/api/v2/particular/clientes/{result.Id}", result);
    }

    [HttpPut("{id:guid}")]
    public Task<ContextCustomerDto> Update(Guid id, UpdateContextCustomerInput input, CancellationToken ct) =>
        customers.PersonalUpdateAsync(Actor, id, input, ct);
}

[ApiController, Route("api/v2/empresas/{companyId:guid}/clientes"), Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyCustomersController(ContextCustomerService customers) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<IReadOnlyList<ContextCustomerDto>> List(Guid companyId, CancellationToken ct) =>
        customers.CompanyListAsync(Actor, companyId, ct);

    [HttpGet("{id:guid}")]
    public Task<ContextCustomerDto> Get(Guid companyId, Guid id, CancellationToken ct) =>
        customers.CompanyGetAsync(Actor, companyId, id, ct);

    [HttpPost]
    public async Task<IActionResult> Create(Guid companyId, CreateContextCustomerInput input, CancellationToken ct)
    {
        var result = await customers.CompanyCreateAsync(Actor, companyId, input, ct);
        return Created($"/api/v2/empresas/{companyId}/clientes/{result.Id}", result);
    }

    [HttpPut("{id:guid}")]
    public Task<ContextCustomerDto> Update(Guid companyId, Guid id, UpdateContextCustomerInput input, CancellationToken ct) =>
        customers.CompanyUpdateAsync(Actor, companyId, id, input, ct);
}
