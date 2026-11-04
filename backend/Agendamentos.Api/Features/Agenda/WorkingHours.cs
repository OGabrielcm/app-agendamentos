using System.ComponentModel.DataAnnotations;
using System.Data;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Npgsql;

namespace Agendamentos.Api.Contexts;

public sealed class ProfessionalWorkingHours
{
    public Guid UserId { get; set; }
    public int DayOfWeek { get; set; }
    public int Position { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
}

public sealed class ProfessionalWorkingHoursConfiguration : IEntityTypeConfiguration<ProfessionalWorkingHours>
{
    public void Configure(EntityTypeBuilder<ProfessionalWorkingHours> entity)
    {
        entity.ToTable("HorariosAtendimento", table =>
        {
            table.HasCheckConstraint("CK_HorarioAtendimento_Dia", "\"DayOfWeek\" BETWEEN 0 AND 6");
            table.HasCheckConstraint("CK_HorarioAtendimento_Posicao", "\"Position\" BETWEEN 1 AND 2");
            table.HasCheckConstraint("CK_HorarioAtendimento_Periodo", "\"StartTime\" < \"EndTime\"");
        });
        entity.HasKey(x => new { x.UserId, x.DayOfWeek, x.Position });
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed record WorkingIntervalDto(TimeOnly StartTime, TimeOnly EndTime);
public sealed record WorkingDayDto(int DayOfWeek, IReadOnlyList<WorkingIntervalDto> Intervals);
public sealed record WorkingHoursDto(bool Configured, IReadOnlyList<WorkingDayDto> Days);
public sealed record WorkingIntervalInput([Required] TimeOnly? StartTime, [Required] TimeOnly? EndTime);
public sealed record WorkingDayInput([Required] int? DayOfWeek, [Required] IReadOnlyList<WorkingIntervalInput>? Intervals);
public sealed record UpdateWorkingHoursInput([Required] IReadOnlyList<WorkingDayInput>? Days);

public sealed class WorkingHoursService(AppDbContext db, TimeProvider time)
{
    private static readonly TimeOnly DefaultStart = new(9, 0);
    private static readonly TimeOnly DefaultEnd = new(19, 0);
    private const long Step = 15 * TimeSpan.TicksPerMinute;

    public async Task<WorkingHoursDto> GetAsync(Guid actor, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(x => x.Id == actor, ct)) throw BusinessException.Forbidden();
        var saved = await db.ContextBookingSettings.AsNoTracking().Where(x => x.UserId == actor)
            .Select(x => x.WorkingHoursSavedAtUtc).SingleOrDefaultAsync(ct);
        if (saved is null) return Default();
        var rows = await db.Set<ProfessionalWorkingHours>().AsNoTracking().Where(x => x.UserId == actor)
            .OrderBy(x => x.DayOfWeek).ThenBy(x => x.Position).ToListAsync(ct);
        return new(true, Enumerable.Range(0, 7).Select(day => new WorkingDayDto(day,
            rows.Where(x => x.DayOfWeek == day).Select(x => new WorkingIntervalDto(x.StartTime, x.EndTime))
                .ToList())).ToList());
    }

    public async Task<WorkingHoursDto> UpdateAsync(Guid actor, UpdateWorkingHoursInput input, CancellationToken ct)
    {
        var rows = Validate(actor, input);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (!await db.Users.AnyAsync(x => x.Id == actor && x.AccessEnabled && !x.PendingInvitation, ct))
                throw BusinessException.Forbidden();
            var settings = await db.ContextBookingSettings.SingleOrDefaultAsync(x => x.UserId == actor, ct);
            var now = time.GetUtcNow().UtcDateTime;
            if (settings is null)
                db.ContextBookingSettings.Add(new ContextBookingSettings { UserId = actor, WorkingHoursSavedAtUtc = now });
            else
                settings.WorkingHoursSavedAtUtc = now;
            db.Set<ProfessionalWorkingHours>().RemoveRange(
                await db.Set<ProfessionalWorkingHours>().Where(x => x.UserId == actor).ToListAsync(ct));
            await db.SaveChangesAsync(ct);
            db.Set<ProfessionalWorkingHours>().AddRange(rows);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception error) when (Concurrent(error))
        {
            throw new BusinessException(409, "CONCORRENCIA_REPETIR",
                "O horário de atendimento mudou ao mesmo tempo. Atualize e tente novamente.");
        }
        return await GetAsync(actor, ct);
    }

    private static List<ProfessionalWorkingHours> Validate(Guid actor, UpdateWorkingHoursInput input)
    {
        if (input.Days is not { Count: <= 7 } days || days.Any(x => x is null || x.DayOfWeek is not (>= 0 and <= 6) ||
                x.Intervals is not { Count: <= 2 } || x.Intervals.Any(i => i?.StartTime is null || i.EndTime is null)) ||
            days.Select(x => x.DayOfWeek).Distinct().Count() != days.Count)
            throw BusinessException.Invalid();
        var rows = new List<ProfessionalWorkingHours>();
        foreach (var day in days)
        {
            TimeOnly? previousEnd = null;
            var position = 0;
            foreach (var interval in day.Intervals!)
            {
                var start = interval.StartTime!.Value;
                var end = interval.EndTime!.Value;
                if (start.Ticks % Step != 0 || end.Ticks % Step != 0 || start >= end ||
                    previousEnd is TimeOnly last && start < last)
                    throw BusinessException.Invalid();
                previousEnd = end;
                rows.Add(new ProfessionalWorkingHours
                {
                    UserId = actor,
                    DayOfWeek = day.DayOfWeek!.Value,
                    Position = ++position,
                    StartTime = start,
                    EndTime = end
                });
            }
        }
        return rows;
    }

    private static WorkingHoursDto Default() => new(false, Enumerable.Range(0, 7).Select(day =>
        new WorkingDayDto(day, day == 0 ? [] : [new WorkingIntervalDto(DefaultStart, DefaultEnd)])).ToList());

    private static bool Concurrent(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is PostgresException
                {
                    SqlState: PostgresErrorCodes.SerializationFailure or
                PostgresErrorCodes.DeadlockDetected or PostgresErrorCodes.UniqueViolation
                })
                return true;
        return false;
    }
}
