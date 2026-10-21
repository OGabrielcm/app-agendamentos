using System.ComponentModel.DataAnnotations;
using System.Data;
using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Npgsql;
using NpgsqlTypes;

namespace Agendamentos.Api.Contexts;

public sealed class PersonalTimeBlock
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId { get; set; }
    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public NpgsqlRange<DateTime> TimeRange { get; private set; }
    public required string Reason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class PersonalTimeBlockConfiguration : IEntityTypeConfiguration<PersonalTimeBlock>
{
    public void Configure(EntityTypeBuilder<PersonalTimeBlock> entity)
    {
        entity.ToTable("BloqueiosHorario", table =>
        {
            table.HasCheckConstraint("CK_BloqueioHorario_Periodo", "\"StartsAtUtc\" < \"EndsAtUtc\" AND \"StartTime\" < \"EndTime\"");
            table.HasCheckConstraint("CK_BloqueioHorario_Motivo",
                "length(\"Reason\") BETWEEN 1 AND 60 AND \"Reason\" = btrim(\"Reason\")");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Reason).HasMaxLength(60).IsRequired();
        entity.Property(x => x.StartsAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.EndsAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.TimeRange).HasColumnType("tstzrange")
            .HasComputedColumnSql("tstzrange(\"StartsAtUtc\", \"EndsAtUtc\", '[)')", stored: true);
        entity.HasIndex(x => new { x.OwnerId, x.Date });
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed record TimeBlockDto(Guid Id, DateOnly Date, TimeOnly StartTime, TimeOnly EndTime, string Reason);
public sealed record CreateTimeBlockInput([Required] DateOnly? Date, [Required] TimeOnly? StartTime,
    [Required] TimeOnly? EndTime, [Required] string? Reason);

public sealed class PersonalTimeBlockService(AppDbContext db, AgendaClock agendaClock,
    BookingProposalHoldPolicy holds, TimeProvider time)
{
    public async Task<IReadOnlyList<TimeBlockDto>> ListAsync(Guid actor, DateOnly from, DateOnly to,
        CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 31) throw BusinessException.Invalid();
        return await db.Set<PersonalTimeBlock>().AsNoTracking()
            .Where(x => x.OwnerId == actor && x.Date >= from && x.Date <= to)
            .OrderBy(x => x.Date).ThenBy(x => x.StartTime).ThenBy(x => x.Id)
            .Select(x => new TimeBlockDto(x.Id, x.Date, x.StartTime, x.EndTime, x.Reason)).ToListAsync(ct);
    }

    public async Task<TimeBlockDto> CreateAsync(Guid actor, CreateTimeBlockInput input, CancellationToken ct)
    {
        var reason = input.Reason?.Trim();
        if (input.Date is not DateOnly date || input.StartTime is not TimeOnly start ||
            input.EndTime is not TimeOnly end || end <= start || reason is not { Length: >= 1 and <= 60 })
            throw BusinessException.Invalid();
        var slot = BookingSlotValidator.Validate(date, start, (int)(end - start).TotalMinutes, agendaClock);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (!await db.Users.AnyAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct))
                throw BusinessException.Forbidden();
            if (await db.ContextBookings.AnyAsync(x => x.ProfessionalId == actor &&
                x.Status != ContextBookingStatus.Cancelado &&
                x.StartsAtUtc < slot.EndsAtUtc && x.EndsAtUtc > slot.StartsAtUtc, ct))
                throw new BusinessException(409, "HORARIO_OCUPADO",
                    "Há atendimentos nesse intervalo. Remarque ou cancele antes de bloquear.");
            await holds.EnsureAvailableAsync(actor, null, null, Guid.Empty, slot.StartsAtUtc, slot.EndsAtUtc,
                null, ct);
            var block = new PersonalTimeBlock
            {
                OwnerId = actor,
                Date = date,
                StartTime = start,
                EndTime = slot.End,
                StartsAtUtc = slot.StartsAtUtc,
                EndsAtUtc = slot.EndsAtUtc,
                Reason = reason,
                CreatedAtUtc = time.GetUtcNow().UtcDateTime
            };
            db.Set<PersonalTimeBlock>().Add(block);
            Audit(actor, "BloqueioHorario.Criado", block.Id);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new(block.Id, block.Date, block.StartTime, block.EndTime, block.Reason);
        }
        catch (Exception error) when (Conflict(error) is { } conflict)
        {
            throw conflict;
        }
    }

    public async Task DeleteAsync(Guid actor, Guid id, CancellationToken ct)
    {
        var block = await db.Set<PersonalTimeBlock>().SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == actor, ct)
            ?? throw BusinessException.NotFound();
        db.Set<PersonalTimeBlock>().Remove(block);
        Audit(actor, "BloqueioHorario.Removido", block.Id);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw BusinessException.NotFound();
        }
    }

    private void Audit(Guid actor, string action, Guid resourceId) => db.AuditEvents.Add(new AuditEvent
    {
        ActorId = actor,
        Action = action,
        ResourceId = resourceId,
        OccurredAt = time.GetUtcNow().UtcDateTime
    });

    private static BusinessException? Conflict(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is not PostgresException postgres) continue;
            if (postgres.SqlState == PostgresErrorCodes.ExclusionViolation)
                return new BusinessException(409, "HORARIO_BLOQUEADO", "Já existe um bloqueio nesse horário.");
            if (postgres.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
                return new BusinessException(409, "CONCORRENCIA_REPETIR",
                    "A agenda mudou ao mesmo tempo. Atualize e tente novamente.");
        }
        return null;
    }
}
