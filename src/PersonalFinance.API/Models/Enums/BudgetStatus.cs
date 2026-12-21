namespace PersonalFinance.API.Models.Enums;

public enum BudgetStatus
{
    /// <summary>Less than 80% spent.</summary>
    OnTrack,

    /// <summary>80% to 100% spent.</summary>
    Warning,

    /// <summary>More than 100% spent.</summary>
    Exceeded
}
