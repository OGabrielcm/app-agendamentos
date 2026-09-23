using Agendamentos.Api.Companies;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Contexts;

// Os cadastros do MVP continuam na tabela Clientes sem atribuição presumida a uma pessoa ou empresa.
public sealed class ContextCustomer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? PersonalOwnerId { get; set; }
    public Usuario? PersonalOwner { get; set; }
    public Guid? CompanyId { get; set; }
    public Empresa? Company { get; set; }
    public Guid RegisteredById { get; set; }
    public Usuario RegisteredBy { get; set; } = null!;
    public required string Name { get; set; }
    public required string Email { get; set; }
    public required string Mobile { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class ContextCustomerConfiguration : IEntityTypeConfiguration<ContextCustomer>
{
    public void Configure(EntityTypeBuilder<ContextCustomer> entity)
    {
        entity.ToTable("ClientesContextuais", table =>
        {
            table.HasCheckConstraint("CK_ClienteContextual_Dono",
                "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
            table.HasCheckConstraint("CK_ClienteContextual_Nome", "length(btrim(\"Name\")) > 0");
            table.HasCheckConstraint("CK_ClienteContextual_Email", "length(btrim(\"Email\")) > 0");
            table.HasCheckConstraint("CK_ClienteContextual_Celular", "length(btrim(\"Mobile\")) > 0");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Email).HasMaxLength(256).IsRequired();
        entity.Property(x => x.Mobile).HasMaxLength(30).IsRequired();
        entity.Property(x => x.Active).HasDefaultValue(true);
        entity.HasIndex(x => new { x.PersonalOwnerId, x.Name });
        entity.HasIndex(x => new { x.CompanyId, x.Name });
        entity.HasOne(x => x.PersonalOwner).WithMany().HasForeignKey(x => x.PersonalOwnerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.RegisteredBy).WithMany().HasForeignKey(x => x.RegisteredById).OnDelete(DeleteBehavior.Restrict);
    }
}
