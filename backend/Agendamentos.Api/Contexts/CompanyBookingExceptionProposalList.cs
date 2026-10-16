using System.Data;
using System.Globalization;
using System.Text;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Contexts;

public sealed partial class CompanyBookingExceptionProposalService
{
    private sealed record Cursor(DateTime Instant, Guid Id);

    public async Task<CompanyBookingExceptionProposalPageDto> ListAsync(PersonalExportCredential credential,
        Guid companyId, string? status, int limit, string? cursor, CancellationToken ct)
    {
        if (companyId == Guid.Empty || limit is < 1 or > 100 || status is not (null or "pending" or "closed"))
            throw BusinessException.Invalid();
        var continuation = cursor is null ? null : DecodeCursor(cursor, credential.Actor, companyId, status);
        CompanyBookingExceptionProposalPageDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(db, clock, ct);
            var manageAny = await ListScopeAsync(db, credential.Actor, companyId, ct);
            var now = clock.GetUtcNow().UtcDateTime;
            var query = db.CompanyBookingExceptionProposals.AsNoTracking().Where(x => x.CompanyId == companyId);
            if (!manageAny) query = query.Where(x => x.ProfessionalId == credential.Actor);
            if (status == "pending")
                query = query.Where(x => (x.Status == CompanyBookingExceptionStatus.AwaitingBoth ||
                    x.Status == CompanyBookingExceptionStatus.AwaitingProfessional || x.Status == CompanyBookingExceptionStatus.AwaitingOwner) &&
                    x.StartsAtUtc > now);
            else if (status == "closed")
                query = query.Where(x => !(x.Status == CompanyBookingExceptionStatus.AwaitingBoth ||
                    x.Status == CompanyBookingExceptionStatus.AwaitingProfessional || x.Status == CompanyBookingExceptionStatus.AwaitingOwner) ||
                    x.StartsAtUtc <= now);
            if (continuation is not null)
                query = status == "pending"
                    ? query.Where(x => EF.Functions.GreaterThan(ValueTuple.Create(x.StartsAtUtc, x.Id),
                        ValueTuple.Create(continuation.Instant, continuation.Id)))
                    : query.Where(x => EF.Functions.LessThan(ValueTuple.Create(x.CreatedAtUtc, x.Id),
                        ValueTuple.Create(continuation.Instant, continuation.Id)));
            var rows = await (status == "pending"
                    ? query.OrderBy(x => x.StartsAtUtc).ThenBy(x => x.Id)
                    : query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id))
                .Take(limit + 1).ToListAsync(ct);
            string? next = null;
            if (rows.Count > limit)
            {
                rows.RemoveAt(limit);
                var last = rows[^1];
                next = EncodeCursor(credential.Actor, companyId, status,
                    status == "pending" ? last.StartsAtUtc : last.CreatedAtUtc, last.Id);
            }
            var items = new List<CompanyBookingExceptionProposalDto>();
            foreach (var row in rows) items.Add(await MapAsync(db, credential.Actor, row, ct));
            result = new(companyId, items, next);
            await transaction.CommitAsync(ct);
        }
        await using var fresh = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(fresh, clock, ct);
        await ListScopeAsync(fresh, credential.Actor, companyId, ct);
        foreach (var item in result.Items)
            await VisibleProposalAsync(fresh, credential.Actor, companyId, item.Id, ct);
        ct.ThrowIfCancellationRequested();
        return result;
    }

    private async Task<bool> ListScopeAsync(AppDbContext db, Guid actor, Guid companyId, CancellationToken ct)
    {
        if (await new CompanyService(db, clock).HasPermissionAsync(actor, companyId, FuncoesEmpresa.AgendaGerir, ct)) return true;
        if (await db.VinculosEmpresa.AnyAsync(x => x.EmpresaId == companyId && x.UsuarioId == actor &&
                x.Papel == PapelVinculo.Profissional && x.Estado == EstadoVinculo.Ativo, ct)) return false;
        throw BusinessException.NotFound();
    }

    private static string EncodeCursor(Guid actor, Guid company, string? status, DateTime instant, Guid id) =>
        WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(string.Join('|', "1", "m2-proposals",
            actor.ToString("N"), company.ToString("N"), status ?? "-",
            instant.Ticks.ToString(CultureInfo.InvariantCulture), id.ToString("N"))));

    private static Cursor DecodeCursor(string cursor, Guid actor, Guid company, string? status)
    {
        if (cursor.Length is < 1 or > 512 || cursor.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not '-' and not '_'))
            throw BusinessException.Invalid();
        string[] parts;
        try { parts = Encoding.ASCII.GetString(WebEncoders.Base64UrlDecode(cursor)).Split('|'); }
        catch (FormatException) { throw BusinessException.Invalid(); }
        if (parts.Length != 7 || parts[0] != "1" || parts[1] != "m2-proposals" ||
            parts[2] != actor.ToString("N") || parts[3] != company.ToString("N") || parts[4] != (status ?? "-") ||
            !long.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks) ||
            ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks || ticks % 10 != 0 ||
            !Guid.TryParseExact(parts[6], "N", out var id) || id == Guid.Empty) throw BusinessException.Invalid();
        return new(new DateTime(ticks, DateTimeKind.Utc), id);
    }
}
