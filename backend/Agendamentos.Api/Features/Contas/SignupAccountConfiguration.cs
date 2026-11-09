using Agendamentos.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agendamentos.Api.Accounts;

public sealed class SignupAccountConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> entity)
    {
        entity.ToTable("AspNetUsers", table =>
        {
            table.HasCheckConstraint("CK_Account_SignupInvitation", "NOT (\"PendingInvitation\" AND \"PendingSignup\")");
            table.HasCheckConstraint("CK_Account_SignupState", "(\"PendingSignup\" AND \"SignupRequestedAtUtc\" IS NOT NULL AND \"SignupCreatedAtUtc\" IS NOT NULL AND \"PasswordHash\" IS NULL AND NOT \"EmailConfirmed\" AND NOT \"CanManageUsers\") OR (NOT \"PendingSignup\" AND \"SignupRequestedAtUtc\" IS NULL)");
            table.HasCheckConstraint("CK_Account_PrivacyConsent", "(\"PrivacyNoticeVersion\" IS NULL) = (\"PrivacyAcceptedAtUtc\" IS NULL)");
        });
        entity.Property(x => x.PrivacyNoticeVersion).HasMaxLength(80);
        entity.HasIndex(x => x.SignupCreatedAtUtc);
        entity.HasIndex(x => new { x.PendingSignup, x.SignupRequestedAtUtc });
    }
}
