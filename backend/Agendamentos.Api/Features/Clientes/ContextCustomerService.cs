using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Linq.Expressions;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Contexts;

public sealed record CreateContextCustomerInput(
    [Required, StringLength(150)] string Name,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(30)] string Mobile);

public sealed record UpdateContextCustomerInput(
    [Required, StringLength(150)] string Name,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(30)] string Mobile,
    [Required] bool? Active);

public sealed record ContextCustomerDto(Guid Id, string Name, string Email, string Mobile, bool Active)
{
    public static readonly Expression<Func<ContextCustomer, ContextCustomerDto>> Projection =
        x => new ContextCustomerDto(x.Id, x.Name, x.Email, x.Mobile, x.Active);

    private static readonly Func<ContextCustomer, ContextCustomerDto> Compiled = Projection.Compile();

    public static ContextCustomerDto From(ContextCustomer customer) => Compiled(customer);
}

public sealed class ContextCustomerService(AppDbContext db, CompanyService companies,
    NotificationPlanner notifications, CustomerDuplicateReviewService reviews, TimeProvider clock)
{
    public Task<IReadOnlyList<ContextCustomerDto>> PersonalListAsync(Guid actor, CancellationToken ct) =>
        ListAsync(db.ContextCustomers.Where(x => x.PersonalOwnerId == actor &&
            !db.CustomerIdentityMergeMembers.Any(m => m.CustomerId == x.Id && m.Role == CustomerIdentityMergeRole.Source)), ct);

    public async Task<ContextCustomerDto> PersonalGetAsync(Guid actor, Guid id, CancellationToken ct)
    {
        _ = await db.ContextCustomers.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == id && x.PersonalOwnerId == actor, ct) ?? throw BusinessException.NotFound();
        var currentId = await CustomerIdentityResolver.ResolveAsync(db, id, actor, null, ct);
        return await GetAsync(db.ContextCustomers.Where(x => x.PersonalOwnerId == actor), currentId, ct);
    }

    public Task<ContextCustomerDto> PersonalCreateAsync(Guid actor, CreateContextCustomerInput input, CancellationToken ct) =>
        InTransactionAsync(() => PersonalCreateCoreAsync(actor, input, ct), ct);

    private async Task<ContextCustomerDto> PersonalCreateCoreAsync(Guid actor, CreateContextCustomerInput input, CancellationToken ct)
    {
        var data = Validate(input.Name, input.Email, input.Mobile);
        var customer = new ContextCustomer
        {
            PersonalOwnerId = actor,
            RegisteredById = actor,
            Name = data.Name,
            Email = data.Email,
            Mobile = data.Mobile
        };
        db.ContextCustomers.Add(customer);
        Audit(actor, null, "ClienteContextual.Criado", customer.Id);
        await db.SaveChangesAsync(ct);
        await reviews.DetectAsync(customer, actor, ct);
        await db.SaveChangesAsync(ct);
        return ContextCustomerDto.From(customer);
    }

    public Task<ContextCustomerDto> PersonalUpdateAsync(Guid actor, Guid id, UpdateContextCustomerInput input, CancellationToken ct) =>
        InTransactionAsync(() => PersonalUpdateCoreAsync(actor, id, input, ct), ct);

    private async Task<ContextCustomerDto> PersonalUpdateCoreAsync(Guid actor, Guid id, UpdateContextCustomerInput input, CancellationToken ct)
    {
        var data = Validate(input.Name, input.Email, input.Mobile);
        var requested = await db.ContextCustomers.SingleOrDefaultAsync(x => x.Id == id && x.PersonalOwnerId == actor, ct)
            ?? throw BusinessException.NotFound();
        var currentId = await CustomerIdentityResolver.ResolveAsync(db, requested.Id, actor, null, ct);
        var customer = currentId == requested.Id ? requested : await db.ContextCustomers.SingleOrDefaultAsync(x =>
            x.Id == currentId && x.PersonalOwnerId == actor, ct) ?? throw BusinessException.NotFound();
        if (customer.Email != data.Email)
            await notifications.CustomerEmailChangedAsync(customer.Id, data.Email, ct);
        Apply(customer, data, input.Active ?? throw BusinessException.Invalid());
        Audit(actor, null, "ClienteContextual.Atualizado", id);
        await SaveCustomerUpdate(ct);
        await reviews.DetectAsync(customer, actor, ct);
        await db.SaveChangesAsync(ct);
        return ContextCustomerDto.From(customer);
    }

    public async Task<IReadOnlyList<ContextCustomerDto>> CompanyListAsync(Guid actor, Guid companyId, CancellationToken ct)
    {
        var canManage = await CanManageAsync(actor, companyId, ct);
        return await ListAsync(CompanyCustomers(actor, companyId, canManage), ct);
    }

    public async Task<ContextCustomerDto> CompanyGetAsync(Guid actor, Guid companyId, Guid id, CancellationToken ct)
    {
        var canManage = await CanManageAsync(actor, companyId, ct);
        _ = await db.ContextCustomers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id &&
            x.CompanyId == companyId, ct) ?? throw BusinessException.NotFound();
        var currentId = await CustomerIdentityResolver.ResolveAsync(db, id, null, companyId, ct);
        return await GetAsync(CompanyCustomers(actor, companyId, canManage), currentId, ct);
    }

    public Task<ContextCustomerDto> CompanyCreateAsync(Guid actor, Guid companyId, CreateContextCustomerInput input, CancellationToken ct) =>
        InTransactionAsync(() => CompanyCreateCoreAsync(actor, companyId, input, ct), ct);

    private async Task<ContextCustomerDto> CompanyCreateCoreAsync(Guid actor, Guid companyId, CreateContextCustomerInput input, CancellationToken ct)
    {
        var company = await companies.GetAsync(actor, companyId, ct);
        if (company.ProprietarioId != actor &&
            !await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.ClientesGerir, ct) &&
            !await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == companyId && x.UsuarioId == actor &&
                x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo, ct))
            throw BusinessException.NotFound();
        if (!company.OperacaoHabilitada)
            throw new BusinessException(409, "ASSINATURA_INATIVA", "A empresa precisa de assinatura ou piloto ativo para cadastrar clientes.");
        var data = Validate(input.Name, input.Email, input.Mobile);
        var customer = new ContextCustomer
        {
            CompanyId = companyId,
            RegisteredById = actor,
            Name = data.Name,
            Email = data.Email,
            Mobile = data.Mobile
        };
        db.ContextCustomers.Add(customer);
        Audit(actor, companyId, "ClienteContextual.Criado", customer.Id);
        await db.SaveChangesAsync(ct);
        await reviews.DetectAsync(customer, actor, ct);
        await db.SaveChangesAsync(ct);
        return ContextCustomerDto.From(customer);
    }

    public Task<ContextCustomerDto> CompanyUpdateAsync(Guid actor, Guid companyId, Guid id, UpdateContextCustomerInput input, CancellationToken ct) =>
        InTransactionAsync(() => CompanyUpdateCoreAsync(actor, companyId, id, input, ct), ct);

    private async Task<ContextCustomerDto> CompanyUpdateCoreAsync(Guid actor, Guid companyId, Guid id, UpdateContextCustomerInput input, CancellationToken ct)
    {
        var company = await companies.GetAsync(actor, companyId, ct);
        if (!await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.ClientesGerir, ct))
            throw BusinessException.NotFound();
        if (!company.OperacaoHabilitada)
            throw new BusinessException(409, "ASSINATURA_INATIVA", "A empresa precisa de assinatura ou piloto ativo para alterar clientes.");
        var data = Validate(input.Name, input.Email, input.Mobile);
        var requested = await db.ContextCustomers.SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == companyId, ct)
            ?? throw BusinessException.NotFound();
        var currentId = await CustomerIdentityResolver.ResolveAsync(db, requested.Id, null, companyId, ct);
        var customer = currentId == requested.Id ? requested : await db.ContextCustomers.SingleOrDefaultAsync(x =>
            x.Id == currentId && x.CompanyId == companyId, ct) ?? throw BusinessException.NotFound();
        if (customer.Email != data.Email)
            await notifications.CustomerEmailChangedAsync(customer.Id, data.Email, ct);
        Apply(customer, data, input.Active ?? throw BusinessException.Invalid());
        Audit(actor, companyId, "ClienteContextual.Atualizado", id);
        await SaveCustomerUpdate(ct);
        await reviews.DetectAsync(customer, actor, ct);
        await db.SaveChangesAsync(ct);
        return ContextCustomerDto.From(customer);
    }

    private async Task<ContextCustomerDto> InTransactionAsync(Func<Task<ContextCustomerDto>> operation,
        CancellationToken ct)
    {
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        try
        {
            var result = await operation();
            if (transaction is not null) await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "O cadastro ou uma revisão mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException) return true;
            if (current is PostgresException postgres && postgres.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or
                PostgresErrorCodes.UniqueViolation) return true;
        }
        return false;
    }

    private async Task SaveCustomerUpdate(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "O cadastro ou uma comunicação mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    private async Task<bool> CanManageAsync(Guid actor, Guid companyId, CancellationToken ct)
    {
        await companies.GetAsync(actor, companyId, ct);
        return await companies.HasPermissionAsync(actor, companyId, FuncoesEmpresa.ClientesGerir, ct);
    }

    private IQueryable<ContextCustomer> CompanyCustomers(Guid actor, Guid companyId, bool canManage) =>
        db.ContextCustomers.Where(x => x.CompanyId == companyId &&
            !db.CustomerIdentityMergeMembers.Any(m => m.CustomerId == x.Id && m.Role == CustomerIdentityMergeRole.Source) &&
            (canManage || db.ContextBookings.Any(b => b.CompanyId == companyId &&
                b.IdentityCustomerId == x.Id && b.ProfessionalId == actor) ||
             x.RegisteredById == actor && !db.ContextBookings.Any(b => b.CompanyId == companyId &&
                 b.IdentityCustomerId == x.Id)));

    private static async Task<IReadOnlyList<ContextCustomerDto>> ListAsync(IQueryable<ContextCustomer> query, CancellationToken ct) =>
        await query.AsNoTracking().OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Select(ContextCustomerDto.Projection).ToListAsync(ct);

    private static async Task<ContextCustomerDto> GetAsync(IQueryable<ContextCustomer> query, Guid id, CancellationToken ct) =>
        await query.AsNoTracking().Where(x => x.Id == id)
            .Select(ContextCustomerDto.Projection).SingleOrDefaultAsync(ct)
            ?? throw BusinessException.NotFound();

    private static (string Name, string Email, string Mobile) Validate(string name, string email, string mobile)
    {
        var cleanName = InputText.Required(name, 150);
        var cleanEmail = InputText.Required(email, 256).ToLowerInvariant();
        if (!new EmailAddressAttribute().IsValid(cleanEmail)) throw BusinessException.Invalid();
        return (cleanName, cleanEmail, InputText.Required(mobile, 30));
    }

    private static void Apply(ContextCustomer customer, (string Name, string Email, string Mobile) data, bool active)
    {
        customer.Name = data.Name;
        customer.Email = data.Email;
        customer.Mobile = data.Mobile;
        customer.Active = active;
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
}
