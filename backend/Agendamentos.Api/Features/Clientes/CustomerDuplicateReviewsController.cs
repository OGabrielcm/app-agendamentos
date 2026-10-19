using System.Security.Claims;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agendamentos.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None),
 Route("api/v2/particular/clientes/revisoes")]
public sealed class PersonalCustomerDuplicateReviewsController(CustomerDuplicateReviewService reviews) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<CustomerDuplicateReviewPage> List(CancellationToken ct,
        [FromQuery] string status = "Pending", [FromQuery] string? cursor = null) =>
        reviews.ListAsync(Actor, null, status, cursor, ct);

    [HttpGet("{id:guid}")]
    public Task<CustomerDuplicateReviewItem> Get(Guid id, CancellationToken ct) =>
        reviews.GetAsync(Actor, null, id, ct);

    [HttpPost("{id:guid}/previa-unificacao")]
    public Task<CustomerMergePreview> MergePreview(Guid id, CustomerMergePreviewInput input,
        CancellationToken ct) => reviews.MergePreviewAsync(Actor, null, id, input, ct);

    [HttpPost("{id:guid}/confirmar-unificacao")]
    public Task<CustomerDuplicateReviewItem> ConfirmMerge(Guid id, CustomerMergeConfirmationInput input,
        CancellationToken ct) => reviews.ConfirmMergeAsync(Actor, null, id, input, ct);

    [HttpPost("{id:guid}/pessoas-diferentes")]
    public Task<CustomerDuplicateReviewItem> Different(Guid id, ConfirmDifferentCustomersInput input,
        CancellationToken ct) => reviews.DifferentAsync(Actor, null, id, input, ct);
}

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None),
 Route("api/v2/empresas/{companyId:guid}/clientes/revisoes")]
public sealed class CompanyCustomerDuplicateReviewsController(CustomerDuplicateReviewService reviews) : ControllerBase
{
    private Guid Actor => Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id
        : throw BusinessException.Forbidden();

    [HttpGet]
    public Task<CustomerDuplicateReviewPage> List(Guid companyId, CancellationToken ct,
        [FromQuery] string status = "Pending", [FromQuery] string? cursor = null) =>
        reviews.ListAsync(Actor, companyId, status, cursor, ct);

    [HttpGet("{id:guid}")]
    public Task<CustomerDuplicateReviewItem> Get(Guid companyId, Guid id, CancellationToken ct) =>
        reviews.GetAsync(Actor, companyId, id, ct);

    [HttpPost("{id:guid}/previa-unificacao")]
    public Task<CustomerMergePreview> MergePreview(Guid companyId, Guid id, CustomerMergePreviewInput input,
        CancellationToken ct) => reviews.MergePreviewAsync(Actor, companyId, id, input, ct);

    [HttpPost("{id:guid}/confirmar-unificacao")]
    public Task<CustomerDuplicateReviewItem> ConfirmMerge(Guid companyId, Guid id,
        CustomerMergeConfirmationInput input, CancellationToken ct) =>
        reviews.ConfirmMergeAsync(Actor, companyId, id, input, ct);

    [HttpPost("{id:guid}/pessoas-diferentes")]
    public Task<CustomerDuplicateReviewItem> Different(Guid companyId, Guid id,
        ConfirmDifferentCustomersInput input, CancellationToken ct) =>
        reviews.DifferentAsync(Actor, companyId, id, input, ct);
}
