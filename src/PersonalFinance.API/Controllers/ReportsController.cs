using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Controllers;

/// <summary>
/// Read-only summaries, one section per currency. Transfers never count as income or expenses.
/// The "!.Value" calls are safe: validation has already rejected missing values.
/// </summary>
[ApiController]
[Route("api/reports")]
[Authorize]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
public sealed class ReportsController(IReportService reportService) : ControllerBase
{
    /// <summary>Totals, highest expense and most used expense category of one month.</summary>
    [HttpGet("monthly-summary")]
    [ProducesResponseType<MonthlySummaryResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<MonthlySummaryResponse>> MonthlySummary(
        [FromQuery] MonthQuery query, CancellationToken cancellationToken) =>
        Ok(await reportService.GetMonthlySummaryAsync(query.Year!.Value, query.Month!.Value, cancellationToken));

    /// <summary>Expenses per category with their share of the total, largest first.</summary>
    [HttpGet("category-spending")]
    [ProducesResponseType<CategorySpendingResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CategorySpendingResponse>> CategorySpending(
        [FromQuery] DateRangeQuery query, CancellationToken cancellationToken) =>
        Ok(await reportService.GetCategorySpendingAsync(query.From!.Value, query.To!.Value, cancellationToken));

    /// <summary>Income versus expenses for each of the 12 months, with yearly totals.</summary>
    [HttpGet("yearly-summary")]
    [ProducesResponseType<CashFlowResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CashFlowResponse>> YearlySummary(
        [FromQuery] YearQuery query, CancellationToken cancellationToken)
    {
        var year = query.Year!.Value;
        return Ok(await reportService.GetCashFlowAsync(
            new DateOnly(year, 1, 1), new DateOnly(year, 12, 31), cancellationToken));
    }

    /// <summary>Income versus expenses per month for any period of up to 10 years.</summary>
    [HttpGet("income-vs-expenses")]
    [ProducesResponseType<CashFlowResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CashFlowResponse>> IncomeVersusExpenses(
        [FromQuery] DateRangeQuery query, CancellationToken cancellationToken) =>
        Ok(await reportService.GetCashFlowAsync(query.From!.Value, query.To!.Value, cancellationToken));

    /// <summary>Monthly expenses and how they changed, ending with the current month.</summary>
    [HttpGet("trends")]
    [ProducesResponseType<SpendingTrendsResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SpendingTrendsResponse>> Trends(
        [FromQuery] TrendsQuery query, CancellationToken cancellationToken) =>
        Ok(await reportService.GetTrendsAsync(query, cancellationToken));

    /// <summary>The balance of every account, with assets, liabilities and net worth.</summary>
    [HttpGet("account-balances")]
    [ProducesResponseType<AccountBalancesResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AccountBalancesResponse>> AccountBalances(CancellationToken cancellationToken) =>
        Ok(await reportService.GetAccountBalancesAsync(cancellationToken));

    /// <summary>All budgets of one month with overall totals.</summary>
    [HttpGet("budget-performance")]
    [ProducesResponseType<BudgetPerformanceResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<BudgetPerformanceResponse>> BudgetPerformance(
        [FromQuery] MonthQuery query, CancellationToken cancellationToken) =>
        Ok(await reportService.GetBudgetPerformanceAsync(query.Year!.Value, query.Month!.Value, cancellationToken));
}
