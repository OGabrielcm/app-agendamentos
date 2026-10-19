using Agendamentos.Api.Companies;
using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Contexts;

public enum CustomerDuplicateReviewStatus { Pending, Different, Merged }

public sealed class CustomerDuplicateReview
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? PersonalOwnerId { get; set; }
    public Usuario? PersonalOwner { get; set; }
    public Guid? CompanyId { get; set; }
    public Empresa? Company { get; set; }
    public Guid FirstCustomerId { get; set; }
    public ContextCustomer FirstCustomer { get; set; } = null!;
    public Guid SecondCustomerId { get; set; }
    public ContextCustomer SecondCustomer { get; set; } = null!;
    public bool EmailMatches { get; set; }
    public bool MobileMatches { get; set; }
    public CustomerDuplicateReviewStatus Status { get; set; } = CustomerDuplicateReviewStatus.Pending;
    public DateTime CreatedAtUtc { get; set; }
    public Guid InitialDetectedById { get; set; }
    public Usuario InitialDetectedBy { get; set; } = null!;
    public DateTime? DecidedAtUtc { get; set; }
    public Guid? DecidedById { get; set; }
    public Usuario? DecidedBy { get; set; }
    public Guid? SurvivorCustomerId { get; set; }
    public Guid? NameSourceCustomerId { get; set; }
    public Guid? EmailSourceCustomerId { get; set; }
    public Guid? MobileSourceCustomerId { get; set; }
    public Guid? ActiveSourceCustomerId { get; set; }
}

public sealed class CustomerDuplicateReviewConfiguration : IEntityTypeConfiguration<CustomerDuplicateReview>
{
    public void Configure(EntityTypeBuilder<CustomerDuplicateReview> entity)
    {
        entity.ToTable("RevisoesClientesSemelhantes", table =>
        {
            table.HasCheckConstraint("CK_RevisaoClientes_Dono", "num_nonnulls(\"PersonalOwnerId\", \"CompanyId\") = 1");
            table.HasCheckConstraint("CK_RevisaoClientes_Par", "\"FirstCustomerId\" < \"SecondCustomerId\"");
            table.HasCheckConstraint("CK_RevisaoClientes_Coincidencia", "\"EmailMatches\" OR \"MobileMatches\"");
            table.HasCheckConstraint("CK_RevisaoClientes_Decisao",
                "(\"Status\" = 'Pending' AND \"DecidedAtUtc\" IS NULL AND \"DecidedById\" IS NULL AND " +
                "\"SurvivorCustomerId\" IS NULL AND \"NameSourceCustomerId\" IS NULL AND " +
                "\"EmailSourceCustomerId\" IS NULL AND \"MobileSourceCustomerId\" IS NULL AND " +
                "\"ActiveSourceCustomerId\" IS NULL) OR " +
                "(\"Status\" = 'Different' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND " +
                "\"DecidedAtUtc\" >= \"CreatedAtUtc\" AND \"SurvivorCustomerId\" IS NULL AND " +
                "\"NameSourceCustomerId\" IS NULL AND \"EmailSourceCustomerId\" IS NULL AND " +
                "\"MobileSourceCustomerId\" IS NULL AND \"ActiveSourceCustomerId\" IS NULL) OR " +
                "(\"Status\" = 'Merged' AND \"DecidedAtUtc\" IS NOT NULL AND \"DecidedById\" IS NOT NULL AND " +
                "\"DecidedAtUtc\" >= \"CreatedAtUtc\" AND \"SurvivorCustomerId\" IS NOT NULL AND " +
                "\"NameSourceCustomerId\" IS NOT NULL AND \"EmailSourceCustomerId\" IS NOT NULL AND " +
                "\"MobileSourceCustomerId\" IS NOT NULL AND \"ActiveSourceCustomerId\" IS NOT NULL)");
            table.HasCheckConstraint("CK_RevisaoClientes_UnificacaoEscolhas",
                "(\"Status\" <> 'Merged' AND \"SurvivorCustomerId\" IS NULL AND \"NameSourceCustomerId\" IS NULL AND " +
                "\"EmailSourceCustomerId\" IS NULL AND \"MobileSourceCustomerId\" IS NULL AND \"ActiveSourceCustomerId\" IS NULL) OR " +
                "(\"Status\" = 'Merged' AND \"SurvivorCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND " +
                "\"NameSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND " +
                "\"EmailSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND " +
                "\"MobileSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\") AND " +
                "\"ActiveSourceCustomerId\" IN (\"FirstCustomerId\", \"SecondCustomerId\"))");
        });
        entity.HasKey(x => x.Id);
        entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
        entity.Property(x => x.CreatedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.DecidedAtUtc).HasColumnType("timestamp with time zone");
        entity.Property(x => x.SurvivorCustomerId);
        entity.Property(x => x.NameSourceCustomerId);
        entity.Property(x => x.EmailSourceCustomerId);
        entity.Property(x => x.MobileSourceCustomerId);
        entity.Property(x => x.ActiveSourceCustomerId);
        entity.HasIndex(x => new { x.PersonalOwnerId, x.FirstCustomerId, x.SecondCustomerId }).IsUnique()
            .HasFilter("\"PersonalOwnerId\" IS NOT NULL");
        entity.HasIndex(x => new { x.CompanyId, x.FirstCustomerId, x.SecondCustomerId }).IsUnique()
            .HasFilter("\"CompanyId\" IS NOT NULL");
        entity.HasIndex(x => new { x.PersonalOwnerId, x.Status, x.CreatedAtUtc, x.Id });
        entity.HasIndex(x => new { x.CompanyId, x.Status, x.CreatedAtUtc, x.Id });
        entity.HasOne(x => x.PersonalOwner).WithMany().HasForeignKey(x => x.PersonalOwnerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.FirstCustomer).WithMany().HasForeignKey(x => x.FirstCustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.SecondCustomer).WithMany().HasForeignKey(x => x.SecondCustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.InitialDetectedBy).WithMany().HasForeignKey(x => x.InitialDetectedById).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.DecidedBy).WithMany().HasForeignKey(x => x.DecidedById).OnDelete(DeleteBehavior.Restrict);
    }
}

public enum CustomerIdentityMergeRole { Source, Survivor }

public sealed class CustomerIdentityMergeMember
{
    public Guid CustomerId { get; set; }
    public ContextCustomer Customer { get; set; } = null!;
    public Guid ReviewId { get; set; }
    public CustomerDuplicateReview Review { get; set; } = null!;
    public CustomerIdentityMergeRole Role { get; set; }
}

public sealed class CustomerIdentityMergeMemberConfiguration : IEntityTypeConfiguration<CustomerIdentityMergeMember>
{
    public void Configure(EntityTypeBuilder<CustomerIdentityMergeMember> entity)
    {
        entity.ToTable("CustomerIdentityMergeMember", table =>
            table.HasCheckConstraint("CK_CustomerIdentityMergeMember_Role", "\"Role\" IN ('Source', 'Survivor')"));
        entity.HasKey(x => x.CustomerId);
        entity.Property(x => x.Role).HasConversion<string>().HasMaxLength(20).IsRequired();
        entity.HasIndex(x => new { x.ReviewId, x.Role }).IsUnique();
        entity.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(x => x.Review).WithMany().HasForeignKey(x => x.ReviewId).OnDelete(DeleteBehavior.Restrict);
    }
}
