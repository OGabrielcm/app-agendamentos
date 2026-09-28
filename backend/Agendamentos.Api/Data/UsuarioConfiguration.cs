using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Data;

public sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> entity)
    {
        entity.ToTable("AspNetUsers", table =>
            table.HasCheckConstraint("CK_Usuario_Nome", "length(btrim(\"Nome\")) > 0"));
        entity.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        entity.HasIndex(x => x.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique();
    }
}
