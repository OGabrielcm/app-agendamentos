using System.Data;
using System.Globalization;
using System.Text;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Configuration;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Agendamentos.Api.Finance;

public sealed class PersonalExpenseService(IDbContextFactory<AppDbContext> contexts, TimeProvider clock,
    IOptions<AgendaOptions> options)
{
    public const string CreatedAction = "DespesaPessoal.Criada";
    public const string MarkedPaidAction = "DespesaPessoal.MarcadaPaga";
    private static readonly DateOnly FirstDate = new(2000, 1, 1);
    private static readonly DateOnly LastDate = new(2099, 12, 31);

    private sealed record Candidate(long AmountCents, DateOnly OccurrenceDate, string Category, string Description,
        DateOnly? PaidOn);
    private sealed record OwnCommand(PersonalExpense? Expense, PersonalExpensePayment? Payment)
    {
        public bool Exists => Expense is not null || Payment is not null;
    }
    private sealed record Cursor(DateOnly Date, Guid Id);

    public async Task<PersonalExpenseDto> CreateAsync(PersonalExportCredential credential,
        CreatePersonalExpenseInput input, CancellationToken ct)
    {
        var candidate = ValidateCreate(input);
        var command = input.CommandId!.Value;
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var committing = false;
        try
        {
            await ManualBookingReceiptService.LockCredentialAsync(db, credential, ct);
            await credential.VerifyAsync(db, clock, ct);
            var own = await OwnCommandAsync(db, credential.Actor, command, ct);
            if (own.Exists)
            {
                var replay = await ReplayCreateAsync(db, credential, own, candidate, ct);
                committing = true;
                await transaction.CommitAsync(ct);
                return replay;
            }
            var proof = await ManualBookingReceiptService.SelectPaidProofAsync(db, credential.Actor, null,
                ManualReceiptReceiverKind.Personal, clock.GetUtcNow().UtcDateTime, ct) ?? throw RightRequired();
            await ManualBookingReceiptService.LockPaidProofAsync(db, proof, ct);
            await using var check = await contexts.CreateDbContextAsync(ct);
            await credential.VerifyAsync(check, clock, ct);
            var instant = clock.GetUtcNow();
            await credential.VerifyAsync(check, new ManualBookingReceiptService.FixedClock(instant), ct);
            if (!await ManualBookingReceiptService.HoldsPaidProofAsync(check, credential.Actor, null,
                    ManualReceiptReceiverKind.Personal, proof, instant.UtcDateTime, ct)) throw RightRequired();
            var createdAt = Truncate(instant);
            if (candidate.PaidOn > LocalDay(createdAt)) throw PaidOnInvalid();
            var expense = new PersonalExpense
            {
                CommandId = command,
                PersonalOwnerId = credential.Actor,
                CreatedById = credential.Actor,
                AmountCents = candidate.AmountCents,
                OccurrenceDate = candidate.OccurrenceDate,
                Category = candidate.Category,
                Description = candidate.Description,
                CreatedAtUtc = createdAt
            };
            db.Set<PersonalExpense>().Add(expense);
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = credential.Actor,
                EmpresaId = null,
                ResourceId = expense.Id,
                Action = CreatedAction,
                OccurredAt = createdAt
            });
            if (candidate.PaidOn is DateOnly paidOn)
            {
                db.Set<PersonalExpensePayment>().Add(new PersonalExpensePayment
                {
                    CommandId = command,
                    ExpenseId = expense.Id,
                    PersonalOwnerId = credential.Actor,
                    PaidById = credential.Actor,
                    PaidAtUtc = createdAt,
                    PaidOn = paidOn
                });
                db.AuditEvents.Add(new AuditEvent
                {
                    ActorId = credential.Actor,
                    EmpresaId = null,
                    ResourceId = expense.Id,
                    Action = MarkedPaidAction,
                    OccurredAt = createdAt
                });
            }
            await db.SaveChangesAsync(ct);
            var result = await ReadAsync(db, credential.Actor, expense.Id, ct);
            committing = true;
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception error) when (ManualBookingReceiptService.Concurrent(error))
        {
            if (!committing) await transaction.RollbackAsync(ct);
            await using var reconcile = await contexts.CreateDbContextAsync(ct);
            await credential.VerifyAsync(reconcile, clock, ct);
            var own = await OwnCommandAsync(reconcile, credential.Actor, command, ct);
            if (!own.Exists) throw Conflict("EXPENSE_CONCURRENCY_RETRY", "A despesa ou a autorização mudou ao mesmo tempo. Consulte o comando antes de tentar novamente.");
            return await ReplayCreateAsync(reconcile, credential, own, candidate, ct);
        }
    }

    public async Task<PersonalExpenseDto> MarkPaidAsync(PersonalExportCredential credential, Guid expenseId,
        MarkPersonalExpensePaidInput input, CancellationToken ct)
    {
        if (input.CommandId is not Guid command || command == Guid.Empty ||
            input.PaidOn < FirstDate || input.PaidOn > LastDate) throw BusinessException.Invalid();
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var committing = false;
        try
        {
            await ManualBookingReceiptService.LockCredentialAsync(db, credential, ct);
            await credential.VerifyAsync(db, clock, ct);
            var own = await OwnCommandAsync(db, credential.Actor, command, ct);
            if (own.Exists)
            {
                var replay = await ReplayPaymentAsync(db, credential, own, expenseId, input.PaidOn, ct);
                committing = true;
                await transaction.CommitAsync(ct);
                return replay;
            }
            var locked = await db.Database.SqlQuery<Guid>(
                $"SELECT \"Id\" AS \"Value\" FROM \"PersonalExpenses\" WHERE \"Id\" = {expenseId} AND \"PersonalOwnerId\" = {credential.Actor} FOR UPDATE")
                .ToListAsync(ct);
            if (locked.Count != 1) throw BusinessException.NotFound();
            if (await db.Set<PersonalExpensePayment>().AnyAsync(x => x.ExpenseId == expenseId, ct)) throw AlreadyPaid();
            await using var check = await contexts.CreateDbContextAsync(ct);
            await credential.VerifyAsync(check, clock, ct);
            var instant = clock.GetUtcNow();
            await credential.VerifyAsync(check, new ManualBookingReceiptService.FixedClock(instant), ct);
            var paidAt = Truncate(instant);
            var today = LocalDay(paidAt);
            if (input.PaidOn > today) throw PaidOnInvalid();
            db.Set<PersonalExpensePayment>().Add(new PersonalExpensePayment
            {
                CommandId = command,
                ExpenseId = expenseId,
                PersonalOwnerId = credential.Actor,
                PaidById = credential.Actor,
                PaidAtUtc = paidAt,
                PaidOn = input.PaidOn ?? today
            });
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = credential.Actor,
                EmpresaId = null,
                ResourceId = expenseId,
                Action = MarkedPaidAction,
                OccurredAt = paidAt
            });
            await db.SaveChangesAsync(ct);
            var result = await ReadAsync(db, credential.Actor, expenseId, ct);
            committing = true;
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception error) when (ManualBookingReceiptService.Concurrent(error))
        {
            if (!committing) await transaction.RollbackAsync(ct);
            await using var reconcile = await contexts.CreateDbContextAsync(ct);
            await credential.VerifyAsync(reconcile, clock, ct);
            var own = await OwnCommandAsync(reconcile, credential.Actor, command, ct);
            if (own.Exists) return await ReplayPaymentAsync(reconcile, credential, own, expenseId, input.PaidOn, ct);
            if (await reconcile.Set<PersonalExpensePayment>().AsNoTracking().AnyAsync(x =>
                    x.ExpenseId == expenseId && x.PersonalOwnerId == credential.Actor, ct)) throw AlreadyPaid();
            throw Conflict("EXPENSE_CONCURRENCY_RETRY", "A despesa ou a autorização mudou ao mesmo tempo. Consulte o comando antes de tentar novamente.");
        }
    }

    public async Task<PersonalExpenseDto> GetAsync(PersonalExportCredential credential, Guid expenseId,
        CancellationToken ct)
    {
        PersonalExpenseDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(db, clock, ct);
            await PlanEntitlementPolicy.EnsurePersonalFinanceAsync(db, credential.Actor, clock.GetUtcNow().UtcDateTime, ct);
            result = await ReadAsync(db, credential.Actor, expenseId, ct);
            await transaction.CommitAsync(ct);
        }
        await using var check = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        ct.ThrowIfCancellationRequested();
        return result;
    }

    public async Task<PersonalExpensePageDto> ListAsync(PersonalExportCredential credential, string? status,
        int limit, string? cursor, CancellationToken ct)
    {
        if (limit is < 1 or > 100 || status is not (null or "Planned" or "Paid")) throw BusinessException.Invalid();
        var continuation = cursor is null ? null : DecodeCursor(cursor, credential.Actor, status);
        PersonalExpensePageDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(db, clock, ct);
            await PlanEntitlementPolicy.EnsurePersonalFinanceAsync(db, credential.Actor, clock.GetUtcNow().UtcDateTime, ct);
            var payments = db.Set<PersonalExpensePayment>().AsNoTracking();
            var query = db.Set<PersonalExpense>().AsNoTracking().Where(x => x.PersonalOwnerId == credential.Actor);
            if (status == "Planned") query = query.Where(x => !payments.Any(p => p.ExpenseId == x.Id));
            if (status == "Paid") query = query.Where(x => payments.Any(p => p.ExpenseId == x.Id));
            if (continuation is not null)
                query = query.Where(x => EF.Functions.LessThan(ValueTuple.Create(x.OccurrenceDate, x.Id),
                    ValueTuple.Create(continuation.Date, continuation.Id)));
            var rows = await query.OrderByDescending(x => x.OccurrenceDate).ThenByDescending(x => x.Id).Take(limit + 1)
                .Select(x => new
                {
                    Expense = x,
                    Payment = payments.Where(p => p.ExpenseId == x.Id).FirstOrDefault()
                }).ToListAsync(ct);
            string? next = null;
            if (rows.Count > limit)
            {
                rows.RemoveAt(limit);
                var last = rows[^1].Expense;
                next = EncodeCursor(credential.Actor, status, last.OccurrenceDate, last.Id);
            }
            result = new(rows.Select(x => Map(x.Expense, x.Payment)).ToArray(), next);
            await transaction.CommitAsync(ct);
        }
        await using var check = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        ct.ThrowIfCancellationRequested();
        return result;
    }

    public async Task<PersonalExpenseCommandDto> CommandAsync(PersonalExportCredential credential,
        Guid commandId, CancellationToken ct)
    {
        if (commandId == Guid.Empty) throw BusinessException.Invalid();
        PersonalExpenseCommandDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(db, clock, ct);
            var own = await OwnCommandAsync(db, credential.Actor, commandId, ct);
            result = own.Expense is not null
                ? new(commandId, "Created", await ReadAsync(db, credential.Actor, own.Expense.Id, ct))
                : own.Payment is not null
                    ? new(commandId, "MarkedPaid", await ReadAsync(db, credential.Actor, own.Payment.ExpenseId, ct))
                    : new(commandId, "NotFound", null);
            await transaction.CommitAsync(ct);
        }
        await using var check = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        ct.ThrowIfCancellationRequested();
        return result;
    }

    private async Task<PersonalExpenseDto> ReplayCreateAsync(AppDbContext db, PersonalExportCredential credential,
        OwnCommand own, Candidate candidate, CancellationToken ct)
    {
        if (own.Expense is not { } expense || expense.AmountCents != candidate.AmountCents ||
            expense.OccurrenceDate != candidate.OccurrenceDate ||
            !string.Equals(expense.Category, candidate.Category, StringComparison.Ordinal) ||
            !string.Equals(expense.Description, candidate.Description, StringComparison.Ordinal) ||
            (own.Payment?.ExpenseId == expense.Id ? own.Payment.PaidOn : null) != candidate.PaidOn) throw Mismatch();
        var result = await ReadAsync(db, credential.Actor, expense.Id, ct);
        await using var check = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        return result;
    }

    private async Task<PersonalExpenseDto> ReplayPaymentAsync(AppDbContext db, PersonalExportCredential credential,
        OwnCommand own, Guid expenseId, DateOnly? paidOn, CancellationToken ct)
    {
        if (own.Payment?.ExpenseId != expenseId || (paidOn is not null && own.Payment.PaidOn != paidOn)) throw Mismatch();
        var result = await ReadAsync(db, credential.Actor, expenseId, ct);
        await using var check = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        return result;
    }

    private static async Task<OwnCommand> OwnCommandAsync(AppDbContext db, Guid actor, Guid command, CancellationToken ct) =>
        new(await db.Set<PersonalExpense>().AsNoTracking().SingleOrDefaultAsync(x => x.PersonalOwnerId == actor && x.CommandId == command, ct),
            await db.Set<PersonalExpensePayment>().AsNoTracking().SingleOrDefaultAsync(x => x.PersonalOwnerId == actor && x.CommandId == command, ct));

    private async Task<PersonalExpenseDto> ReadAsync(AppDbContext db, Guid actor, Guid expenseId, CancellationToken ct)
    {
        var row = await db.Set<PersonalExpense>().AsNoTracking().Where(x => x.Id == expenseId && x.PersonalOwnerId == actor)
            .Select(x => new
            {
                Expense = x,
                Payment = db.Set<PersonalExpensePayment>().Where(p => p.ExpenseId == x.Id).FirstOrDefault()
            }).SingleOrDefaultAsync(ct) ?? throw BusinessException.NotFound();
        return Map(row.Expense, row.Payment);
    }

    private PersonalExpenseDto Map(PersonalExpense expense, PersonalExpensePayment? payment) => new(expense.Id,
        expense.AmountCents, expense.Currency, expense.OccurrenceDate, expense.Category, expense.Description,
        payment is null ? "Planned" : "Paid", expense.CreatedAtUtc, payment?.PaidAtUtc,
        payment is null ? null : payment.PaidOn ?? LocalDay(payment.PaidAtUtc));

    private DateOnly LocalDay(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(
        DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId)));

    private static Candidate ValidateCreate(CreatePersonalExpenseInput input)
    {
        if (input.CommandId is not Guid command || command == Guid.Empty ||
            input.AmountCents is not long amount || amount < 1 || amount > FinancialMonetaryTerms.MaximumCents ||
            input.OccurrenceDate is not DateOnly date || date < FirstDate || date > LastDate ||
            input.PaidOn < FirstDate || input.PaidOn > LastDate) throw BusinessException.Invalid();
        return new(amount, date, Text(input.Category, 60), Text(input.Description, 500), input.PaidOn);
    }

    private static string Text(string? value, int max) =>
        value is null || value.Any(char.IsControl) ? throw BusinessException.Invalid() : InputText.Required(value, max);

    private static DateTime Truncate(DateTimeOffset instant) =>
        new(instant.UtcTicks - instant.UtcTicks % 10, DateTimeKind.Utc);

    private static string EncodeCursor(Guid actor, string? status, DateOnly date, Guid id) =>
        WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(
            $"1|personal-expenses|{actor:N}|{status ?? "-"}|{date.DayNumber.ToString(CultureInfo.InvariantCulture)}|{id:N}"));

    private static Cursor DecodeCursor(string cursor, Guid actor, string? status)
    {
        if (cursor.Length is < 1 or > 512 || cursor.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not '-' and not '_'))
            throw BusinessException.Invalid();
        string[] parts;
        try { parts = Encoding.ASCII.GetString(WebEncoders.Base64UrlDecode(cursor)).Split('|'); }
        catch (FormatException) { throw BusinessException.Invalid(); }
        if (parts.Length != 6 || parts[0] != "1" || parts[1] != "personal-expenses" || parts[2] != actor.ToString("N") ||
            parts[3] != (status ?? "-") ||
            !int.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out var day) ||
            day < DateOnly.MinValue.DayNumber || day > DateOnly.MaxValue.DayNumber ||
            !Guid.TryParseExact(parts[5], "N", out var id) || id == Guid.Empty) throw BusinessException.Invalid();
        return new(DateOnly.FromDayNumber(day), id);
    }

    private static BusinessException RightRequired() => PlanEntitlementPolicy.FinanceBlocked();

    private static BusinessException PaidOnInvalid() => new(400, "EXPENSE_PAID_ON_INVALID",
        "A data do pagamento não pode ser depois de hoje.");

    private static BusinessException Mismatch() => Conflict("EXPENSE_COMMAND_MISMATCH", "A chave já foi usada com dados ou comando diferentes.");

    private static BusinessException AlreadyPaid() => Conflict("EXPENSE_ALREADY_PAID", "A despesa já foi marcada como paga.");

    private static BusinessException Conflict(string code, string message) => new(409, code, message);
}
