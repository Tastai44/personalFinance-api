using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PersonalFinance.API.Models.Entities;

namespace PersonalFinance.API.Data.Configurations;

public class TransactionConfiguration : IEntityTypeConfiguration<Transaction>
{
    public void Configure(EntityTypeBuilder<Transaction> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("ck_transactions_amount_positive", "amount > 0");
            table.HasCheckConstraint("ck_transactions_currency", "currency ~ '^[A-Z]{3}$'");

            // A transfer leg has a group and no category; anything else is the exact opposite.
            table.HasCheckConstraint(
                "ck_transactions_transfer_shape",
                // One line on purpose: a line break would differ between Windows and Linux checkouts,
                // and EF would then report a model change that is not there.
                "(type IN ('Income', 'Expense') AND category_id IS NOT NULL AND transfer_group_id IS NULL) " +
                "OR (type IN ('TransferOut', 'TransferIn') AND category_id IS NULL AND transfer_group_id IS NOT NULL)");
        });

        builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(12);
        builder.Property(t => t.Amount).HasPrecision(19, 4);
        builder.Property(t => t.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(t => t.Description).HasMaxLength(200);
        builder.Property(t => t.Notes).HasMaxLength(2000);
        builder.Property(t => t.Version).IsRowVersion();

        // Composite foreign keys: the account and category must belong to the SAME user as the
        // transaction. A bug in our C# cannot link one user's money to another user's account.
        builder.HasOne(t => t.Account)
            .WithMany()
            .HasForeignKey(t => new { t.AccountId, t.UserId })
            .HasPrincipalKey(a => new { a.Id, a.UserId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.Category)
            .WithMany()
            .HasForeignKey(t => new { t.CategoryId, t.UserId })
            .HasPrincipalKey(c => new { c.Id, c.UserId })
            .OnDelete(DeleteBehavior.Restrict);

        // The main list and monthly reports.
        builder.HasIndex(t => new { t.UserId, t.TransactionDate });

        // Account history and balances; category reports and budgets. Each starts with the
        // foreign key columns, so it also makes the "is this still used?" check on delete fast.
        builder.HasIndex(t => new { t.AccountId, t.UserId, t.TransactionDate });
        builder.HasIndex(t => new { t.CategoryId, t.UserId, t.TransactionDate });

        // Finds both legs, and allows at most one TransferOut and one TransferIn per transfer.
        // (Postgres treats NULLs as different, so ordinary transactions are not affected.)
        builder.HasIndex(t => new { t.TransferGroupId, t.Type }).IsUnique();
    }
}
