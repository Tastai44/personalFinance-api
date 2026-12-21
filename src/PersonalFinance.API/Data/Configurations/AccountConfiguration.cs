using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PersonalFinance.API.Models.Entities;

namespace PersonalFinance.API.Data.Configurations;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ToTable(table =>
            table.HasCheckConstraint("ck_accounts_currency", "currency ~ '^[A-Z]{3}$'"));

        builder.Property(a => a.Name).HasMaxLength(100);
        builder.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(a => a.OpeningBalance).HasPrecision(19, 4);
        builder.Property(a => a.Description).HasMaxLength(500);

        // Restrict: deleting a user must never silently wipe financial history.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Id alone is already unique. This pair exists so that Phase 5 transactions can use a
        // foreign key on (account_id, user_id): Postgres will then refuse a transaction
        // that points at somebody else's account, even if our C# has a bug.
        builder.HasAlternateKey(a => new { a.Id, a.UserId });

        // Names are unique per user among ACTIVE accounts, so the name of an archived
        // account can be reused. The index also serves "all accounts of this user".
        builder.HasIndex(a => new { a.UserId, a.Name })
            .IsUnique()
            .HasFilter("is_archived = false");
    }
}
