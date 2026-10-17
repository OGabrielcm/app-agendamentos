using Agendamentos.Api.Companies;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Contexts;

// O catálogo do MVP permanece separado; não há contexto confiável para seus registros antigos.
public sealed class ContextService
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? PersonalOwnerId { get; set; }
    public Usuario? PersonalOwner { get; set; }
    public Guid? CompanyId { get; set; }
    public Empresa? Company { get; set; }
    public Guid? ProfessionalOwnerId { get; set; }
    public Usuario? ProfessionalOwner { get; set; }
    public required string Name { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class ContextServiceConfiguration : IEntityTypeConfiguration<ContextService>
{
    public void Configure(EntityTypeBuilder<ContextService> entity)
    {
        entity.ToTable("ServicosContextuais", table =>
        {
            table.HasCheckConstraint("CK_ServicoContextual_Dono",
                "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
            table.HasCheckConstraint("CK_ServicoContextual_Profissional",
                "\"ProfessionalOwnerId\" IS NULL OR \"CompanyId\" IS NOT NULL");
            table.HasCheckConstraint("CK_ServicoContextual_Nome", "length(btrim(\"Name\")) > 0");
            table.HasCheckConstraint("CK_ServicoContextual_Duracao", "\"DurationMinutes\" BETWEEN 1 AND 1439");
            table.HasCheckConstraint("CK_ServicoContextual_Preco", "\"Price\" >= 0");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Price).HasPrecision(12, 2);
        entity.Property(x => x.Active).HasDefaultValue(true);
        entity.HasIndex(x => new { x.PersonalOwnerId, x.Name });
        entity.HasIndex(x => new { x.CompanyId, x.ProfessionalOwnerId, x.Name });
        entity.HasOne(x => x.PersonalOwner).WithMany().HasForeignKey(x => x.PersonalOwnerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.ProfessionalOwner).WithMany().HasForeignKey(x => x.ProfessionalOwnerId).OnDelete(DeleteBehavior.Restrict);
    }
}
