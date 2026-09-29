using System.Globalization;
using Agendamentos.Api.Contexts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Agendamentos.Api.Communications;

// Faz parte da mesma unidade de trabalho da agenda; nenhum e-mail sai desta classe.
public sealed class NotificationPlanner(AppDbContext db, TimeProvider clock, AgendaClock agendaClock)
{
    private static readonly CultureInfo Portuguese = CultureInfo.GetCultureInfo("pt-BR");

    public void BookingCreated(ContextBooking booking, ContextCustomer customer)
    {
        Add(booking, customer, NotificationKind.Confirmation, clock.GetUtcNow().UtcDateTime,
            "Agendamento confirmado", Describe(customer.Name, booking, "confirmado"));
        AddReminders(booking, customer);
    }

    public void SeriesCreated(Guid seriesId, IReadOnlyList<ContextBooking> bookings, ContextCustomer customer)
    {
        if (bookings.Count == 0) throw new ArgumentException("A série precisa de ocorrências.", nameof(bookings));
        var first = bookings[0];
        var now = clock.GetUtcNow().UtcDateTime;
        db.NotificationJobs.Add(new NotificationJob
        {
            SeriesId = seriesId,
            CustomerId = customer.Id,
            PersonalOwnerId = first.PersonalOwnerId,
            CompanyId = first.CompanyId,
            Kind = NotificationKind.SeriesConfirmation,
            RecipientEmail = customer.Email,
            Subject = "Série de atendimentos confirmada",
            Body = DescribeSeries(customer.Name, bookings),
            DueAtUtc = now,
            NextAttemptAtUtc = now,
            CreatedAtUtc = now
        });
        foreach (var booking in bookings) AddReminders(booking, customer);
    }

    public void BookingChangeProposed(BookingChangeProposal proposal, ContextBooking booking,
        ContextCustomer customer)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var destination = proposal.CompanyId is null ? "" :
            $" com {proposal.Professional.Nome}" +
            (proposal.Space is null ? "" : $" em {proposal.Space.Nome}");
        db.NotificationJobs.Add(new NotificationJob
        {
            BookingId = booking.Id,
            Booking = booking,
            BookingStartsAtUtc = booking.StartsAtUtc,
            ProposalId = proposal.Id,
            Proposal = proposal,
            CustomerId = customer.Id,
            Customer = customer,
            PersonalOwnerId = booking.PersonalOwnerId,
            CompanyId = booking.CompanyId,
            Kind = NotificationKind.ChangeProposed,
            RecipientEmail = customer.Email,
            Subject = "Proposta de mudança do atendimento",
            Body = $"Olá, {customer.Name}. Foi proposta uma mudança do seu atendimento de {booking.ServiceName} " +
                $"para {proposal.Date.ToString("dd/MM/yyyy", Portuguese)} às {proposal.StartTime:HH:mm} " +
                $"({agendaClock.ZoneId}){destination}. O horário original continua confirmado até sua resposta pelo link individual.",
            DueAtUtc = now,
            NextAttemptAtUtc = now,
            CreatedAtUtc = now
        });
    }

    public static async Task CancelProposalNoticeAsync(AppDbContext db, Guid proposalId,
        CancellationToken ct)
    {
        var jobs = await db.NotificationJobs.Where(x => x.ProposalId == proposalId &&
            (x.Status == NotificationStatus.Queued || x.Status == NotificationStatus.Failed))
            .ToListAsync(ct);
        foreach (var job in jobs) job.Status = NotificationStatus.Cancelled;
    }

    public async Task BookingRescheduledAsync(ContextBooking booking, ContextCustomer customer, CancellationToken ct)
    {
        await BookingChangedAsync(booking, customer, "Atendimento reagendado",
            Describe(customer.Name, booking, "reagendado"), ct);
    }

    public Task BookingTransferredAsync(ContextBooking booking, ContextCustomer customer,
        string professionalName, string? spaceName, CancellationToken ct) =>
        BookingChangedAsync(booking, customer, "Atendimento alterado",
            $"Olá, {customer.Name}. Seu atendimento de {booking.ServiceName} foi alterado para " +
            $"{booking.Date.ToString("dd/MM/yyyy", Portuguese)} às {booking.StartTime:HH:mm} " +
            $"({agendaClock.ZoneId}), com {professionalName}" +
            (spaceName is null ? "." : $" em {spaceName}."), ct);

    private async Task BookingChangedAsync(ContextBooking booking, ContextCustomer customer,
        string subject, string body, CancellationToken ct)
    {
        await CancelUncapturedAsync(booking.Id, ct);
        Add(booking, customer, NotificationKind.Rescheduled, clock.GetUtcNow().UtcDateTime,
            subject, body);
        AddReminders(booking, customer);
        await RefreshQueuedSeriesAsync(booking.SeriesId, customer.Name, ct);
    }

    public async Task BookingCancelledAsync(ContextBooking booking, ContextCustomer customer, CancellationToken ct)
    {
        await CancelUncapturedAsync(booking.Id, ct);
        Add(booking, customer, NotificationKind.Cancelled, clock.GetUtcNow().UtcDateTime,
            "Atendimento cancelado", Describe(customer.Name, booking, "cancelado"));
        await RefreshQueuedSeriesAsync(booking.SeriesId, customer.Name, ct);
    }

    public async Task OutcomeRecordedAsync(Guid bookingId, CancellationToken ct)
    {
        var reminders = await db.NotificationJobs.Where(x => x.BookingId == bookingId &&
            (x.Kind == NotificationKind.Reminder24Hours || x.Kind == NotificationKind.Reminder1Hour) &&
            (x.Status == NotificationStatus.Queued || x.Status == NotificationStatus.Failed)).ToListAsync(ct);
        foreach (var reminder in reminders) reminder.Status = NotificationStatus.Cancelled;
    }

    public async Task CustomerEmailChangedAsync(Guid customerId, string email, CancellationToken ct)
    {
        var pending = await db.NotificationJobs.Where(x => x.CustomerId == customerId &&
            (x.Status == NotificationStatus.Queued || x.Status == NotificationStatus.Failed)).ToListAsync(ct);
        foreach (var job in pending) job.RecipientEmail = email;
    }

    private void AddReminders(ContextBooking booking, ContextCustomer customer)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var (kind, offset) in new[]
        {
            (NotificationKind.Reminder24Hours, TimeSpan.FromHours(24)),
            (NotificationKind.Reminder1Hour, TimeSpan.FromHours(1))
        })
        {
            var due = booking.StartsAtUtc - offset;
            if (due <= now) continue;
            Add(booking, customer, kind, due, "Lembrete do atendimento",
                Describe(customer.Name, booking, "marcado"));
        }
    }

    private void Add(ContextBooking booking, ContextCustomer customer, NotificationKind kind,
        DateTime due, string subject, string body)
    {
        db.NotificationJobs.Add(new NotificationJob
        {
            BookingId = booking.Id,
            Booking = booking,
            BookingStartsAtUtc = booking.StartsAtUtc,
            CustomerId = customer.Id,
            Customer = customer,
            PersonalOwnerId = booking.PersonalOwnerId,
            CompanyId = booking.CompanyId,
            Kind = kind,
            RecipientEmail = customer.Email,
            Subject = subject,
            Body = body,
            DueAtUtc = due,
            NextAttemptAtUtc = due,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        });
    }

    private async Task CancelUncapturedAsync(Guid bookingId, CancellationToken ct)
    {
        var pending = await db.NotificationJobs.Where(x => x.BookingId == bookingId &&
            (x.Status == NotificationStatus.Queued || x.Status == NotificationStatus.Failed)).ToListAsync(ct);
        foreach (var job in pending) job.Status = NotificationStatus.Cancelled;
    }

    private async Task RefreshQueuedSeriesAsync(Guid? seriesId, string customerName, CancellationToken ct)
    {
        if (seriesId is not Guid id) return;
        var summary = await db.NotificationJobs.SingleOrDefaultAsync(x => x.SeriesId == id &&
            x.Kind == NotificationKind.SeriesConfirmation &&
            (x.Status == NotificationStatus.Queued || x.Status == NotificationStatus.Failed), ct);
        if (summary is null) return;
        var bookings = await db.ContextBookings.Where(x => x.SeriesId == id).ToListAsync(ct);
        var active = bookings.Where(x => x.Status == ContextBookingStatus.Agendado).ToArray();
        if (active.Length == 0) summary.Status = NotificationStatus.Cancelled;
        else summary.Body = DescribeSeries(customerName, active);
    }

    private string Describe(string customerName, ContextBooking booking, string status) =>
        $"Olá, {customerName}. Seu atendimento de {booking.ServiceName} foi {status} para " +
        $"{booking.Date.ToString("dd/MM/yyyy", Portuguese)} às {booking.StartTime:HH:mm} " +
        $"({agendaClock.ZoneId}).";

    private string DescribeSeries(string customerName, IEnumerable<ContextBooking> bookings)
    {
        var items = bookings.OrderBy(x => x.StartsAtUtc)
            .Select(x => $"{x.Date.ToString("dd/MM/yyyy", Portuguese)} às {x.StartTime:HH:mm}");
        return $"Olá, {customerName}. Seus atendimentos estão confirmados para: " +
            string.Join("; ", items) + $" ({agendaClock.ZoneId}).";
    }
}
