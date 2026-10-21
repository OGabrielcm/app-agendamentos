using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Finance;

public sealed class ProfessionalPaymentSettings
{
    public Guid UserId { get; set; }
    public string? PixKey { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class ProfessionalPaymentSettingsConfiguration : IEntityTypeConfiguration<ProfessionalPaymentSettings>
{
    public void Configure(EntityTypeBuilder<ProfessionalPaymentSettings> entity)
    {
        entity.ToTable("ProfessionalPaymentSettings", table =>
            table.HasCheckConstraint("CK_PaymentSettings_PixKey",
                "\"PixKey\" IS NULL OR (length(\"PixKey\") BETWEEN 1 AND 77 AND \"PixKey\" = btrim(\"PixKey\"))"));
        entity.HasKey(x => x.UserId);
        entity.Property(x => x.PixKey).HasMaxLength(77);
        entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed record PixKeyDto(string? PixKey);
public sealed record UpdatePixKeyInput(string? PixKey);

public sealed class ProfessionalPaymentSettingsService(IDbContextFactory<AppDbContext> contexts, TimeProvider clock)
{
    public async Task<PixKeyDto> GetAsync(PersonalExportCredential credential, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(db, clock, ct);
        var key = await db.Set<ProfessionalPaymentSettings>().AsNoTracking()
            .Where(x => x.UserId == credential.Actor).Select(x => x.PixKey).SingleOrDefaultAsync(ct);
        return new(key);
    }

    public async Task<PixKeyDto> UpdateAsync(PersonalExportCredential credential, UpdatePixKeyInput input,
        CancellationToken ct)
    {
        var key = input.PixKey;
        if (key is not null && (key.Length is < 1 or > 77 || key != key.Trim())) throw BusinessException.Invalid();
        await using var db = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(db, clock, ct);
        var row = await db.Set<ProfessionalPaymentSettings>().SingleOrDefaultAsync(x => x.UserId == credential.Actor, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (row is null)
        {
            if (key is null) return new(null);
            db.Set<ProfessionalPaymentSettings>().Add(new() { UserId = credential.Actor, PixKey = key, UpdatedAtUtc = now });
        }
        else
        {
            row.PixKey = key;
            row.UpdatedAtUtc = now;
        }
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new BusinessException(409, "CHAVE_PIX_CONCORRENTE",
                "A chave Pix mudou ao mesmo tempo em outra sessão. Consulte e tente novamente.");
        }
        return new(key);
    }
}
