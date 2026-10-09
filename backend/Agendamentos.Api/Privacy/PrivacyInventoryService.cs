using System.Data;
using System.Linq.Expressions;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Communications;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Finance;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Privacy;

public sealed class PrivacyInventoryService(IDbContextFactory<AppDbContext> factory, TimeProvider clock)
{
    public const int ReferenceLimit = 1_000;
    private const string Policy = "pendente_politica";
    private const string Minimal = "preservacao_minima_a_definir";
    private const string Resolve = "resolver_antes";
    private const string Revoke = "revogar_na_execucao";

    public async Task<PrivacyInventoryPreview> GetAsync(PersonalExportCredential credential, Guid? companyId,
        CancellationToken ct)
    {
        PrivacyInventoryPreview result;
        await using (var db = await factory.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await VerifyAsync(db, credential, companyId, ct);
            var now = clock.GetUtcNow();
            var counts = companyId is Guid company
                ? await CompanyCountsAsync(db, company, ct)
                : await AccountCountsAsync(db, credential.Actor, now.UtcDateTime, ct);
            var references = await ReferencesAsync(db, credential.Actor, companyId, ct);
            result = new(1, companyId is null ? "conta" : "empresa", companyId ?? credential.Actor,
                now, true, false, "indeterminada", counts, Blockers(counts), Dependencies(), references);
            await transaction.CommitAsync(ct);
        }
        await using var check = await factory.CreateDbContextAsync(ct);
        await using var current = await check.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await check.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
        await VerifyAsync(check, credential, companyId, ct);
        await current.CommitAsync(ct);
        ct.ThrowIfCancellationRequested();
        return result;
    }

    private async Task VerifyAsync(AppDbContext db, PersonalExportCredential credential, Guid? companyId,
        CancellationToken ct)
    {
        var account = await db.Users.AsNoTracking().Where(x => x.Id == credential.Actor)
            .Select(x => new { x.AccessEnabled, x.PendingInvitation, x.SecurityStamp, x.CanManageUsers }).SingleOrDefaultAsync(ct);
        var now = clock.GetUtcNow();
        if (account is null || !account.AccessEnabled || account.PendingInvitation ||
            account.SecurityStamp != credential.SecurityStamp || account.CanManageUsers != credential.CanManageUsers ||
            credential.ExpiresAtUnixSeconds is long expiry && expiry <= now.ToUnixTimeSeconds())
            throw PersonalExportCredential.Unauthorized();
        if (credential.SessionId is Guid sid && !await db.BrowserSessions.AsNoTracking().AnyAsync(x =>
            x.Id == sid && x.UserId == credential.Actor && x.RevokedAt == null && x.ExpiresAt > now.UtcDateTime &&
            x.SecurityStamp == account.SecurityStamp, ct)) throw PersonalExportCredential.Unauthorized();
        if (companyId is Guid company && !await db.Empresas.AsNoTracking().AnyAsync(x =>
            x.Id == company && x.ProprietarioId == credential.Actor, ct)) throw BusinessException.NotFound();
    }

    private static async Task<List<PrivacyInventoryCount>> AccountCountsAsync(AppDbContext db, Guid actor,
        DateTime now, CancellationToken ct)
    {
        var counts = new List<PrivacyInventoryCount>();
        await Add(counts, db.Users.Where(x => x.Id == actor), "perfil", "Identificação e contato de acesso da própria conta.", Policy, ct);
        await Add(counts, db.BrowserSessions.Where(x => x.UserId == actor), "sessoes", "Sessões de acesso da conta.", Revoke, ct,
            x => x.RevokedAt == null && x.ExpiresAt > now && x.SecurityStamp == x.User.SecurityStamp);
        await Add(counts, db.AccountLinks.Where(x => x.UserId == actor), "links_acesso", "Convites de conta e links de acesso.", Revoke, ct,
            x => x.UsedAt == null && x.ExpiresAt > now && x.SecurityStamp == x.User.SecurityStamp);
        await Add(counts, db.ContextCustomers.Where(x => x.PersonalOwnerId == actor), "clientes_particulares", "Cadastros da atividade particular.", Policy, ct);
        await Add(counts, db.ContextServices.Where(x => x.PersonalOwnerId == actor), "servicos_particulares", "Catálogo particular.", Policy, ct);
        await Add(counts, db.ContextBookingSettings.Where(x => x.UserId == actor), "preferencias_particulares", "Preferências da agenda particular.", Policy, ct);
        var bookings = db.ContextBookings.Where(x => x.PersonalOwnerId == actor);
        await Add(counts, bookings, "reservas_particulares", "Atendimentos particulares e seu histórico.", Resolve, ct,
            x => x.Status == ContextBookingStatus.Agendado);
        await Add(counts, bookings.Where(x => x.SeriesId != null).Select(x => x.SeriesId).Distinct(), "series_particulares", "Referências de recorrência particular.", Policy, ct);
        await Add(counts, db.BookingChangeProposals.Where(x => x.PersonalOwnerId == actor), "propostas_particulares", "Propostas particulares e decisões.", Resolve, ct,
            x => x.Status == BookingProposalStatus.Pending);
        await Add(counts, db.CustomerDuplicateReviews.Where(x => x.PersonalOwnerId == actor), "revisoes_particulares", "Revisões de cadastros particulares.", Policy, ct,
            x => x.Status == CustomerDuplicateReviewStatus.Pending);
        await Add(counts, db.NotificationJobs.Where(x => x.PersonalOwnerId == actor), "comunicacoes_particulares", "Fila e conteúdo das comunicações locais particulares.", Policy, ct,
            x => x.Status == NotificationStatus.Queued || x.Status == NotificationStatus.Failed);
        await Add(counts, db.LocalInboxEntries.Where(x => x.Job.PersonalOwnerId == actor), "capturas_particulares", "Capturas locais de comunicação particular.", Policy, ct);
        await Add(counts, db.Empresas.Where(x => x.ProprietarioId == actor), "empresas_proprias", "Propriedade empresarial que precisa de fluxo distinto.", Resolve, ct);
        await Add(counts, db.VinculosEmpresa.Where(x => x.UsuarioId == actor), "vinculos", "Função e período dos vínculos próprios.", Resolve, ct,
            x => x.Estado != EstadoVinculo.Encerrado);
        await Add(counts, db.CompanyInvitations.Where(x => x.InviteeId == actor), "convites_recebidos", "Histórico e pendências dos convites recebidos.", Resolve, ct,
            x => x.Status == InvitationStatus.Pending);
        await Add(counts, db.ContractedPeriods.Where(x => x.Invitation.InviteeId == actor), "acordos_vinculo", "Períodos de todos os convites próprios, inclusive histórico.", Minimal, ct);
        await Add(counts, db.MembershipExitRequests.Where(x => x.Membership.UsuarioId == actor), "pedidos_saida", "Pedidos e decisões de saída dos vínculos próprios.", Resolve, ct,
            x => x.Status == MembershipExitStatus.Pending || x.Status == MembershipExitStatus.Approved);
        await Add(counts, db.ContextServices.Where(x => x.CompanyId != null && x.ProfessionalOwnerId == actor), "servicos_profissionais", "Referências ao catálogo profissional empresarial próprio.", Minimal, ct);
        await Add(counts, db.ContextBookings.Where(x => x.CompanyId != null && x.ProfessionalId == actor), "reservas_profissionais", "Referência profissional nos atendimentos empresariais próprios.", Minimal, ct,
            x => x.Status == ContextBookingStatus.Agendado);
        await Add(counts, db.BookingChangeProposals.Where(x => x.CompanyId != null && (x.ProfessionalId == actor || x.OriginalProfessionalId == actor)), "propostas_profissionais", "Referência profissional nas propostas empresariais próprias.", Minimal, ct,
            x => x.Status == BookingProposalStatus.Pending);
        await Add(counts, db.ContextCustomers.Where(x => x.CompanyId != null && x.RegisteredById == actor), "autoria_clientes_empresa", "Autoria própria de cadastros empresariais.", Minimal, ct);
        await Add(counts, db.CustomerDuplicateReviews.Where(x => x.CompanyId != null && (x.InitialDetectedById == actor || x.DecidedById == actor)), "autoria_revisoes_empresa", "Autoria própria de revisões empresariais.", Minimal, ct);
        await Add(counts, db.PermissoesVinculo.Where(x => x.ConcedidaPorId == actor), "autoria_permissoes_empresa", "Autoria própria de concessões de permissões empresariais.", Minimal, ct);
        await Add(counts, db.MembershipExitRequests.Where(x => x.DecidedById == actor), "autoria_saidas_empresa", "Autoria própria das decisões de saída empresarial.", Minimal, ct);
        await Add(counts, db.Set<ManualBookingReceipt>().Where(x => x.ActorId == actor ||
            x.PersonalOwnerId == actor || x.FinancialOwnerUserId == actor || x.OriginalProfessionalId == actor),
            "recebimentos_manuais_f1", "Referências F1 por FK; autoria em caixa empresarial não indica titularidade individual.", Minimal, ct);
        await Add(counts, db.UserClaims.Where(x => x.UserId == actor).Select(x => x.UserId)
            .Concat(db.UserLogins.Where(x => x.UserId == actor).Select(x => x.UserId))
            .Concat(db.UserRoles.Where(x => x.UserId == actor).Select(x => x.UserId))
            .Concat(db.UserTokens.Where(x => x.UserId == actor).Select(x => x.UserId)),
            "referencias_identidade", "Claims, vínculos de função, logins e tokens de identidade; valores nunca são retornados.", Revoke, ct);
        await Add(counts, db.AuditEvents.Where(x => x.EmpresaId != null && x.ActorId == actor), "autoria_auditoria_empresa", "Autoria própria da auditoria empresarial, sem abrir seu conteúdo.", Minimal, ct);
        await Add(counts, db.AuditEvents.Where(x => x.EmpresaId == null && (x.ActorId == actor || x.ResourceId == actor)), "auditoria_conta", "Auditoria relacionada à própria conta fora de empresas.", Policy, ct);
        return counts;
    }

    private static async Task<List<PrivacyInventoryCount>> CompanyCountsAsync(AppDbContext db, Guid company, CancellationToken ct)
    {
        var counts = new List<PrivacyInventoryCount>();
        await Add(counts, db.Empresas.Where(x => x.Id == company), "empresa", "Identidade e configurações da mesma empresa.", Policy, ct);
        await Add(counts, db.EspacosEmpresa.Where(x => x.EmpresaId == company), "espacos", "Espaços e referências empresariais.", Policy, ct);
        await Add(counts, db.VinculosEmpresa.Where(x => x.EmpresaId == company), "vinculos", "Função e período de todos os vínculos empresariais.", Resolve, ct,
            x => x.Estado != EstadoVinculo.Encerrado);
        await Add(counts, db.PermissoesVinculo.Where(x => x.Vinculo.EmpresaId == company), "permissoes", "Permissões e autoria de concessão.", Minimal, ct);
        await Add(counts, db.CompanyInvitations.Where(x => x.CompanyId == company), "convites", "Histórico e pendências dos convites da empresa.", Resolve, ct,
            x => x.Status == InvitationStatus.Pending);
        await Add(counts, db.ContractedPeriods.Where(x => x.Invitation.CompanyId == company), "acordos_vinculo", "Períodos de todos os convites, inclusive histórico.", Minimal, ct);
        await Add(counts, db.MembershipExitRequests.Where(x => x.Membership.EmpresaId == company), "pedidos_saida", "Pedidos e decisões de saída.", Resolve, ct,
            x => x.Status == MembershipExitStatus.Pending || x.Status == MembershipExitStatus.Approved);
        await Add(counts, db.ContextCustomers.Where(x => x.CompanyId == company), "clientes", "Cadastros empresariais.", Policy, ct);
        await Add(counts, db.ContextServices.Where(x => x.CompanyId == company), "servicos", "Catálogo empresarial.", Policy, ct);
        var bookings = db.ContextBookings.Where(x => x.CompanyId == company);
        await Add(counts, bookings, "reservas", "Atendimentos empresariais e seu histórico.", Resolve, ct,
            x => x.Status == ContextBookingStatus.Agendado);
        await Add(counts, bookings.Where(x => x.SeriesId != null).Select(x => x.SeriesId).Distinct(), "series", "Referências de recorrência empresarial.", Policy, ct);
        await Add(counts, db.BookingChangeProposals.Where(x => x.CompanyId == company), "propostas", "Propostas empresariais e decisões.", Resolve, ct,
            x => x.Status == BookingProposalStatus.Pending);
        await Add(counts, db.CustomerDuplicateReviews.Where(x => x.CompanyId == company), "revisoes", "Revisões de clientes semelhantes.", Policy, ct,
            x => x.Status == CustomerDuplicateReviewStatus.Pending);
        await Add(counts, db.NotificationJobs.Where(x => x.CompanyId == company), "comunicacoes", "Fila e conteúdo das comunicações locais empresariais.", Policy, ct,
            x => x.Status == NotificationStatus.Queued || x.Status == NotificationStatus.Failed);
        await Add(counts, db.LocalInboxEntries.Where(x => x.Job.CompanyId == company), "capturas", "Capturas locais de comunicação empresarial.", Policy, ct);
        await Add(counts, db.Set<ManualBookingReceipt>().Where(x => x.CompanyId == company),
            "recebimentos_manuais_f1", "Confirmações F1 com origem registrada nesta empresa; somente quantidade.", Minimal, ct);
        await Add(counts, db.AuditEvents.Where(x => x.EmpresaId == company), "auditoria", "Alterações empresariais com autoria e data.", Minimal, ct);
        var authors = db.Empresas.Where(x => x.Id == company).Select(x => x.ProprietarioId)
            .Concat(db.VinculosEmpresa.Where(x => x.EmpresaId == company).Select(x => x.UsuarioId))
            .Concat(db.PermissoesVinculo.Where(x => x.Vinculo.EmpresaId == company).Select(x => x.ConcedidaPorId))
            .Concat(bookings.Select(x => x.ProfessionalId))
            .Concat(db.BookingChangeProposals.Where(x => x.CompanyId == company).Select(x => x.ProfessionalId))
            .Concat(db.BookingChangeProposals.Where(x => x.CompanyId == company).Select(x => x.OriginalProfessionalId))
            .Concat(db.ContextCustomers.Where(x => x.CompanyId == company).Select(x => x.RegisteredById))
            .Concat(db.CustomerDuplicateReviews.Where(x => x.CompanyId == company).Select(x => x.InitialDetectedById))
            .Concat(db.CustomerDuplicateReviews.Where(x => x.CompanyId == company && x.DecidedById != null).Select(x => x.DecidedById!.Value))
            .Concat(db.AuditEvents.Where(x => x.EmpresaId == company && x.ActorId != null).Select(x => x.ActorId!.Value))
            .Concat(db.MembershipExitRequests.Where(x => x.Membership.EmpresaId == company && x.DecidedById != null).Select(x => x.DecidedById!.Value)).Distinct();
        await Add(counts, authors, "autores_referenciados", "Pessoas referenciadas como profissionais, membros ou autores; preservação mínima ainda a definir.", Minimal, ct);
        return counts;
    }

    private static async Task Add<T>(List<PrivacyInventoryCount> counts, IQueryable<T> query, string category,
        string purpose, string action, CancellationToken ct, Expression<Func<T, bool>>? pending = null)
    {
        var total = await query.LongCountAsync(ct);
        long? scheduled = pending is null ? null : await query.LongCountAsync(pending, ct);
        counts.Add(new(category, total, scheduled, purpose, action));
    }

    private static async Task<IReadOnlyList<PrivacyInventoryReference>> ReferencesAsync(AppDbContext db, Guid actor,
        Guid? company, CancellationToken ct)
    {
        if (company is Guid id) return [new("empresa", id, null)];
        var owned = await db.Empresas.Where(x => x.ProprietarioId == actor).OrderBy(x => x.Id)
            .Select(x => new PrivacyInventoryReference("empresa_propria", x.Id, null)).Take(ReferenceLimit + 1).ToListAsync(ct);
        if (owned.Count > ReferenceLimit) throw TooLarge();
        var memberships = await db.VinculosEmpresa.Where(x => x.UsuarioId == actor).OrderBy(x => x.Id)
            .Select(x => new PrivacyInventoryReference("vinculo", x.Id, x.Estado.ToString()))
            .Take(ReferenceLimit - owned.Count + 1).ToListAsync(ct);
        if (owned.Count + memberships.Count > ReferenceLimit) throw TooLarge();
        return owned.Concat(memberships).ToArray();
    }

    private static IReadOnlyList<PrivacyInventoryBlocker> Blockers(IReadOnlyList<PrivacyInventoryCount> counts)
    {
        var blockers = new List<PrivacyInventoryBlocker>
        {
            new("FINANCEIRO_NAO_INTEGRADO", "F1 inclui somente a contagem de recebimentos manuais; inventário financeiro completo, dívida, assinatura, ciclo e renovação continuam sem verificação. Ausência desses fatos não significa dívida zero."),
            new("POLITICA_RETENCAO_INDEFINIDA", "Os prazos, finalidades, obrigações e destinos dos dados e backups precisam de política e estratégia aprovadas."),
            new("RESOLUCAO_AGENDA_NAO_INTEGRADA", "A resolução dos compromissos precisa ser integrada e revalidada antes de qualquer execução.")
        };
        void Pending(string code, string message, Func<PrivacyInventoryCount, bool> predicate, bool total = false)
        {
            var count = counts.Where(predicate).Sum(x => total ? x.Count : x.ScheduledCount ?? 0);
            if (count > 0) blockers.Add(new(code, message, count));
        }
        Pending("EMPRESAS_PROPRIAS", "Resolva a propriedade em fluxo empresarial distinto antes de excluir a conta.", x => x.Category == "empresas_proprias", true);
        Pending("VINCULOS_NAO_ENCERRADOS", "Há vínculos ativos ou pendentes que precisam ser resolvidos.", x => x.Category == "vinculos");
        Pending("ATENDIMENTOS_NAO_RESOLVIDOS", "Há atendimentos ainda agendados; passagem do horário não resolve o atendimento.", x => x.Category is "reservas" or "reservas_particulares" or "reservas_profissionais");
        Pending("PROPOSTAS_PENDENTES", "Há propostas ainda pendentes que precisam de resolução explícita.", x => x.Category is "propostas" or "propostas_particulares" or "propostas_profissionais");
        Pending("CONVITES_PENDENTES", "Há convites empresariais pendentes.", x => x.Category is "convites" or "convites_recebidos");
        Pending("SAIDAS_PENDENTES", "Há pedidos de saída pendentes ou aprovados ainda não concluídos.", x => x.Category == "pedidos_saida");
        return blockers;
    }

    private static IReadOnlyList<PrivacyInventoryDependency> Dependencies() =>
    [
        new("financeiro", "nao_integrada", "A coleção parcial F1 é contada sem avaliar saldo; inventário financeiro completo, dívida, assinatura, ciclo e renovação dependem de contratos e integrações próprios."),
        new("resolucao_agenda", "nao_integrada", "Resolução de atendimentos, propostas e vínculos depende do contrato da frente de agenda."),
        new("retencao", "nao_definida", "Política por finalidade, obrigação, acesso, prazo e ação ainda não foi definida."),
        new("backups", "nao_definida", "Backups externos não foram inventariados; retenção, eliminação e recuperação coerente aguardam estratégia.")
    ];

    private static BusinessException TooLarge() => new(413, "PREVIA_LIMITE",
        "As referências excedem o limite desta prévia. Nenhum inventário parcial foi gerado.");
}
