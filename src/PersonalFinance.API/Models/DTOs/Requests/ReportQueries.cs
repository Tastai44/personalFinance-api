namespace PersonalFinance.API.Models.DTOs.Requests;

// Nullable so that a missing value is a clear 400 instead of silently becoming 0.

public sealed record MonthQuery
{
    public int? Year { get; init; }
    public int? Month { get; init; }
}

public sealed record YearQuery
{
    public int? Year { get; init; }
}

public sealed record DateRangeQuery
{
    /// <summary>First date to include.</summary>
    public DateOnly? From { get; init; }

    /// <summary>Last date to include.</summary>
    public DateOnly? To { get; init; }
}

public sealed record TrendsQuery
{
    /// <summary>How many months to show, ending with the current one.</summary>
    public int Months { get; init; } = 6;
}
