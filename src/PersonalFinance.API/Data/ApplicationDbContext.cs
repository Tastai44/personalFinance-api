using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Models.Entities;

namespace PersonalFinance.API.Data;

/// <summary>
/// The EF Core unit of work for the application.
/// Services use this directly (no repository layer): each DbSet&lt;T&gt; already is a repository.
/// </summary>
public class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options,
    TimeProvider timeProvider) : DbContext(options)
{
    /// <summary>
    /// All tables live in this schema, NOT in Supabase's "public" schema,
    /// because Supabase's auto-generated Data API exposes "public" by default.
    /// </summary>
    public const string Schema = "finance";

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Budget> Budgets => Set<Budget>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        // Picks up every IEntityTypeConfiguration<T> class in Data/Configurations,
        // so entity rules (keys, lengths, indexes, constraints) live next to each other
        // instead of in one giant OnModelCreating method.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }

    // Both the sync and async SaveChanges overloads end up in these two methods.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        SetAuditTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        SetAuditTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void SetAuditTimestamps()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var entry in ChangeTracker.Entries<IAuditable>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
    }
}
