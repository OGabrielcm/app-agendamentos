using System.Data;
using System.Globalization;
using System.Text;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Accounts;

public sealed class PersonalAuditService(IDbContextFactory<AppDbContext> factory, AgendaClock agendaClock, TimeProvider clock)
{
    private const string Scope = "personal-operational";
    private static readonly string[] BookingActions = ["AgendamentoContextual.Criado", "AgendamentoContextual.Cancelado",
        "AgendamentoContextual.Concluido", "AgendamentoContextual.NaoCompareceu", "AgendamentoContextual.Remarcado",
        "AgendamentoCliente.LinkGerado", "AgendamentoCliente.Cancelado"];
    private static readonly string[] ProposalActions = ["PropostaAtendimento.Criada", "PropostaAtendimento.Revogada",
        "PropostaAtendimento.AceitaPeloCliente", "PropostaAtendimento.RecusadaPeloCliente", "PropostaAtendimento.Expirada",
        "PropostaAtendimento.Invalidada"];
    private static readonly string[] CustomerActions = ["ClienteContextual.Criado", "ClienteContextual.Atualizado",
        "Comunicacao.DestinatarioCorrigido"];
    private static readonly string[] ServiceActions = ["ServicoContextual.Criado", "ServicoContextual.Atualizado"];
    private static readonly string[] ReviewActions = ["ClienteSemelhante.Detectado", "ClienteSemelhante.PessoasDiferentes",
        "ClienteSemelhante.Unificado"];
    private static readonly string[] CommunicationActions = ["Comunicacao.ReenvioSolicitado", "Comunicacao.FalhaPersistente"];

    public async Task<PersonalAuditPage> GetAsync(PersonalExportCredential credential, int limit, string? cursor, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw BusinessException.Invalid();
        var continuation = cursor is null ? ((DateTime OccurredAt, Guid Id)?)null : DecodeCursor(cursor, credential.Actor);
        PersonalAuditPage result;
        await using (var db = await factory.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(db, clock, ct);
            var queriedAt = clock.GetUtcNow().UtcDateTime;
            var name = await db.Users.AsNoTracking().Where(x => x.Id == credential.Actor).Select(x => x.Nome).SingleAsync(ct);
            var events = ScopedEvents(db, credential.Actor);
            if (await events.AnyAsync(x => x.Inconsistent || x.ActorId != null && x.ActorId != credential.Actor, ct))
                throw new BusinessException(409, "AUDITORIA_DADOS_INCONSISTENTES",
                    "Não foi possível consultar registros particulares consistentes. Solicite a revisão dos cadastros.");
            if (continuation is { } after)
                events = events.Where(x => EF.Functions.LessThan(ValueTuple.Create(x.OccurredAt, x.Id),
                    ValueTuple.Create(after.OccurredAt, after.Id)));
            var rows = await events.OrderByDescending(x => x.OccurredAt).ThenByDescending(x => x.Id)
                .Take(limit + 1).ToListAsync(ct);
            string? nextCursor = null;
            if (rows.Count > limit)
            {
                rows.RemoveAt(limit);
                var last = rows[^1];
                nextCursor = WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(
                    $"1|{Scope}|{credential.Actor:N}|{last.OccurredAt.Ticks.ToString(CultureInfo.InvariantCulture)}|{last.Id:N}"));
            }
            var items = rows.Select(x => new PersonalAuditEntry(x.Id, x.ActorId,
                x.ActorId is not null ? name : NullAuthor(x.Action), x.Action, x.Kind, x.ResourceId, x.OccurredAt)).ToArray();
            result = new(Scope, agendaClock.ZoneId, queriedAt, items, nextCursor);
            await transaction.CommitAsync(ct);
        }
        await using var check = await factory.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        ct.ThrowIfCancellationRequested();
        return result;
    }

    private static IQueryable<ScopedEvent> ScopedEvents(AppDbContext db, Guid actor)
    {
        var events = db.AuditEvents.AsNoTracking().Where(x => x.EmpresaId == null);
        var customers = db.ContextCustomers.AsNoTracking();
        var services = db.ContextServices.AsNoTracking();
        var bookings = db.ContextBookings.AsNoTracking();
        var proposals = db.BookingChangeProposals.AsNoTracking();
        var validBookings = bookings.Where(x => x.PersonalOwnerId == actor && x.CompanyId == null &&
            x.ProfessionalId == actor && x.SpaceId == null &&
            x.Customer.PersonalOwnerId == actor && x.Customer.CompanyId == null &&
            x.Service.PersonalOwnerId == actor && x.Service.CompanyId == null && x.Service.ProfessionalOwnerId == null)
            .Select(x => x.Id);
        var validProposals = proposals.Where(x => x.PersonalOwnerId == actor && x.CompanyId == null &&
            x.ProfessionalId == actor && x.OriginalProfessionalId == actor && x.SpaceId == null && x.OriginalSpaceId == null &&
            x.Customer.PersonalOwnerId == actor && x.Customer.CompanyId == null &&
            x.Booking.CustomerId == x.CustomerId && validBookings.Contains(x.BookingId)).Select(x => x.Id);
        var bookingEvents = from entry in events
                            join booking in bookings on entry.ResourceId equals (Guid?)booking.Id
                            where BookingActions.Contains(entry.Action) && booking.PersonalOwnerId == actor
                            select new ScopedEvent
                            {
                                Id = entry.Id,
                                ActorId = entry.ActorId,
                                Action = entry.Action,
                                ResourceId = booking.Id,
                                OccurredAt = entry.OccurredAt,
                                Kind = "atendimento",
                                Inconsistent = !validBookings.Contains(booking.Id)
                            };
        var proposalEvents = from entry in events
                             join proposal in proposals on entry.ResourceId equals (Guid?)proposal.Id
                             where ProposalActions.Contains(entry.Action) && proposal.PersonalOwnerId == actor
                             select new ScopedEvent
                             {
                                 Id = entry.Id,
                                 ActorId = entry.ActorId,
                                 Action = entry.Action,
                                 ResourceId = proposal.Id,
                                 OccurredAt = entry.OccurredAt,
                                 Kind = "proposta",
                                 Inconsistent = !validProposals.Contains(proposal.Id)
                             };
        var seriesEvents = events.Where(x => x.Action == "SerieParticular.Criada" && x.ResourceId != null &&
            bookings.Any(b => b.SeriesId == x.ResourceId && b.PersonalOwnerId == actor))
            .Select(x => new ScopedEvent
            {
                Id = x.Id,
                ActorId = x.ActorId,
                Action = x.Action,
                ResourceId = x.ResourceId!.Value,
                OccurredAt = x.OccurredAt,
                Kind = "serie",
                Inconsistent = bookings.Any(b => b.SeriesId == x.ResourceId && !validBookings.Contains(b.Id))
            });
        var settingEvents = events.Where(x => x.Action == "AgendaParticular.PrazoAlterado" && x.ResourceId == actor)
            .Select(x => new ScopedEvent
            {
                Id = x.Id,
                ActorId = x.ActorId,
                Action = x.Action,
                ResourceId = actor,
                OccurredAt = x.OccurredAt,
                Kind = "configuracao",
                Inconsistent = false
            });
        var customerEvents = from entry in events
                             join customer in customers on entry.ResourceId equals (Guid?)customer.Id
                             where CustomerActions.Contains(entry.Action) && customer.PersonalOwnerId == actor
                             select new ScopedEvent
                             {
                                 Id = entry.Id,
                                 ActorId = entry.ActorId,
                                 Action = entry.Action,
                                 ResourceId = customer.Id,
                                 OccurredAt = entry.OccurredAt,
                                 Kind = "cliente",
                                 Inconsistent = customer.CompanyId != null
                             };
        var serviceEvents = from entry in events
                            join service in services on entry.ResourceId equals (Guid?)service.Id
                            where ServiceActions.Contains(entry.Action) && service.PersonalOwnerId == actor
                            select new ScopedEvent
                            {
                                Id = entry.Id,
                                ActorId = entry.ActorId,
                                Action = entry.Action,
                                ResourceId = service.Id,
                                OccurredAt = entry.OccurredAt,
                                Kind = "servico",
                                Inconsistent = service.CompanyId != null || service.ProfessionalOwnerId != null
                            };
        var reviewEvents = from entry in events
                           join review in db.CustomerDuplicateReviews.AsNoTracking() on entry.ResourceId equals (Guid?)review.Id
                           where ReviewActions.Contains(entry.Action) && review.PersonalOwnerId == actor
                           select new ScopedEvent
                           {
                               Id = entry.Id,
                               ActorId = entry.ActorId,
                               Action = entry.Action,
                               ResourceId = review.Id,
                               OccurredAt = entry.OccurredAt,
                               Kind = "revisao_cliente",
                               Inconsistent = review.CompanyId != null || review.FirstCustomer.PersonalOwnerId != actor ||
                                   review.FirstCustomer.CompanyId != null || review.SecondCustomer.PersonalOwnerId != actor ||
                                   review.SecondCustomer.CompanyId != null ||
                                   entry.Action == "ClienteSemelhante.Unificado" &&
                                   (review.Status != CustomerDuplicateReviewStatus.Merged ||
                                    entry.ActorId == null || entry.ActorId != review.DecidedById)
                           };
        var communicationEvents = from entry in events
                                  join job in db.NotificationJobs.AsNoTracking() on entry.ResourceId equals (Guid?)job.Id
                                  where CommunicationActions.Contains(entry.Action) && job.PersonalOwnerId == actor
                                  select new ScopedEvent
                                  {
                                      Id = entry.Id,
                                      ActorId = entry.ActorId,
                                      Action = entry.Action,
                                      ResourceId = job.Id,
                                      OccurredAt = entry.OccurredAt,
                                      Kind = "comunicacao",
                                      Inconsistent = job.CompanyId != null || job.Customer.PersonalOwnerId != actor || job.Customer.CompanyId != null ||
                                          job.BookingId == null && job.SeriesId == null || job.BookingId != null && job.SeriesId != null ||
                                          job.BookingId != null && (!validBookings.Contains(job.BookingId.Value) || job.Booking!.CustomerId != job.CustomerId) ||
                                          job.SeriesId != null && (!bookings.Any(b => b.SeriesId == job.SeriesId) ||
                                              bookings.Any(b => b.SeriesId == job.SeriesId && (!validBookings.Contains(b.Id) || b.CustomerId != job.CustomerId))) ||
                                          job.ProposalId != null && (!validProposals.Contains(job.ProposalId.Value) ||
                                              job.Proposal!.BookingId != job.BookingId || job.Proposal.CustomerId != job.CustomerId)
                                  };
        return bookingEvents.Concat(proposalEvents).Concat(seriesEvents).Concat(settingEvents)
            .Concat(customerEvents).Concat(serviceEvents).Concat(reviewEvents).Concat(communicationEvents);
    }

    private static string NullAuthor(string action) => action switch
    {
        "AgendamentoCliente.Cancelado" or "AgendamentoContextual.Remarcado" or
            "PropostaAtendimento.AceitaPeloCliente" or "PropostaAtendimento.RecusadaPeloCliente" => "Cliente via link",
        "PropostaAtendimento.Expirada" or "Comunicacao.FalhaPersistente" => "Procedimento do sistema",
        _ => "Autoria não registrada"
    };

    private static (DateTime OccurredAt, Guid Id) DecodeCursor(string cursor, Guid actor)
    {
        if (cursor.Length is < 1 or > 512 || cursor.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not '-' and not '_'))
            throw BusinessException.Invalid();
        string[] parts;
        try { parts = Encoding.ASCII.GetString(WebEncoders.Base64UrlDecode(cursor)).Split('|'); }
        catch (FormatException) { throw BusinessException.Invalid(); }
        if (parts.Length != 5 || parts[0] != "1" || parts[1] != Scope ||
            !Guid.TryParseExact(parts[2], "N", out var context) || context != actor ||
            !long.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
            ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks ||
            !Guid.TryParseExact(parts[4], "N", out var id)) throw BusinessException.Invalid();
        return (new DateTime(ticks, DateTimeKind.Utc), id);
    }

    private sealed class ScopedEvent
    {
        public Guid Id { get; init; }
        public Guid? ActorId { get; init; }
        public required string Action { get; init; }
        public Guid ResourceId { get; init; }
        public DateTime OccurredAt { get; init; }
        public required string Kind { get; init; }
        public bool Inconsistent { get; init; }
    }
}
