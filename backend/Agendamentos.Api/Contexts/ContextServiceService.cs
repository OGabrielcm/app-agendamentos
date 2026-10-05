using System.ComponentModel.DataAnnotations;
using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Contexts;

public sealed record CreateContextServiceInput(
    [Required, StringLength(150)] string Name,
    [Required] int? DurationMinutes,
    [Required] decimal? Price);

public sealed record UpdateContextServiceInput(
    [Required, StringLength(150)] string Name,
    [Required] int? DurationMinutes,
    [Required] decimal? Price,
    [Required] bool? Active);

public sealed record ContextServiceDto(
    Guid Id, string Name, int DurationMinutes, decimal Price, bool Active, Guid? ProfessionalOwnerId, bool CanEdit);
public sealed record ContextCatalogAccessDto(string Mode, bool CanCreate, bool CanManageAny, bool CanChangeMode);

public sealed class ContextServiceService(AppDbContext db, CompanyService companies, TimeProvider clock)
{
    public Task<IReadOnlyList<ContextServiceDto>> PersonalListAsync(Guid actor, CancellationToken ct) =>
        ListAsync(db.ContextServices.Where(x => x.PersonalOwnerId == actor), actor, true, false, ct);

    public Task<ContextServiceDto> PersonalGetAsync(Guid actor, Guid id, CancellationToken ct) =>
        GetAsync(db.ContextServices.Where(x => x.PersonalOwnerId == actor), id, actor, true, false, ct);

    public async Task<ContextServiceDto> PersonalCreateAsync(Guid actor, CreateContextServiceInput input, CancellationToken ct)
    {
        var data = Validate(input.Name, input.DurationMinutes, input.Price);
        var service = new ContextService
        {
            PersonalOwnerId = actor,
            Name = data.Name,
            DurationMinutes = data.DurationMinutes,
            Price = data.Price
        };
        db.ContextServices.Add(service);
        Audit(actor, null, "ServicoContextual.Criado", service.Id);
        await db.SaveChangesAsync(ct);
        return Map(service);
    }

    public async Task<ContextServiceDto> PersonalUpdateAsync(Guid actor, Guid id, UpdateContextServiceInput input, CancellationToken ct)
    {
        var data = Validate(input.Name, input.DurationMinutes, input.Price);
        var service = await db.ContextServices.SingleOrDefaultAsync(x => x.Id == id && x.PersonalOwnerId == actor, ct)
            ?? throw BusinessException.NotFound();
        Apply(service, data, input.Active ?? throw BusinessException.Invalid());
        Audit(actor, null, "ServicoContextual.Atualizado", id);
        await db.SaveChangesAsync(ct);
        return Map(service);
    }

    public async Task<IReadOnlyList<ContextServiceDto>> CompanyListAsync(Guid actor, Guid companyId, CancellationToken ct)
    {
        var company = await companies.GetAsync(actor, companyId, ct);
        var canManage = await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.CatalogoGerir, ct);
        var canEditOwn = await CanEditOwn(actor, company, ct);
        return await ListAsync(await VisibleServices(actor, company, ct), actor, canManage, canEditOwn, ct);
    }

    public async Task<ContextCatalogAccessDto> CompanyAccessAsync(Guid actor, Guid companyId, CancellationToken ct)
    {
        var company = await companies.GetAsync(actor, companyId, ct);
        var canManage = await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.CatalogoGerir, ct);
        var canCreate = company.OperacaoHabilitada &&
            (company.ModoCatalogo == nameof(ModoCatalogo.Centralizado) && canManage ||
             company.ModoCatalogo == nameof(ModoCatalogo.PorProfissional) &&
             await IsProfessional(actor, companyId, company.ProprietarioId, ct));
        return new(company.ModoCatalogo, canCreate, canManage, canManage);
    }

    public async Task<ContextServiceDto> CompanyGetAsync(Guid actor, Guid companyId, Guid id, CancellationToken ct)
    {
        var company = await companies.GetAsync(actor, companyId, ct);
        var canManage = await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.CatalogoGerir, ct);
        var canEditOwn = await CanEditOwn(actor, company, ct);
        return await GetAsync(await VisibleServices(actor, company, ct), id, actor, canManage, canEditOwn, ct);
    }

    public async Task<ContextServiceDto> CompanyCreateAsync(Guid actor, Guid companyId, CreateContextServiceInput input, CancellationToken ct)
    {
        var data = Validate(input.Name, input.DurationMinutes, input.Price);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var company = await companies.GetAsync(actor, companyId, ct);
            if (!company.OperacaoHabilitada) throw InactiveSubscription();
            Guid? professional = null;
            if (company.ModoCatalogo == nameof(ModoCatalogo.Centralizado))
            {
                if (!await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.CatalogoGerir, ct))
                    throw BusinessException.NotFound();
            }
            else
            {
                if (!await IsProfessional(actor, companyId, company.ProprietarioId, ct))
                    throw BusinessException.NotFound();
                professional = actor;
            }
            var service = new ContextService
            {
                CompanyId = companyId,
                ProfessionalOwnerId = professional,
                Name = data.Name,
                DurationMinutes = data.DurationMinutes,
                Price = data.Price
            };
            db.ContextServices.Add(service);
            Audit(actor, companyId, "ServicoContextual.Criado", service.Id);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Map(service);
        }
        catch (Exception error) when (Postgres(error)?.SqlState is PostgresErrorCodes.SerializationFailure or
            PostgresErrorCodes.DeadlockDetected)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR", "O catálogo mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    public async Task<ContextServiceDto> CompanyUpdateAsync(Guid actor, Guid companyId, Guid id, UpdateContextServiceInput input, CancellationToken ct)
    {
        var data = Validate(input.Name, input.DurationMinutes, input.Price);
        var company = await companies.GetAsync(actor, companyId, ct);
        if (!company.OperacaoHabilitada) throw InactiveSubscription();
        var service = await db.ContextServices.SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, ct)
            ?? throw BusinessException.NotFound();
        var canManage = await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.CatalogoGerir, ct);
        if (!canManage && (service.ProfessionalOwnerId != actor || !await CanEditOwn(actor, company, ct)))
            throw BusinessException.NotFound();
        Apply(service, data, input.Active ?? throw BusinessException.Invalid());
        Audit(actor, companyId, "ServicoContextual.Atualizado", id);
        await db.SaveChangesAsync(ct);
        return Map(service);
    }

    private async Task<IQueryable<ContextService>> VisibleServices(Guid actor, EmpresaDto company, CancellationToken ct)
    {
        var all = company.ProprietarioId == actor || await companies.HasPermissionAsync(actor, company.Id, FuncoesEmpresa.AgendaCompletaLer, ct)
            || await companies.HasPermissionAsync(actor, company.Id, FuncoesEmpresa.AgendaGerir, ct)
            || await companies.HasPermissionAsync(actor, company.Id, FuncoesEmpresa.CatalogoGerir, ct);
        return db.ContextServices.Where(x => x.CompanyId == company.Id &&
            (all || x.ProfessionalOwnerId == null || x.ProfessionalOwnerId == actor));
    }

    private Task<bool> IsProfessional(Guid actor, Guid companyId, Guid owner, CancellationToken ct) =>
        owner == actor ? Task.FromResult(true) : db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == companyId &&
            x.UsuarioId == actor && x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo, ct);

    private async Task<bool> CanEditOwn(Guid actor, EmpresaDto company, CancellationToken ct) =>
        company.ModoCatalogo == nameof(ModoCatalogo.PorProfissional) &&
        await IsProfessional(actor, company.Id, company.ProprietarioId, ct);

    private static async Task<IReadOnlyList<ContextServiceDto>> ListAsync(
        IQueryable<ContextService> query, Guid actor, bool canManage, bool canEditOwn, CancellationToken ct) =>
        await query.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Select(x => new ContextServiceDto(x.Id, x.Name, x.DurationMinutes, x.Price, x.Active,
                x.ProfessionalOwnerId, canManage || canEditOwn && x.ProfessionalOwnerId == actor))
            .ToListAsync(ct);

    private static async Task<ContextServiceDto> GetAsync(
        IQueryable<ContextService> query, Guid id, Guid actor, bool canManage, bool canEditOwn, CancellationToken ct) =>
        await query.AsNoTracking().Where(x => x.Id == id)
            .Select(x => new ContextServiceDto(x.Id, x.Name, x.DurationMinutes, x.Price, x.Active,
                x.ProfessionalOwnerId, canManage || canEditOwn && x.ProfessionalOwnerId == actor))
            .SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();

    private static (string Name, int DurationMinutes, decimal Price) Validate(string name, int? duration, decimal? price)
    {
        var cleanName = InputText.Required(name, 150);
        if (duration is null or < 1 or > 1439 || price is null or < 0 or > 9999999999.99m ||
            decimal.Round(price.Value, 2) != price.Value)
            throw BusinessException.Invalid();
        return (cleanName, duration.Value, price.Value);
    }

    private static void Apply(ContextService service, (string Name, int DurationMinutes, decimal Price) data, bool active)
    {
        service.Name = data.Name;
        service.DurationMinutes = data.DurationMinutes;
        service.Price = data.Price;
        service.Active = active;
    }

    private static BusinessException InactiveSubscription() =>
        new(409, "ASSINATURA_INATIVA", "A empresa precisa de assinatura ou piloto ativo para alterar serviços.");

    private static PostgresException? Postgres(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException postgres) return postgres;
        return null;
    }

    private void Audit(Guid actor, Guid? companyId, string action, Guid resourceId) =>
        db.AuditEvents.Add(new AuditEvent
        {
            ActorId = actor,
            EmpresaId = companyId,
            Action = action,
            ResourceId = resourceId,
            OccurredAt = clock.GetUtcNow().UtcDateTime
        });

    private static ContextServiceDto Map(ContextService service) =>
        new(service.Id, service.Name, service.DurationMinutes, service.Price, service.Active, service.ProfessionalOwnerId, true);
}
