using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Unwalked.Domain.Users;

namespace Unwalked.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps accounts to the user_account table with a unique email.
/// </summary>
public sealed class UserAccountConfiguration : IEntityTypeConfiguration<UserAccount>
{
    public void Configure(EntityTypeBuilder<UserAccount> builder)
    {
        builder.ToTable("user_account", table =>
        {
            table.HasCheckConstraint("ck_user_account_email_lowercase", "email = lower(email)");
            table.HasCheckConstraint("ck_user_account_sign_in_method", "password_hash IS NOT NULL OR google_subject IS NOT NULL");
        });
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Email).HasMaxLength(EmailAddress.MaxLength).IsRequired();
        builder.Property(user => user.GoogleSubject).HasMaxLength(UserAccount.MaxGoogleSubjectLength);
        builder.HasIndex(user => user.Email).IsUnique();
        builder.HasIndex(user => user.GoogleSubject).IsUnique();
    }
}
