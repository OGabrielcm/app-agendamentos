using Agendamentos.Api.Accounts;
using Agendamentos.Api.Data;
using Agendamentos.Api.Models;
using Agendamentos.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Accounts;

public sealed class ProfessionalProfile
{
    public Guid UserId { get; set; }
    public string? Profession { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class ProfessionalProfileConfiguration : IEntityTypeConfiguration<ProfessionalProfile>
{
    public void Configure(EntityTypeBuilder<ProfessionalProfile> entity)
    {
        entity.ToTable("PerfisProfissionais", table =>
            table.HasCheckConstraint("CK_PerfilProfissional_Profissao",
                "\"Profession\" IS NULL OR (length(\"Profession\") BETWEEN 1 AND 60 AND \"Profession\" = btrim(\"Profession\"))"));
        entity.HasKey(x => x.UserId);
        entity.Property(x => x.Profession).HasMaxLength(60);
        entity.Property(x => x.UpdatedAtUtc).HasColumnType("timestamp with time zone");
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed record ProfessionalProfileDto(string Nome, string Email, string? WhatsApp, string? Profession);
public sealed record UpdateProfessionalProfileInput(string? Nome, string? WhatsApp, string? Profession);

public sealed class ProfessionalProfileService(IDbContextFactory<AppDbContext> contexts, TimeProvider clock)
{
    public async Task<ProfessionalProfileDto> GetAsync(PersonalExportCredential credential, CancellationToken ct)
    {
        await using var db = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(db, clock, ct);
        return await ReadAsync(db, credential.Actor, ct);
    }

    public async Task<ProfessionalProfileDto> UpdateAsync(PersonalExportCredential credential,
        UpdateProfessionalProfileInput input, CancellationToken ct)
    {
        var name = InputText.Required(input.Nome, 150);
        var phone = string.IsNullOrWhiteSpace(input.WhatsApp) ? null : new string(input.WhatsApp.Where(char.IsDigit).ToArray());
        if (phone is { Length: < 10 or > 13 }) throw BusinessException.Invalid();
        var profession = string.IsNullOrWhiteSpace(input.Profession) ? null : input.Profession.Trim();
        if (profession is { Length: > 60 }) throw BusinessException.Invalid();
        await using var db = await contexts.CreateDbContextAsync(ct);
        await credential.VerifyAsync(db, clock, ct);
        var user = await db.Users.SingleAsync(x => x.Id == credential.Actor, ct);
        user.Nome = name;
        user.PhoneNumber = phone;
        var profile = await db.Set<ProfessionalProfile>().SingleOrDefaultAsync(x => x.UserId == credential.Actor, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (profile is null)
        {
            if (profession is not null)
                db.Set<ProfessionalProfile>().Add(new() { UserId = credential.Actor, Profession = profession, UpdatedAtUtc = now });
        }
        else
        {
            profile.Profession = profession;
            profile.UpdatedAtUtc = now;
        }
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw new BusinessException(409, "PERFIL_CONCORRENTE",
                "O perfil mudou ao mesmo tempo em outra sessão. Consulte e tente novamente.");
        }
        return await ReadAsync(db, credential.Actor, ct);
    }

    private static async Task<ProfessionalProfileDto> ReadAsync(AppDbContext db, Guid actor, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().Where(x => x.Id == actor)
            .Select(x => new { x.Nome, x.Email, x.PhoneNumber }).SingleAsync(ct);
        var profession = await db.Set<ProfessionalProfile>().AsNoTracking().Where(x => x.UserId == actor)
            .Select(x => x.Profession).SingleOrDefaultAsync(ct);
        return new(user.Nome, user.Email ?? "", user.PhoneNumber, profession);
    }
}
