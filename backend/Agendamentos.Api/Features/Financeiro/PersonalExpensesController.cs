using Agendamentos.Api.Accounts;
using Agendamentos.Api.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Route("api/v2/particular/despesas"), Authorize,
 ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalExpensesController(PersonalExpenseService expenses) : ControllerBase
{
    [HttpPost]
    public Task<PersonalExpenseDto> Create(CreatePersonalExpenseInput input, CancellationToken ct) =>
        expenses.CreateAsync(PersonalExportCredential.FromPrincipal(User), input, ct);

    [HttpGet]
    public Task<PersonalExpensePageDto> List([FromQuery] string? status, [FromQuery] int limit = 50,
        [FromQuery] string? cursor = null, CancellationToken ct = default) =>
        expenses.ListAsync(PersonalExportCredential.FromPrincipal(User), status, limit, cursor, ct);

    [HttpGet("{id:guid}")]
    public Task<PersonalExpenseDto> Get(Guid id, CancellationToken ct) =>
        expenses.GetAsync(PersonalExportCredential.FromPrincipal(User), id, ct);

    [HttpPost("{id:guid}/marcar-paga")]
    public Task<PersonalExpenseDto> MarkPaid(Guid id, MarkPersonalExpensePaidInput input, CancellationToken ct) =>
        expenses.MarkPaidAsync(PersonalExportCredential.FromPrincipal(User), id, input, ct);

    [HttpGet("comandos/{commandId:guid}")]
    public Task<PersonalExpenseCommandDto> Command(Guid commandId, CancellationToken ct) =>
        expenses.CommandAsync(PersonalExportCredential.FromPrincipal(User), commandId, ct);
}
