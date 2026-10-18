using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Companies;

public sealed class Empresa
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Nome { get; set; }
    public Guid ProprietarioId { get; set; }
    public Usuario Proprietario { get; set; } = null!;
    public int LimiteEspacos { get; set; } = 5;
    // A empresa pode ser configurada antes da integração de cobrança, mas não operar sem assinatura.
    public bool AssinaturaAtiva { get; set; }
    public bool PilotoAtivo { get; set; }
    public bool OperacaoHabilitada => CompanyAccess.Enabled(AssinaturaAtiva, PilotoAtivo);
    public ModoCatalogo ModoCatalogo { get; set; } = ModoCatalogo.Centralizado;
    public bool AllowCustomerOverlap { get; set; }
    public int CancellationNoticeHours { get; set; } = 12;
}

public enum ModoCatalogo { Centralizado, PorProfissional }

public sealed class EspacoEmpresa
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public Empresa Empresa { get; set; } = null!;
    public required string Nome { get; set; }
    public bool Ativo { get; set; } = true;
}

public enum PapelVinculo { Atendente, Profissional }
public enum EstadoVinculo { Pendente, Ativo, Encerrado }

public sealed class VinculoEmpresa
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EmpresaId { get; set; }
    public Empresa Empresa { get; set; } = null!;
    public Guid UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public PapelVinculo Papel { get; set; }
    public EstadoVinculo Estado { get; set; } = EstadoVinculo.Pendente;
    public Guid? AcceptedInvitationId { get; set; }
}

public sealed class PermissaoVinculo
{
    public Guid VinculoId { get; set; }
    public VinculoEmpresa Vinculo { get; set; } = null!;
    public required string Funcao { get; set; }
    public bool Permitida { get; set; } = true;
    public Guid ConcedidaPorId { get; set; }
    public DateTime ConcedidaEm { get; set; }
}

public sealed class EmpresaConfiguration : IEntityTypeConfiguration<Empresa>
{
    public void Configure(EntityTypeBuilder<Empresa> entity)
    {
        entity.ToTable("Empresas", table =>
        {
            table.HasCheckConstraint("CK_Empresa_Nome", "length(btrim(\"Nome\")) > 0");
            table.HasCheckConstraint("CK_Empresa_LimiteEspacos", "\"LimiteEspacos\" IN (5, 10, 20)");
            table.HasCheckConstraint("CK_Empresa_ModoCatalogo", "\"ModoCatalogo\" IN ('Centralizado', 'PorProfissional')");
            table.HasCheckConstraint("CK_Empresa_PrazoCancelamento", "\"CancellationNoticeHours\" BETWEEN 0 AND 168");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        entity.Property(x => x.LimiteEspacos).HasDefaultValue(5);
        entity.Property(x => x.AssinaturaAtiva).HasDefaultValue(false);
        entity.Property(x => x.PilotoAtivo).HasDefaultValue(false);
        entity.Ignore(x => x.OperacaoHabilitada);
        entity.Property(x => x.ModoCatalogo).HasConversion<string>().HasMaxLength(30).HasDefaultValue(ModoCatalogo.Centralizado);
        entity.Property(x => x.AllowCustomerOverlap).HasDefaultValue(false);
        entity.Property(x => x.CancellationNoticeHours).HasDefaultValue(12);
        entity.HasOne(x => x.Proprietario).WithMany().HasForeignKey(x => x.ProprietarioId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EspacoEmpresaConfiguration : IEntityTypeConfiguration<EspacoEmpresa>
{
    public void Configure(EntityTypeBuilder<EspacoEmpresa> entity)
    {
        entity.ToTable("EspacosEmpresa", table => table.HasCheckConstraint("CK_EspacoEmpresa_Nome", "length(btrim(\"Nome\")) > 0"));
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Ativo).HasDefaultValue(true);
        entity.HasIndex(x => new { x.EmpresaId, x.Ativo });
        entity.HasOne(x => x.Empresa).WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class VinculoEmpresaConfiguration : IEntityTypeConfiguration<VinculoEmpresa>
{
    public void Configure(EntityTypeBuilder<VinculoEmpresa> entity)
    {
        entity.ToTable("VinculosEmpresa");
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Papel).HasConversion<string>().HasMaxLength(20).IsRequired();
        entity.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20).IsRequired();
        entity.HasIndex(x => new { x.EmpresaId, x.UsuarioId }).IsUnique();
        entity.HasOne<CompanyInvitation>().WithMany().HasForeignKey(x => x.AcceptedInvitationId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Empresa).WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PermissaoVinculoConfiguration : IEntityTypeConfiguration<PermissaoVinculo>
{
    public void Configure(EntityTypeBuilder<PermissaoVinculo> entity)
    {
        entity.ToTable("PermissoesVinculo");
        entity.HasKey(x => new { x.VinculoId, x.Funcao });
        entity.Property(x => x.Funcao).HasMaxLength(60).IsRequired();
        entity.Property(x => x.Permitida).HasDefaultValue(true);
        entity.HasOne(x => x.Vinculo).WithMany().HasForeignKey(x => x.VinculoId).OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ConcedidaPorId).OnDelete(DeleteBehavior.Restrict);
    }
}
