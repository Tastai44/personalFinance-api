using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PersonalFinance.API.Models.Entities;

namespace PersonalFinance.API.Data.Configurations;

public class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> builder)
    {
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("ck_budgets_amount_positive", "amount > 0");
            table.HasCheckConstraint("ck_budgets_currency", "currency ~ '^[A-Z]{3}$'");

            // Without this, 2026-12-01 and 2026-12-02 could both exist as "December".
            table.HasCheckConstraint("ck_budgets_period_start", "EXTRACT(DAY FROM period_start) = 1");
        });

        builder.Property(b => b.Amount).HasPrecision(19, 4);
        builder.Property(b => b.Currency).HasMaxLength(3).IsFixedLength();

        // Same composite key as transactions: the category must belong to the budget's owner.
        builder.HasOne(b => b.Category)
            .WithMany()
            .HasForeignKey(b => new { b.CategoryId, b.UserId })
            .HasPrincipalKey(c => new { c.Id, c.UserId })
            .OnDelete(DeleteBehavior.Restrict);

        // One budget per category per month. The column order also serves "my budgets for December".
        builder.HasIndex(b => new { b.UserId, b.PeriodStart, b.CategoryId }).IsUnique();
    }
}
