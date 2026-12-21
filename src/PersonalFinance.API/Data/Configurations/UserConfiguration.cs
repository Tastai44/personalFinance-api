using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PersonalFinance.API.Models.Entities;

namespace PersonalFinance.API.Data.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable(table =>
            table.HasCheckConstraint("ck_users_base_currency", "base_currency ~ '^[A-Z]{3}$'"));

        builder.Property(u => u.Email).HasMaxLength(256);
        builder.Property(u => u.NormalizedEmail).HasMaxLength(256);
        builder.Property(u => u.PasswordHash).HasMaxLength(512);
        builder.Property(u => u.DisplayName).HasMaxLength(100);
        builder.Property(u => u.BaseCurrency).HasMaxLength(3).IsFixedLength();

        // Stored as text ("User") rather than a number: readable in SQL and
        // safe if the enum members are ever reordered.
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);

        // The real guarantee against duplicate accounts, even when two
        // registrations for the same email arrive at the same moment.
        builder.HasIndex(u => u.NormalizedEmail).IsUnique();
    }
}
