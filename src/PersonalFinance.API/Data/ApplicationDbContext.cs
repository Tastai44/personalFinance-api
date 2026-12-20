using Microsoft.EntityFrameworkCore;

namespace PersonalFinance.API.Data;

/// <summary>
/// The EF Core unit of work for the application.
/// Services use this directly (no repository layer): each DbSet&lt;T&gt; already is a repository.
/// </summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    /// <summary>
    /// All tables live in this schema, NOT in Supabase's "public" schema,
    /// because Supabase's auto-generated Data API exposes "public" by default.
    /// </summary>
    public const string Schema = "finance";

    // DbSets are added phase by phase, e.g. Phase 2: public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        // Picks up every IEntityTypeConfiguration<T> class in Data/Configurations,
        // so entity rules (keys, lengths, indexes, constraints) live next to each other
        // instead of in one giant OnModelCreating method.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}
