using System.Data;
using System.Globalization;
using System.Text;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Companies;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agendamentos.Api.Finance;

public sealed class ManualBookingReceiptService(IDbContextFactory<AppDbContext> contexts, TimeProvider clock)
{
    private sealed record BookingData(ContextBooking Booking, BookingFinancialEvidence Evidence);
    internal sealed record PaidProof(Guid? CycleId, Guid? BenefitCompanyId, DateTime? TrialEndsAtUtc = null);
    private sealed record Cursor(DateOnly Date, Guid BookingId);

    public async Task<ManualBookingReceiptPreviewDto> PreviewAsync(PersonalExportCredential credential,
        Guid bookingId, CancellationToken ct)
    {
        ManualBookingReceiptPreviewDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(db, clock, ct);
            var data = await ReadBookingAsync(db, credential.Actor, bookingId, ct);
            if (data.Booking.CompanyId is null) await PlanEntitlementPolicy.EnsurePersonalFinanceAsync(db, credential.Actor, clock.GetUtcNow().UtcDateTime, ct);
            await EnsureVisibleAsync(db, credential.Actor, data, ct);
            result = await PreviewAsync(db, credential.Actor, data, ct);
            await transaction.CommitAsync(ct);
        }
        await using var check = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        var current = await ReadBookingAsync(check, credential.Actor, bookingId, ct);
        await EnsureVisibleAsync(check, credential.Actor, current, ct);
        if (result.Receipt is { } receipt && HasFinancialDetails(receipt) &&
            !await CanSeeFinancialDetailsAsync(check, credential.Actor, current, receipt.BookingId, ct))
            result = result with { Receipt = RedactFinancialDetails(receipt) };
        ct.ThrowIfCancellationRequested();
        return result;
    }

    public async Task<ManualBookingReceiptPageDto> ListAsync(PersonalExportCredential credential,
        string? context, Guid? companyId, int limit, string? cursor, CancellationToken ct)
    {
        if (limit is < 1 or > 100 || context is not ("Personal" or "Company") ||
            context == "Personal" && companyId is not null ||
            context == "Company" && (companyId is null || companyId == Guid.Empty)) throw BusinessException.Invalid();
        var continuation = cursor is null ? null : DecodeCursor(cursor, credential.Actor, context, companyId);
        ManualBookingReceiptPageDto result;
        await using (var db = await contexts.CreateDbContextAsync(ct))
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct))
        {
            await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", ct);
            await credential.VerifyAsync(db, clock, ct);
            if (context == "Personal") await PlanEntitlementPolicy.EnsurePersonalFinanceAsync(db, credential.Actor, clock.GetUtcNow().UtcDateTime, ct);
            if (companyId is Guid company) await EnsureCompanyListAsync(db, credential.Actor, company, ct);
            var query = db.ContextBookings.AsNoTracking().Where(x => x.Status == ContextBookingStatus.Concluido);
            query = context == "Company" ? query.Where(x => x.CompanyId == companyId) : query.Where(x =>
                x.PersonalOwnerId == credential.Actor || db.Set<BookingFinancialSnapshot>().Any(s =>
                    s.BookingId == x.Id && s.CompanyId != null && s.OriginalProfessionalId == credential.Actor));
            if (continuation is not null)
                query = query.Where(x => EF.Functions.LessThan(ValueTuple.Create(x.Date, x.Id),
                    ValueTuple.Create(continuation.Date, continuation.BookingId)));
            var rows = await query.OrderByDescending(x => x.Date).ThenByDescending(x => x.Id)
                .Take(limit + 1).Select(x => new { x.Id, x.Date }).ToListAsync(ct);
            string? next = null;
            if (rows.Count > limit)
            {
                rows.RemoveAt(limit);
                var last = rows[^1];
                next = EncodeCursor(credential.Actor, context, companyId, last.Date, last.Id);
            }
            var items = new List<ManualBookingReceiptPreviewDto>();
            foreach (var row in rows)
            {
                var data = await ReadBookingAsync(db, credential.Actor, row.Id, ct);
                await EnsureVisibleAsync(db, credential.Actor, data, ct);
                items.Add(await PreviewAsync(db, credential.Actor, data, ct));
            }
            result = new(context, companyId, items, next);
            await transaction.CommitAsync(ct);
        }
        await using var check = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        if (companyId is Guid currentCompany) await EnsureCompanyListAsync(check, credential.Actor, currentCompany, ct);
        var checkedItems = result.Items.ToArray();
        for (var i = 0; i < checkedItems.Length; i++)
        {
            var item = checkedItems[i];
            var current = await ReadBookingAsync(check, credential.Actor, item.BookingId, ct);
            await EnsureVisibleAsync(check, credential.Actor, current, ct);
            if (item.Receipt is { } receipt && HasFinancialDetails(receipt) &&
                !await CanSeeFinancialDetailsAsync(check, credential.Actor, current, receipt.BookingId, ct))
                checkedItems[i] = item with { Receipt = RedactFinancialDetails(receipt) };
        }
        result = result with { Items = checkedItems };
        ct.ThrowIfCancellationRequested();
        return result;
    }

    public async Task<ManualBookingReceiptCommandDto> CommandAsync(PersonalExportCredential credential,
        Guid commandId, CancellationToken ct)
    {
        if (commandId == Guid.Empty) throw BusinessException.Invalid();
        await using var db = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(db, clock, ct);
        var receipt = await OwnCommandAsync(db, credential.Actor, commandId, ct);
        await using var check = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(check, clock, ct);
        ct.ThrowIfCancellationRequested();
        return new(commandId, receipt is null ? "NotFound" : "Confirmed", receipt is null ? null : Map(receipt));
    }

    public async Task<ManualBookingReceiptDto> ConfirmAsync(PersonalExportCredential credential,
        Guid bookingId, ConfirmManualBookingReceiptInput input, CancellationToken ct)
    {
        var kind = ValidateInput(input);
        var payment = ValidatePayment(input);
        await using var db = await contexts.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await LockCredentialAsync(db, credential, ct);
            await credential.VerifyAsync(db, clock, ct);
            var existing = await OwnCommandAsync(db, credential.Actor, input.CommandId!.Value, ct);
            if (existing is not null)
            {
                EnsureSameCommand(existing, bookingId, input, kind, payment);
                await using var replayCheck = await contexts.CreateDbContextAsync(ct);
                await credential.VerifyAsync(replayCheck, clock, ct);
                await transaction.CommitAsync(ct);
                return Map(existing);
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"AgendamentosContextuais\" WHERE \"Id\" = {bookingId} FOR SHARE", ct);
            var reference = await db.ContextBookings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == bookingId, ct)
                ?? throw BusinessException.NotFound();
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"ClientesContextuais\" WHERE \"Id\" = {reference.CustomerId} FOR SHARE", ct);
            if (reference.CompanyId is Guid sourceCompany)
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Empresas\" WHERE \"Id\" = {sourceCompany} FOR SHARE", ct);
            var data = await ReadBookingAsync(db, credential.Actor, bookingId, ct);
            await EnsureVisibleAsync(db, credential.Actor, data, ct);
            await LockCompanyPermissionAsync(db, credential.Actor, data.Booking.CompanyId, kind, ct);
            await EnsureReceiverAsync(db, credential.Actor, data, kind, input.ReceiverUserId!.Value, ct);
            EnsureExpectations(data, input);
            EnsureWritable(data);
            if (await db.Set<ManualBookingReceipt>().AnyAsync(x => x.BookingId == bookingId, ct))
                throw Conflict("RECEIPT_ALREADY_CONFIRMED", "O atendimento já tem um recebimento declarado.");
            var proof = await SelectPaidProofAsync(db, credential.Actor, data.Booking.CompanyId, kind,
                clock.GetUtcNow().UtcDateTime, ct) ?? throw PaidRequired(kind);
            await LockPaidProofAsync(db, proof, ct);
            await using var check = await contexts.CreateDbContextAsync(ct);
            await credential.VerifyAsync(check, clock, ct);
            var current = await ReadBookingAsync(check, credential.Actor, bookingId, ct);
            await EnsureVisibleAsync(check, credential.Actor, current, ct);
            await EnsureReceiverAsync(check, credential.Actor, current, kind, input.ReceiverUserId.Value, ct);
            EnsureExpectations(current, input);
            EnsureWritable(current);
            var actorName = await db.Users.AsNoTracking().Where(x => x.Id == credential.Actor).Select(x => x.Nome).SingleAsync(ct);
            var instant = clock.GetUtcNow();
            await credential.VerifyAsync(check, new FixedClock(instant), ct);
            if (!await HoldsPaidProofAsync(check, credential.Actor, current.Booking.CompanyId, kind, proof,
                instant.UtcDateTime, ct)) throw PaidRequired(kind);
            var snapshot = data.Evidence.Snapshot!;
            var confirmedAt = new DateTime(instant.UtcTicks - instant.UtcTicks % 10, DateTimeKind.Utc);
            var receipt = new ManualBookingReceipt
            {
                CommandId = input.CommandId.Value,
                ActorId = credential.Actor,
                BookingId = bookingId,
                PersonalOwnerId = data.Booking.PersonalOwnerId,
                CompanyId = data.Booking.CompanyId,
                ReceiverKind = kind,
                ReceiverUserId = credential.Actor,
                ReceiverName = actorName,
                FinancialOwnerUserId = kind == ManualReceiptReceiverKind.CompanyCash ? null : credential.Actor,
                OriginalProfessionalId = snapshot.OriginalProfessionalId,
                CustomerId = data.Booking.CustomerId,
                CustomerName = data.Booking.Customer.Name,
                ServiceId = data.Booking.ServiceId,
                ServiceName = data.Booking.ServiceName,
                PriceCents = snapshot.PriceCents,
                SnapshotState = snapshot.State,
                FinancialTermsVersionId = snapshot.FinancialTermsVersionId,
                ConfirmedAtUtc = confirmedAt,
                PaymentMethod = payment.Method,
                DiscountCents = payment.Discount
            };
            db.Set<ManualBookingReceipt>().Add(receipt);
            db.AuditEvents.Add(new AuditEvent
            {
                ActorId = credential.Actor,
                EmpresaId = receipt.CompanyId,
                ResourceId = receipt.Id,
                Action = "RecebimentoManual.Confirmado",
                OccurredAt = confirmedAt
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Map(receipt);
        }
        catch (Exception error) when (Concurrent(error))
        {
            await transaction.RollbackAsync(ct);
            await using var reconcile = await contexts.CreateDbContextAsync(ct);
            await credential.VerifyAsync(reconcile, clock, ct);
            var existing = await OwnCommandAsync(reconcile, credential.Actor, input.CommandId!.Value, ct);
            if (existing is not null)
            {
                EnsureSameCommand(existing, bookingId, input, kind, payment);
                await using var check = await contexts.CreateDbContextAsync(ct);
                await credential.VerifyAsync(check, clock, ct);
                return Map(existing);
            }
            throw Conflict("RECEIPT_CONCURRENCY_RETRY", "O atendimento ou a autorização mudou ao mesmo tempo. Consulte o resultado antes de tentar novamente.");
        }
    }

    private static async Task<BookingData> ReadBookingAsync(AppDbContext db, Guid actor, Guid bookingId, CancellationToken ct)
    {
        var scope = await db.ContextBookings.AsNoTracking().Where(x => x.Id == bookingId)
            .Select(x => new { x.PersonalOwnerId, x.CompanyId }).SingleOrDefaultAsync(ct)
            ?? throw BusinessException.NotFound();
        var candidate = scope.PersonalOwnerId == actor;
        if (scope.CompanyId is Guid company)
            candidate = await IsOwnerAsync(db, actor, company, ct) ||
                await PermissionAsync(db, actor, company, FuncoesEmpresa.FinanceiroDashboardLer, ct) ||
                await PermissionAsync(db, actor, company, FuncoesEmpresa.FinanceiroPagamentosConfirmar, ct) ||
                await db.Set<BookingFinancialSnapshot>().AsNoTracking().AnyAsync(x => x.BookingId == bookingId &&
                    x.CompanyId == company && x.PersonalOwnerId == null && x.OriginalProfessionalId == actor, ct);
        if (!candidate) throw BusinessException.NotFound();
        var booking = await db.ContextBookings.AsNoTracking().Include(x => x.Customer).Include(x => x.Professional)
            .SingleOrDefaultAsync(x => x.Id == bookingId, ct) ?? throw BusinessException.NotFound();
        if (booking.Customer.CompanyId != booking.CompanyId || booking.Customer.PersonalOwnerId != booking.PersonalOwnerId)
            throw Conflict("FINANCIAL_SNAPSHOT_INCONSISTENT", "O cliente não pertence ao contexto do atendimento.");
        return new(booking, await BookingFinancialSnapshotService.ReadVerifiedEvidenceAsync(db, booking, ct));
    }

    private static async Task EnsureVisibleAsync(AppDbContext db, Guid actor, BookingData data, CancellationToken ct)
    {
        if (data.Booking.PersonalOwnerId == actor) return;
        if (data.Booking.CompanyId is not Guid company) throw BusinessException.NotFound();
        if (data.Evidence.Snapshot?.OriginalProfessionalId == actor) return;
        if (await IsOwnerAsync(db, actor, company, ct) ||
            await PermissionAsync(db, actor, company, FuncoesEmpresa.FinanceiroDashboardLer, ct) ||
            await PermissionAsync(db, actor, company, FuncoesEmpresa.FinanceiroPagamentosConfirmar, ct)) return;
        throw BusinessException.NotFound();
    }

    private static async Task EnsureCompanyListAsync(AppDbContext db, Guid actor, Guid companyId, CancellationToken ct)
    {
        if (await IsOwnerAsync(db, actor, companyId, ct) ||
            await PermissionAsync(db, actor, companyId, FuncoesEmpresa.FinanceiroDashboardLer, ct) ||
            await PermissionAsync(db, actor, companyId, FuncoesEmpresa.FinanceiroPagamentosConfirmar, ct)) return;
        throw BusinessException.NotFound();
    }

    private async Task<ManualBookingReceiptPreviewDto> PreviewAsync(AppDbContext db, Guid actor,
        BookingData data, CancellationToken ct)
    {
        var booking = data.Booking;
        var snapshot = data.Evidence.Snapshot;
        var receipt = await db.Set<ManualBookingReceipt>().AsNoTracking().SingleOrDefaultAsync(x => x.BookingId == booking.Id, ct);
        var blockers = BlockingReasons(data).ToList();
        if (receipt is not null) blockers.Add("RECEIPT_ALREADY_CONFIRMED");
        var actorName = await db.Users.AsNoTracking().Where(x => x.Id == actor).Select(x => x.Nome).SingleAsync(ct);
        var kinds = new List<ManualReceiptReceiverKind>();
        if (booking.PersonalOwnerId == actor) kinds.Add(ManualReceiptReceiverKind.Personal);
        if (booking.CompanyId is Guid company)
        {
            if (snapshot?.OriginalProfessionalId == actor && booking.ProfessionalId == actor && !data.Evidence.AttributionNeedsReview)
                kinds.Add(ManualReceiptReceiverKind.ProfessionalDirect);
            if (await IsOwnerAsync(db, actor, company, ct) ||
                await PermissionAsync(db, actor, company, FuncoesEmpresa.FinanceiroPagamentosConfirmar, ct))
                kinds.Add(ManualReceiptReceiverKind.CompanyCash);
        }
        var receivers = new List<ReceiptReceiverDto>();
        foreach (var kind in kinds)
        {
            var reasons = new List<string>(blockers);
            if (await SelectPaidProofAsync(db, actor, booking.CompanyId, kind, clock.GetUtcNow().UtcDateTime, ct) is null)
                reasons.Add(kind == ManualReceiptReceiverKind.CompanyCash ? "COMPANY_PAID_CYCLE_REQUIRED" : "PERSONAL_FINANCIAL_RIGHT_REQUIRED");
            receivers.Add(new(kind.ToString(), actor, actorName, reasons.Count == 0, reasons));
        }
        var mappedReceipt = receipt is null ? null : Map(receipt,
            await CanSeeFinancialDetailsAsync(db, actor, data, receipt.BookingId, ct));
        return new(booking.Id, booking.CompanyId, booking.PersonalOwnerId, receipt is null ? "Pending" : "Confirmed",
            booking.CustomerId, booking.Customer.Name, booking.ServiceId, booking.ServiceName,
            booking.ProfessionalId, booking.Professional.Nome, snapshot?.PriceCents, "BRL",
            snapshot?.State.ToString() ?? "LegacyUnknown", data.Evidence.AttributionNeedsReview,
            receivers, mappedReceipt, blockers);
    }

    private static async Task EnsureReceiverAsync(AppDbContext db, Guid actor, BookingData data,
        ManualReceiptReceiverKind kind, Guid receiverUserId, CancellationToken ct)
    {
        if (receiverUserId != actor) throw Conflict("RECEIPT_RECEIVER_MISMATCH", "Quem confirma deve ser quem recebeu.");
        var booking = data.Booking;
        var allowed = kind switch
        {
            ManualReceiptReceiverKind.Personal => booking.PersonalOwnerId == actor && booking.CompanyId is null,
            ManualReceiptReceiverKind.ProfessionalDirect => booking.CompanyId is not null &&
                data.Evidence.Snapshot?.OriginalProfessionalId == actor && booking.ProfessionalId == actor,
            ManualReceiptReceiverKind.CompanyCash => booking.CompanyId is Guid company &&
                (await IsOwnerAsync(db, actor, company, ct) ||
                 await PermissionAsync(db, actor, company, FuncoesEmpresa.FinanceiroPagamentosConfirmar, ct)),
            _ => false
        };
        if (!allowed) throw BusinessException.NotFound();
    }

    private static Task<bool> IsOwnerAsync(AppDbContext db, Guid actor, Guid company, CancellationToken ct) =>
        db.Empresas.AsNoTracking().AnyAsync(x => x.Id == company && x.ProprietarioId == actor, ct);

    private static Task<bool> PermissionAsync(AppDbContext db, Guid actor, Guid company, string permission,
        CancellationToken ct) => db.PermissoesVinculo.AsNoTracking().AnyAsync(x => x.Funcao == permission && x.Permitida &&
            x.Vinculo.EmpresaId == company && x.Vinculo.UsuarioId == actor && x.Vinculo.Estado == EstadoVinculo.Ativo, ct);

    private static async Task<bool> CanSeeFinancialDetailsAsync(AppDbContext db, Guid actor, BookingData data,
        Guid bookingId, CancellationToken ct)
    {
        var receipt = await db.Set<ManualBookingReceipt>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.BookingId == bookingId, ct);
        if (receipt is null) return false;
        if (receipt.FinancialOwnerUserId == actor) return true;
        if (receipt.ReceiverKind != ManualReceiptReceiverKind.CompanyCash ||
            data.Booking.CompanyId is not Guid company || receipt.CompanyId != company) return false;
        return await IsOwnerAsync(db, actor, company, ct) ||
            await PermissionAsync(db, actor, company, FuncoesEmpresa.FinanceiroDashboardLer, ct) ||
            await PermissionAsync(db, actor, company, FuncoesEmpresa.FinanceiroPagamentosConfirmar, ct);
    }

    internal static async Task<PaidProof?> SelectPaidProofAsync(AppDbContext db, Guid actor, Guid? company,
        ManualReceiptReceiverKind kind, DateTime now, CancellationToken ct)
    {
        var cycles = db.Set<SubscriptionPaidCycle>().AsNoTracking().Where(x => x.StartsAtUtc <= now && x.EndsAtUtc > now);
        if (kind == ManualReceiptReceiverKind.CompanyCash)
        {
            var cycle = await cycles.Where(x => x.CompanyId == company).SingleOrDefaultAsync(ct);
            return cycle is null ? null : new(cycle.Id, null);
        }
        var personal = await cycles.SingleOrDefaultAsync(x => x.PersonalOwnerId == actor, ct);
        if (personal is not null) return new(personal.Id, null);
        var benefit = await cycles.Where(x => x.CompanyId != null &&
                db.Empresas.Any(c => c.Id == x.CompanyId && c.ProprietarioId == actor))
            .OrderBy(x => x.CompanyId).FirstOrDefaultAsync(ct);
        if (benefit is not null) return new(benefit.Id, benefit.CompanyId);
        return await PlanEntitlementPolicy.FinanceTrialEndsAsync(db, actor, now, ct) is DateTime trial
            ? new(null, null, trial) : null;
    }

    internal static async Task<bool> HoldsPaidProofAsync(AppDbContext db, Guid actor, Guid? company,
        ManualReceiptReceiverKind kind, PaidProof proof, DateTime now, CancellationToken ct)
    {
        if (proof.CycleId is null)
            return kind != ManualReceiptReceiverKind.CompanyCash && proof.TrialEndsAtUtc > now &&
                await PlanEntitlementPolicy.FinanceTrialEndsAsync(db, actor, now, ct) == proof.TrialEndsAtUtc;
        var cycle = await db.Set<SubscriptionPaidCycle>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == proof.CycleId && x.StartsAtUtc <= now && x.EndsAtUtc > now, ct);
        return cycle is not null && (kind == ManualReceiptReceiverKind.CompanyCash
            ? cycle.CompanyId == company && cycle.PersonalOwnerId is null
            : proof.BenefitCompanyId is Guid benefit
                ? cycle.CompanyId == benefit && cycle.PersonalOwnerId is null && await IsOwnerAsync(db, actor, benefit, ct)
                : cycle.PersonalOwnerId == actor && cycle.CompanyId is null);
    }

    internal static async Task LockCredentialAsync(AppDbContext db, PersonalExportCredential credential, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"AspNetUsers\" WHERE \"Id\" = {credential.Actor} FOR SHARE", ct);
        if (credential.SessionId is Guid session)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"BrowserSessions\" WHERE \"Id\" = {session} FOR SHARE", ct);
    }

    private static async Task LockCompanyPermissionAsync(AppDbContext db, Guid actor, Guid? company,
        ManualReceiptReceiverKind kind, CancellationToken ct)
    {
        if (kind != ManualReceiptReceiverKind.CompanyCash || company is not Guid id || await IsOwnerAsync(db, actor, id, ct)) return;
        var member = await db.VinculosEmpresa.AsNoTracking().SingleOrDefaultAsync(x => x.EmpresaId == id &&
            x.UsuarioId == actor && x.Estado == EstadoVinculo.Ativo, ct) ?? throw BusinessException.NotFound();
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"VinculosEmpresa\" WHERE \"Id\" = {member.Id} FOR SHARE", ct);
        var function = FuncoesEmpresa.FinanceiroPagamentosConfirmar;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"PermissoesVinculo\" WHERE \"VinculoId\" = {member.Id} AND \"Funcao\" = {function} FOR SHARE", ct);
    }

    internal static async Task LockPaidProofAsync(AppDbContext db, PaidProof proof, CancellationToken ct)
    {
        if (proof.BenefitCompanyId is Guid company)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"Empresas\" WHERE \"Id\" = {company} FOR SHARE", ct);
        if (proof.CycleId is Guid cycle)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM \"SubscriptionPaidCycles\" WHERE \"Id\" = {cycle} FOR SHARE", ct);
    }

    private static IEnumerable<string> BlockingReasons(BookingData data)
    {
        if (data.Booking.Status != ContextBookingStatus.Concluido) yield return "BOOKING_NOT_CONCLUDED";
        if (data.Evidence.Snapshot is null) yield return "FINANCIAL_SNAPSHOT_REQUIRED";
        if (data.Evidence.AttributionNeedsReview) yield return "FINANCIAL_ATTRIBUTION_REVIEW_REQUIRED";
        if (data.Evidence.Snapshot?.PriceCents == 0) yield return "ZERO_PRICE_DECISION_PENDING";
    }

    private static void EnsureWritable(BookingData data)
    {
        var reason = BlockingReasons(data).FirstOrDefault();
        if (reason is not null) throw Conflict(reason, "O atendimento não permite declarar este recebimento. Consulte os impedimentos.");
    }

    private static ManualReceiptReceiverKind ValidateInput(ConfirmManualBookingReceiptInput input)
    {
        if (input.CommandId is not Guid command || command == Guid.Empty ||
            input.ReceiverUserId is not Guid receiver || receiver == Guid.Empty ||
            input.ExpectedCustomerId is not Guid customer || customer == Guid.Empty ||
            input.ExpectedServiceId is not Guid service || service == Guid.Empty ||
            input.ExpectedPriceCents is not long cents || cents < 0 || cents > FinancialMonetaryTerms.MaximumCents ||
            string.IsNullOrWhiteSpace(input.ExpectedCustomerName) || input.ExpectedCustomerName.Length > 150 ||
            string.IsNullOrWhiteSpace(input.ExpectedServiceName) || input.ExpectedServiceName.Length > 150 ||
            !Enum.TryParse<ManualReceiptReceiverKind>(input.ReceiverKind, out var kind) || !Enum.IsDefined(kind) ||
            input.ReceiverKind != kind.ToString()) throw BusinessException.Invalid();
        return kind;
    }

    private static void EnsureExpectations(BookingData data, ConfirmManualBookingReceiptInput input)
    {
        var booking = data.Booking;
        if (data.Evidence.Snapshot is null) throw Conflict("FINANCIAL_SNAPSHOT_REQUIRED", "O atendimento não possui preço capturado verificável.");
        if (input.ExpectedPriceCents != data.Evidence.Snapshot.PriceCents || input.ExpectedCustomerId != booking.CustomerId ||
            input.ExpectedServiceId != booking.ServiceId || input.ExpectedCustomerName != booking.Customer.Name ||
            input.ExpectedServiceName != booking.ServiceName)
            throw Conflict("RECEIPT_EXPECTATION_MISMATCH", "Os dados mudaram. Consulte a prévia e confirme novamente.");
    }

    private static (ManualReceiptPaymentMethod? Method, long Discount) ValidatePayment(ConfirmManualBookingReceiptInput input)
    {
        ManualReceiptPaymentMethod? method = null;
        if (input.PaymentMethod is not null)
        {
            if (!Enum.TryParse<ManualReceiptPaymentMethod>(input.PaymentMethod, out var parsed) || !Enum.IsDefined(parsed) ||
                input.PaymentMethod != parsed.ToString()) throw BusinessException.Invalid();
            method = parsed;
        }
        var discount = input.DiscountCents ?? 0;
        if (discount < 0 || discount > 0 && discount >= input.ExpectedPriceCents) throw BusinessException.Invalid();
        return (method, discount);
    }

    private static void EnsureSameCommand(ManualBookingReceipt receipt, Guid bookingId,
        ConfirmManualBookingReceiptInput input, ManualReceiptReceiverKind kind,
        (ManualReceiptPaymentMethod? Method, long Discount) payment)
    {
        if (receipt.BookingId != bookingId || receipt.ReceiverKind != kind || receipt.ReceiverUserId != input.ReceiverUserId ||
            receipt.PriceCents != input.ExpectedPriceCents || receipt.CustomerId != input.ExpectedCustomerId ||
            receipt.CustomerName != input.ExpectedCustomerName || receipt.ServiceId != input.ExpectedServiceId ||
            receipt.ServiceName != input.ExpectedServiceName || receipt.PaymentMethod != payment.Method ||
            receipt.DiscountCents != payment.Discount)
            throw Conflict("RECEIPT_COMMAND_MISMATCH", "A chave já foi usada com dados diferentes.");
    }

    private static Task<ManualBookingReceipt?> OwnCommandAsync(AppDbContext db, Guid actor, Guid command,
        CancellationToken ct) => db.Set<ManualBookingReceipt>().AsNoTracking()
        .SingleOrDefaultAsync(x => x.ActorId == actor && x.CommandId == command, ct);

    private static ManualBookingReceiptDto Map(ManualBookingReceipt receipt, bool includeFinancialDetails = true) => new(receipt.Id, receipt.BookingId,
        receipt.ReceiverKind.ToString(), receipt.ReceiverUserId, receipt.ReceiverName,
        receipt.PriceCents, receipt.Currency, receipt.ConfirmedAtUtc,
        includeFinancialDetails ? receipt.PaymentMethod?.ToString() : null,
        includeFinancialDetails ? receipt.DiscountCents : null,
        includeFinancialDetails ? receipt.PriceCents - receipt.DiscountCents : null);

    private static bool HasFinancialDetails(ManualBookingReceiptDto receipt) =>
        receipt.PaymentMethod is not null || receipt.DiscountCents is not null || receipt.ReceivedCents is not null;

    private static ManualBookingReceiptDto RedactFinancialDetails(ManualBookingReceiptDto receipt) => receipt with
    {
        PaymentMethod = null,
        DiscountCents = null,
        ReceivedCents = null
    };

    private static string EncodeCursor(Guid actor, string context, Guid? company, DateOnly date, Guid booking) =>
        WebEncoders.Base64UrlEncode(Encoding.ASCII.GetBytes(
            $"1|manual-receipts|{actor:N}|{context}|{company?.ToString("N") ?? "-"}|{date.DayNumber.ToString(CultureInfo.InvariantCulture)}|{booking:N}"));

    private static Cursor DecodeCursor(string cursor, Guid actor, string context, Guid? company)
    {
        if (cursor.Length is < 1 or > 512 || cursor.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not '-' and not '_'))
            throw BusinessException.Invalid();
        string[] parts;
        try { parts = Encoding.ASCII.GetString(WebEncoders.Base64UrlDecode(cursor)).Split('|'); }
        catch (FormatException) { throw BusinessException.Invalid(); }
        if (parts.Length != 7 || parts[0] != "1" || parts[1] != "manual-receipts" || parts[2] != actor.ToString("N") ||
            parts[3] != context || parts[4] != (company?.ToString("N") ?? "-") ||
            !int.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out var day) ||
            day < DateOnly.MinValue.DayNumber || day > DateOnly.MaxValue.DayNumber ||
            !Guid.TryParseExact(parts[6], "N", out var booking) || booking == Guid.Empty) throw BusinessException.Invalid();
        return new(DateOnly.FromDayNumber(day), booking);
    }

    private static BusinessException PaidRequired(ManualReceiptReceiverKind kind) => kind == ManualReceiptReceiverKind.CompanyCash
        ? new(403, "COMPANY_PAID_CYCLE_REQUIRED", "Uma nova declaração exige o direito financeiro pago da modalidade escolhida.")
        : PlanEntitlementPolicy.FinanceBlocked();

    private static BusinessException Conflict(string code, string message) => new(409, code, message);

    internal static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is DbUpdateConcurrencyException || current is PostgresException postgres && postgres.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation)
                return true;
        return false;
    }

    internal sealed class FixedClock(DateTimeOffset instant) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instant;
    }
}
