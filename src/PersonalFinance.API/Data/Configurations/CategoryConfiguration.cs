using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PersonalFinance.API.Models.Entities;

namespace PersonalFinance.API.Data.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.Property(c => c.Name).HasMaxLength(50);
        builder.Property(c => c.Type).HasConversion<string>().HasMaxLength(10);
        builder.Property(c => c.Color).HasMaxLength(7);
        builder.Property(c => c.Icon).HasMaxLength(50);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Target for composite foreign keys from transactions and budgets; see AccountConfiguration.
        builder.HasAlternateKey(c => new { c.Id, c.UserId });

        // Type is part of the key: "Gifts" can be both an income and an expense category.
        builder.HasIndex(c => new { c.UserId, c.Type, c.Name })
            .IsUnique()
            .HasFilter("is_archived = false");
    }
}
