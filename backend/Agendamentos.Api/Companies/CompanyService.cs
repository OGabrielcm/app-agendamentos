using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Companies;

public sealed record CriarEmpresaInput(string Nome);
public sealed record EmpresaDto(Guid Id, string Nome, Guid ProprietarioId, int LimiteEspacos, bool AssinaturaAtiva, string Acesso, string ModoCatalogo, bool PilotoAtivo = false, bool PodeGerirEspacos = false, bool PodeGerirCatalogo = false, bool PodeGerirAgenda = false, bool VinculoProfissional = false, bool PodeGerirClientes = false, bool? EffectiveOperationEnabled = null)
{
    public bool OperacaoHabilitada => EffectiveOperationEnabled ?? CompanyAccess.Enabled(AssinaturaAtiva, PilotoAtivo);
}
public sealed record EspacoDto(Guid Id, string Nome, bool Ativo);
public sealed record CriarEspacoInput(string Nome);
public sealed record AtualizarEspacoInput(string Nome, bool? Ativo);
public sealed record VinculoDto(Guid Id, Guid UsuarioId, string Papel, string Estado, IReadOnlyList<string> Funcoes, string Nome);
public sealed record AlterarPermissaoInput(bool? Conceder);
public sealed record AlterarModoCatalogoInput(string ModoCatalogo);
public sealed record CompanyBookingSettingsDto(bool AllowCustomerOverlap, int CancellationNoticeHours);
public sealed record UpdateCompanyBookingSettingsInput(bool? AllowCustomerOverlap, int? CancellationNoticeHours);

public static class FuncoesEmpresa
{
    public const string AgendaCompletaLer = "AgendaCompletaLer";
    public const string AgendaGerir = "AgendaGerir";
    public const string ClientesGerir = "ClientesGerir";
    public const string EspacosGerir = "EspacosGerir";
    public const string CatalogoGerir = "CatalogoGerir";
    public const string FinanceiroDashboardLer = "FinanceiroDashboardLer";
    public const string FinanceiroPagamentosConfirmar = "FinanceiroPagamentosConfirmar";
    public const string FinanceiroDespesasGerir = "FinanceiroDespesasGerir";
    public const string FinanceiroRelatoriosExportar = "FinanceiroRelatoriosExportar";
    public static readonly IReadOnlySet<string> Delegaveis = new HashSet<string>(StringComparer.Ordinal)
    {
        AgendaCompletaLer, AgendaGerir, ClientesGerir, EspacosGerir, CatalogoGerir,
        FinanceiroDashboardLer, FinanceiroPagamentosConfirmar,
        FinanceiroDespesasGerir, FinanceiroRelatoriosExportar
    };
    public static readonly IReadOnlySet<string> AtendentePadrao = new HashSet<string>(StringComparer.Ordinal)
    {
        AgendaCompletaLer, AgendaGerir, ClientesGerir
    };
}

// A propriedade e o vínculo ativo delimitam o acesso a cada empresa.
public sealed class CompanyService(AppDbContext db, TimeProvider clock)
{
    public async Task<IReadOnlyList<EmpresaDto>> ListAsync(Guid actor, CancellationToken ct)
    {
        var owned = await db.Empresas.AsNoTracking().Where(x => x.ProprietarioId == actor)
            .Select(x => new EmpresaDto(x.Id, x.Nome, x.ProprietarioId, x.LimiteEspacos,
                x.AssinaturaAtiva, "Proprietario", x.ModoCatalogo.ToString(), x.PilotoAtivo,
                true, true, true, db.VinculosEmpresa.Any(v => v.EmpresaId == x.Id &&
                    v.UsuarioId == actor && v.Estado == EstadoVinculo.Ativo &&
                    v.Papel == PapelVinculo.Profissional), true))
            .ToListAsync(ct);
        var linked = await db.VinculosEmpresa.AsNoTracking().Where(x => x.UsuarioId == actor && x.Estado == EstadoVinculo.Ativo && x.Empresa.ProprietarioId != actor)
            .Select(x => new EmpresaDto(x.EmpresaId, x.Empresa.Nome, x.Empresa.ProprietarioId, x.Empresa.LimiteEspacos,
                x.Empresa.AssinaturaAtiva, x.Papel.ToString(), x.Empresa.ModoCatalogo.ToString(), x.Empresa.PilotoAtivo,
                db.PermissoesVinculo.Any(p => p.VinculoId == x.Id && p.Funcao == FuncoesEmpresa.EspacosGerir && p.Permitida),
                db.PermissoesVinculo.Any(p => p.VinculoId == x.Id && p.Funcao == FuncoesEmpresa.CatalogoGerir && p.Permitida),
                db.PermissoesVinculo.Any(p => p.VinculoId == x.Id && p.Funcao == FuncoesEmpresa.AgendaGerir && p.Permitida) ||
                x.Papel == PapelVinculo.Atendente && !db.PermissoesVinculo.Any(p => p.VinculoId == x.Id &&
                    p.Funcao == FuncoesEmpresa.AgendaGerir && !p.Permitida),
                x.Papel == PapelVinculo.Profissional,
                db.PermissoesVinculo.Any(p => p.VinculoId == x.Id && p.Funcao == FuncoesEmpresa.ClientesGerir && p.Permitida) ||
                x.Papel == PapelVinculo.Atendente && !db.PermissoesVinculo.Any(p => p.VinculoId == x.Id &&
                    p.Funcao == FuncoesEmpresa.ClientesGerir && !p.Permitida)))
            .ToListAsync(ct);
        var result = owned.Concat(linked).ToArray();
        var ids = result.Select(x => x.Id).ToArray();
        var cycles = await db.Set<SubscriptionPaidCycle>().AsNoTracking()
            .Where(x => x.CompanyId != null && ids.Contains(x.CompanyId.Value)).ToArrayAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var activeCounts = await db.EspacosEmpresa.AsNoTracking().Where(x => ids.Contains(x.EmpresaId) && x.Ativo)
            .GroupBy(x => x.EmpresaId).Select(x => new { CompanyId = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.CompanyId, x => x.Count, ct);
        return result.Select(company =>
        {
            var contextCycles = cycles.Where(x => x.CompanyId == company.Id).ToArray();
            return company with
            {
                LimiteEspacos = PlanEntitlementService.Active(contextCycles, now)?.SpaceLimit ?? company.LimiteEspacos,
                EffectiveOperationEnabled = PlanEntitlementService.Operational(company.PilotoAtivo, contextCycles, now) &&
                    activeCounts.GetValueOrDefault(company.Id) <=
                        (PlanEntitlementService.Active(contextCycles, now)?.SpaceLimit ?? company.LimiteEspacos)
            };
        }).ToArray();
    }

    public async Task<EmpresaDto> CreateAsync(Guid actor, CriarEmpresaInput input, CancellationToken ct)
    {
        var name = InputText.Required(input.Nome, 150);
        if (!await db.Users.AnyAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct))
            throw BusinessException.Forbidden();
        var company = new Empresa { Nome = name, ProprietarioId = actor };
        db.Empresas.Add(company);
        Audit(actor, company.Id, "Empresa.Criada", company.Id);
        await db.SaveChangesAsync(ct);
        return new(company.Id, company.Nome, actor, company.LimiteEspacos, company.AssinaturaAtiva, "Proprietario", company.ModoCatalogo.ToString(), company.PilotoAtivo, true, true, true, false, true);
    }

    public async Task<EmpresaDto> GetAsync(Guid actor, Guid companyId, CancellationToken ct)
    {
        var company = await db.Empresas.AsNoTracking().SingleOrDefaultAsync(x => x.Id == companyId, ct) ?? throw BusinessException.NotFound();
        if (company.ProprietarioId != actor && !await ActiveMember(companyId, actor, ct)) throw BusinessException.NotFound();
        var access = company.ProprietarioId == actor ? "Proprietario" :
            (await db.VinculosEmpresa.AsNoTracking().Where(x => x.EmpresaId == companyId && x.UsuarioId == actor)
                .Select(x => x.Papel).SingleAsync(ct)).ToString();
        return new(company.Id, company.Nome, company.ProprietarioId,
            await PlanEntitlementPolicy.CompanySpaceLimitAsync(db, company, clock.GetUtcNow().UtcDateTime, ct), company.AssinaturaAtiva, access, company.ModoCatalogo.ToString(), company.PilotoAtivo,
            await HasPermissionAsync(actor, companyId, FuncoesEmpresa.EspacosGerir, ct),
            await HasPermissionAsync(actor, companyId, FuncoesEmpresa.CatalogoGerir, ct),
            await HasPermissionAsync(actor, companyId, FuncoesEmpresa.AgendaGerir, ct),
            access == "Profissional" || await db.VinculosEmpresa.AnyAsync(x =>
                x.EmpresaId == companyId && x.UsuarioId == actor &&
                x.Estado == EstadoVinculo.Ativo && x.Papel == PapelVinculo.Profissional, ct),
            await HasPermissionAsync(actor, companyId, FuncoesEmpresa.ClientesGerir, ct),
            await PlanEntitlementPolicy.CompanyOperationEnabledAsync(db, company, clock.GetUtcNow().UtcDateTime, ct));
    }

    public async Task<IReadOnlyList<EspacoDto>> SpacesAsync(Guid actor, Guid companyId, CancellationToken ct)
    {
        await GetAsync(actor, companyId, ct);
        return await db.EspacosEmpresa.AsNoTracking().Where(x => x.EmpresaId == companyId)
            .OrderBy(x => x.Nome).Select(x => new EspacoDto(x.Id, x.Nome, x.Ativo)).ToListAsync(ct);
    }

    public async Task<EspacoDto> AddSpaceAsync(Guid actor, Guid companyId, CriarEspacoInput input, CancellationToken ct)
    {
        var name = InputText.Required(input.Nome, 150);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var company = await db.Empresas.SingleOrDefaultAsync(x => x.Id == companyId, ct)
                ?? throw BusinessException.NotFound();
            if (!await HasPermissionAsync(actor, companyId, FuncoesEmpresa.EspacosGerir, ct))
                throw BusinessException.NotFound();
            if (await db.EspacosEmpresa.CountAsync(x => x.EmpresaId == companyId && x.Ativo, ct) >= await PlanEntitlementPolicy.CompanySpaceLimitAsync(db, company, clock.GetUtcNow().UtcDateTime, ct))
                throw new BusinessException(409, "LIMITE_ESPACOS", "O plano atual não permite mais espaços ativos.");
            var space = new EspacoEmpresa { EmpresaId = companyId, Nome = name };
            db.EspacosEmpresa.Add(space);
            Audit(actor, companyId, "Espaco.Criado", space.Id);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new(space.Id, space.Nome, space.Ativo);
        }
        catch (Exception error) when (Postgres(error)?.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR", "A capacidade mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    public async Task<EspacoDto> UpdateSpaceAsync(Guid actor, Guid companyId, Guid spaceId,
        AtualizarEspacoInput input, CancellationToken ct)
    {
        var name = InputText.Required(input.Nome, 150);
        var active = input.Ativo ?? throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var company = await db.Empresas.SingleOrDefaultAsync(x => x.Id == companyId, ct)
                ?? throw BusinessException.NotFound();
            if (!await HasPermissionAsync(actor, companyId, FuncoesEmpresa.EspacosGerir, ct))
                throw BusinessException.NotFound();
            var space = await db.EspacosEmpresa.SingleOrDefaultAsync(x => x.Id == spaceId && x.EmpresaId == companyId, ct)
                ?? throw BusinessException.NotFound();
            if (space.Ativo != active)
            {
                if (active)
                {
                    if (await db.EspacosEmpresa.CountAsync(x => x.EmpresaId == companyId && x.Ativo, ct) >= await PlanEntitlementPolicy.CompanySpaceLimitAsync(db, company, clock.GetUtcNow().UtcDateTime, ct))
                        throw new BusinessException(409, "LIMITE_ESPACOS", "O plano atual não permite mais espaços ativos.");
                }
                else
                {
                    var now = clock.GetUtcNow().UtcDateTime;
                    if (await db.ContextBookings.AnyAsync(x => x.CompanyId == companyId && x.SpaceId == spaceId &&
                        x.Status == ContextBookingStatus.Agendado && x.EndsAtUtc > now, ct) ||
                        await db.ContractedPeriods.AnyAsync(x => x.SpaceId == spaceId &&
                            (x.Invitation.Status == InvitationStatus.Pending && x.Invitation.ExpiresAtUtc > now ||
                             x.Invitation.Status == InvitationStatus.Accepted &&
                             db.VinculosEmpresa.Any(v => v.AcceptedInvitationId == x.InvitationId &&
                                 v.Estado == EstadoVinculo.Ativo)), ct))
                        throw new BusinessException(409, "ESPACO_COMPROMETIDO",
                            "Este espaço possui atendimento futuro, convite vigente ou período contratado ativo.");
                }
            }
            if (space.Nome != name || space.Ativo != active)
            {
                space.Nome = name;
                space.Ativo = active;
                Audit(actor, companyId, "Espaco.Alterado", spaceId);
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
            return new(space.Id, space.Nome, space.Ativo);
        }
        catch (Exception error) when (Postgres(error)?.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR", "O espaço mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    public async Task<IReadOnlyList<VinculoDto>> MembersAsync(Guid actor, Guid companyId, CancellationToken ct)
    {
        await Owner(companyId, actor, ct);
        var members = await db.VinculosEmpresa.AsNoTracking().Include(x => x.Usuario).Where(x => x.EmpresaId == companyId)
            .OrderBy(x => x.Usuario.Nome).ToListAsync(ct);
        var ids = members.Select(x => x.Id).ToArray();
        var grants = await db.PermissoesVinculo.AsNoTracking().Where(x => ids.Contains(x.VinculoId)).ToListAsync(ct);
        return members.Select(x => new VinculoDto(x.Id, x.UsuarioId, x.Papel.ToString(), x.Estado.ToString(),
            x.Estado == EstadoVinculo.Ativo
                ? EffectiveFunctions(x.Papel, grants.Where(g => g.VinculoId == x.Id))
                : [], x.Usuario.Nome)).ToArray();
    }

    public async Task<VinculoDto> SetPermissionAsync(Guid actor, Guid companyId, Guid membershipId, string function, bool grant, CancellationToken ct)
    {
        if (!FuncoesEmpresa.Delegaveis.Contains(function)) throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await Owner(companyId, actor, ct);
            var member = await db.VinculosEmpresa.Include(x => x.Usuario).SingleOrDefaultAsync(x => x.Id == membershipId && x.EmpresaId == companyId && x.Estado == EstadoVinculo.Ativo, ct)
                ?? throw BusinessException.NotFound();
            var existing = await db.PermissoesVinculo.SingleOrDefaultAsync(x => x.VinculoId == membershipId && x.Funcao == function, ct);
            var defaultGrant = member.Papel == PapelVinculo.Atendente &&
                FuncoesEmpresa.AtendentePadrao.Contains(function);
            var previouslyGranted = existing?.Permitida ?? defaultGrant;
            if (grant == defaultGrant && existing is not null)
            {
                db.PermissoesVinculo.Remove(existing);
            }
            else if (grant != defaultGrant && existing is null)
            {
                db.PermissoesVinculo.Add(new()
                {
                    VinculoId = membershipId,
                    Funcao = function,
                    Permitida = grant,
                    ConcedidaPorId = actor,
                    ConcedidaEm = clock.GetUtcNow().UtcDateTime
                });
            }
            else if (grant != defaultGrant && existing is not null && existing.Permitida != grant)
            {
                existing.Permitida = grant;
                existing.ConcedidaPorId = actor;
                existing.ConcedidaEm = clock.GetUtcNow().UtcDateTime;
            }
            if (previouslyGranted != grant)
                Audit(actor, companyId, (grant ? "Permissao.Concedida." : "Permissao.Revogada.") + function, membershipId);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            var overrides = await db.PermissoesVinculo.AsNoTracking()
                .Where(x => x.VinculoId == membershipId).ToArrayAsync(ct);
            return new(member.Id, member.UsuarioId, member.Papel.ToString(), member.Estado.ToString(),
                EffectiveFunctions(member.Papel, overrides), member.Usuario.Nome);
        }
        catch (Exception error) when (Postgres(error)?.SqlState is PostgresErrorCodes.SerializationFailure or
            PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR", "A permissão mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    public async Task<bool> HasPermissionAsync(Guid actor, Guid companyId, string function, CancellationToken ct)
    {
        if (!FuncoesEmpresa.Delegaveis.Contains(function)) return false;
        if (await db.Empresas.AnyAsync(x => x.Id == companyId && x.ProprietarioId == actor, ct)) return true;
        var member = await db.VinculosEmpresa.AsNoTracking()
            .Where(x => x.EmpresaId == companyId && x.UsuarioId == actor && x.Estado == EstadoVinculo.Ativo)
            .Select(x => new { x.Id, x.Papel }).SingleOrDefaultAsync(ct);
        if (member is null) return false;
        var overrideValue = await db.PermissoesVinculo.AsNoTracking()
            .Where(x => x.VinculoId == member.Id && x.Funcao == function)
            .Select(x => (bool?)x.Permitida).SingleOrDefaultAsync(ct);
        return overrideValue ?? (member.Papel == PapelVinculo.Atendente &&
            FuncoesEmpresa.AtendentePadrao.Contains(function));
    }

    private static string[] EffectiveFunctions(PapelVinculo role, IEnumerable<PermissaoVinculo> overrides)
    {
        var effective = role == PapelVinculo.Atendente
            ? new HashSet<string>(FuncoesEmpresa.AtendentePadrao, StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        foreach (var permission in overrides)
        {
            if (permission.Permitida) effective.Add(permission.Funcao);
            else effective.Remove(permission.Funcao);
        }
        return effective.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    public async Task<EmpresaDto> SetCatalogModeAsync(Guid actor, Guid companyId, AlterarModoCatalogoInput input, CancellationToken ct)
    {
        if (!Enum.TryParse<ModoCatalogo>(input.ModoCatalogo, true, out var mode) ||
            !Enum.IsDefined(mode) ||
            !string.Equals(input.ModoCatalogo, mode.ToString(), StringComparison.OrdinalIgnoreCase))
            throw BusinessException.Invalid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var company = await db.Empresas.SingleOrDefaultAsync(x => x.Id == companyId, ct)
                ?? throw BusinessException.NotFound();
            if (!await HasPermissionAsync(actor, companyId, FuncoesEmpresa.CatalogoGerir, ct))
                throw BusinessException.NotFound();
            if (company.ModoCatalogo != mode)
            {
                if (await db.ContextServices.AnyAsync(x => x.CompanyId == companyId, ct))
                    throw new BusinessException(409, "CATALOGO_COM_SERVICOS",
                        "Resolva os serviços existentes antes de mudar o modelo de catálogo.");
                company.ModoCatalogo = mode;
                Audit(actor, companyId, "Catalogo.ModoAlterado", companyId);
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
            return await GetAsync(actor, companyId, ct);
        }
        catch (Exception error) when (Postgres(error)?.SqlState is PostgresErrorCodes.SerializationFailure or
            PostgresErrorCodes.DeadlockDetected)
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR", "O catálogo mudou ao mesmo tempo. Atualize e tente novamente.");
        }
    }

    public async Task<CompanyBookingSettingsDto> BookingSettingsAsync(Guid actor, Guid companyId, CancellationToken ct)
    {
        await GetAsync(actor, companyId, ct);
        return await db.Empresas.Where(x => x.Id == companyId)
            .Select(x => new CompanyBookingSettingsDto(x.AllowCustomerOverlap, x.CancellationNoticeHours))
            .SingleAsync(ct);
    }

    public async Task<CompanyBookingSettingsDto> SetBookingSettingsAsync(Guid actor, Guid companyId,
        UpdateCompanyBookingSettingsInput input, CancellationToken ct)
    {
        var allow = input.AllowCustomerOverlap ?? throw BusinessException.Invalid();
        var hours = input.CancellationNoticeHours ?? throw BusinessException.Invalid();
        if (hours is < 0 or > 168) throw BusinessException.Invalid();
        var company = await Owner(companyId, actor, ct);
        if (company.AllowCustomerOverlap != allow || company.CancellationNoticeHours != hours)
        {
            company.AllowCustomerOverlap = allow;
            company.CancellationNoticeHours = hours;
            Audit(actor, companyId, "AgendaEmpresa.ConfiguracaoAlterada", companyId);
            await db.SaveChangesAsync(ct);
        }
        return new(allow, hours);
    }

    private async Task<Empresa> Owner(Guid companyId, Guid actor, CancellationToken ct) =>
        await db.Empresas.SingleOrDefaultAsync(x => x.Id == companyId && x.ProprietarioId == actor, ct)
            ?? throw BusinessException.NotFound();

    private Task<bool> ActiveMember(Guid companyId, Guid actor, CancellationToken ct) =>
        db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == companyId && x.UsuarioId == actor && x.Estado == EstadoVinculo.Ativo, ct);

    private void Audit(Guid actor, Guid company, string action, Guid resource) =>
        db.AuditEvents.Add(new AuditEvent
        {
            ActorId = actor,
            EmpresaId = company,
            Action = action,
            ResourceId = resource,
            OccurredAt = clock.GetUtcNow().UtcDateTime
        });

    private static PostgresException? Postgres(Exception e)
    {
        for (Exception? current = e; current is not null; current = current.InnerException)
            if (current is PostgresException postgres) return postgres;
        return null;
    }
}
