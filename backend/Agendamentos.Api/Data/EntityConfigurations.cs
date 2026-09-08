using NpgsqlTypes;
using Agendamentos.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Data;

public sealed class PrestadorConfiguration : IEntityTypeConfiguration<Prestador>
{
    public void Configure(EntityTypeBuilder<Prestador> entity)
    {
        entity.ToTable("Prestadores", table => table.HasCheckConstraint("CK_Prestador_Nome", "length(btrim(\"Nome\")) > 0"));
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Ativo).HasDefaultValue(true);
    }
}

public sealed class ClienteConfiguration : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> entity)
    {
        entity.ToTable("Clientes", table =>
        {
            table.HasCheckConstraint("CK_Cliente_Nome", "length(btrim(\"Nome\")) > 0");
            table.HasCheckConstraint("CK_Cliente_Telefone", "length(btrim(\"Telefone\")) > 0");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Telefone).HasMaxLength(30).IsRequired();
        entity.Property(x => x.Ativo).HasDefaultValue(true);
    }
}

public sealed class ServicoConfiguration : IEntityTypeConfiguration<Servico>
{
    public void Configure(EntityTypeBuilder<Servico> entity)
    {
        entity.ToTable("Servicos", table =>
        {
            table.HasCheckConstraint("CK_Servico_Nome", "length(btrim(\"Nome\")) > 0");
            table.HasCheckConstraint("CK_Servico_Duracao", "\"DuracaoMinutos\" BETWEEN 1 AND 1439");
            table.HasCheckConstraint("CK_Servico_Preco", "\"Preco\" IS NULL OR \"Preco\" >= 0");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Preco).HasPrecision(12, 2);
        entity.Property(x => x.Ativo).HasDefaultValue(true);
    }
}

public sealed class DisponibilidadeConfiguration : IEntityTypeConfiguration<ServicoDisponibilidade>
{
    public void Configure(EntityTypeBuilder<ServicoDisponibilidade> entity)
    {
        entity.ToTable("ServicoDisponibilidades", table =>
        {
            table.HasCheckConstraint("CK_Disponibilidade_Dia", "\"DiaSemana\" BETWEEN 0 AND 6");
            table.HasCheckConstraint("CK_Disponibilidade_Janela", "\"HorarioAbertura\" < \"HorarioFechamento\"");
            table.HasCheckConstraint("CK_Disponibilidade_Minutos", "EXTRACT(SECOND FROM \"HorarioAbertura\") = 0 AND EXTRACT(SECOND FROM \"HorarioFechamento\") = 0");
        });
        entity.HasKey(x => x.Id);
        entity.HasIndex(x => new { x.ServicoId, x.DiaSemana }).IsUnique();
        entity.Property(x => x.Ativo).HasDefaultValue(true);
        entity.HasOne<Servico>().WithMany().HasForeignKey(x => x.ServicoId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AgendamentoConfiguration : IEntityTypeConfiguration<Agendamento>
{
    public void Configure(EntityTypeBuilder<Agendamento> entity)
    {
        entity.ToTable("Agendamentos", table =>
        {
            table.HasCheckConstraint("CK_Agendamento_Status", "\"Status\" IN ('Agendado', 'Cancelado', 'Concluido')");
            table.HasCheckConstraint("CK_Agendamento_Intervalo", "\"HoraInicio\" < \"HoraFim\"");
            table.HasCheckConstraint("CK_Agendamento_Minutos", "EXTRACT(SECOND FROM \"HoraInicio\") = 0 AND EXTRACT(SECOND FROM \"HoraFim\") = 0");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        entity.Property<NpgsqlRange<DateTime>>("FaixaHorario").HasColumnType("tsrange")
            .HasComputedColumnSql("""tsrange(("Data" + "HoraInicio")::timestamp, ("Data" + "HoraFim")::timestamp, '[)')""", stored: true);
        entity.HasIndex(x => new { x.Data, x.PrestadorId });
        entity.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Servico>().WithMany().HasForeignKey(x => x.ServicoId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne<Prestador>().WithMany().HasForeignKey(x => x.PrestadorId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> entity)
    {
        entity.ToTable("AspNetUsers", table =>
        {
            table.HasCheckConstraint("CK_Usuario_Nome", "length(btrim(\"Nome\")) > 0");
            table.HasCheckConstraint("CK_Usuario_PapelVinculo", "(\"Papel\" = 'Atendente' AND \"PrestadorId\" IS NULL) OR (\"Papel\" = 'Prestador' AND \"PrestadorId\" IS NOT NULL)");
        });
        entity.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        entity.HasIndex(x => x.NormalizedEmail).HasDatabaseName("EmailIndex").IsUnique();
        entity.Property(x => x.Papel).HasConversion<string>().HasMaxLength(20).IsRequired();
        entity.HasOne<Prestador>().WithMany().HasForeignKey(x => x.PrestadorId).OnDelete(DeleteBehavior.Restrict);
    }
}
