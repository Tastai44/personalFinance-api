using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Models.Enums;

namespace PersonalFinance.API.Data.Seed;

/// <summary>
/// The starter categories. Each new user gets their OWN copies, so they can rename or
/// archive them without affecting anyone else, and every category has exactly one owner.
/// Changing this list affects only users who register afterwards.
/// </summary>
public static class DefaultCategories
{
    private static readonly (CategoryType Type, string Name, string Color, string Icon)[] Templates =
    [
        (CategoryType.Income, "Salary", "#2E7D32", "briefcase"),
        (CategoryType.Income, "Freelance", "#388E3C", "laptop"),
        (CategoryType.Income, "Business", "#43A047", "store"),
        (CategoryType.Income, "Interest", "#00897B", "percent"),
        (CategoryType.Income, "Gifts", "#00ACC1", "gift"),
        (CategoryType.Income, "Refunds", "#5E35B1", "undo"),
        (CategoryType.Income, "Other Income", "#757575", "plus"),

        (CategoryType.Expense, "Rent", "#C62828", "home"),
        (CategoryType.Expense, "Groceries", "#EF6C00", "cart"),
        (CategoryType.Expense, "Dining Out", "#F4511E", "utensils"),
        (CategoryType.Expense, "Transportation", "#1565C0", "bus"),
        (CategoryType.Expense, "Utilities", "#F9A825", "bolt"),
        (CategoryType.Expense, "Entertainment", "#8E24AA", "film"),
        (CategoryType.Expense, "Education", "#3949AB", "book"),
        (CategoryType.Expense, "Healthcare", "#D81B60", "heart"),
        (CategoryType.Expense, "Shopping", "#6D4C41", "bag"),
        (CategoryType.Expense, "Subscriptions", "#00838F", "repeat"),
        (CategoryType.Expense, "Insurance", "#546E7A", "shield"),
        (CategoryType.Expense, "Travel", "#0277BD", "plane"),
        (CategoryType.Expense, "Other Expenses", "#757575", "dots")
    ];

    public static IEnumerable<Category> CreateFor(Guid userId) =>
        Templates.Select(t => new Category
        {
            UserId = userId,
            Type = t.Type,
            Name = t.Name,
            Color = t.Color,
            Icon = t.Icon,
            IsDefault = true
        });
}
