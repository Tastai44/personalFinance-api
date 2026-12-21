namespace PersonalFinance.API.Extensions;

public static class StringExtensions
{
    /// <summary>Trims optional text and stores blank as null, so "empty" has one representation.</summary>
    public static string? TrimToNull(this string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
