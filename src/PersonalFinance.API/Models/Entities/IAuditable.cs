namespace PersonalFinance.API.Models.Entities;

/// <summary>
/// Entities implementing this get their timestamps set automatically
/// in ApplicationDbContext.SaveChangesAsync. All values are UTC.
/// </summary>
public interface IAuditable
{
    DateTime CreatedAt { get; set; }
    DateTime UpdatedAt { get; set; }
}
