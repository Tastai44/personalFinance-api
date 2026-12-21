using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Controllers;

[ApiController]
[Route("api/budgets")]
[Authorize]
public sealed class BudgetsController(IBudgetService budgetService) : ControllerBase
{
    /// <summary>Lists your budgets with current spending, optionally for one year or month.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<BudgetResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<BudgetResponse>>> GetAll(
        [FromQuery] BudgetQuery query, CancellationToken cancellationToken) =>
        Ok(await budgetService.GetAllAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<BudgetResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BudgetResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await budgetService.GetAsync(id, cancellationToken));

    [HttpPost]
    [ProducesResponseType<BudgetResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BudgetResponse>> Create(CreateBudgetRequest request, CancellationToken cancellationToken)
    {
        var budget = await budgetService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = budget.Id }, budget);
    }

    /// <summary>Changes the amount and currency. Category and month are fixed.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<BudgetResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BudgetResponse>> Update(
        Guid id, UpdateBudgetRequest request, CancellationToken cancellationToken) =>
        Ok(await budgetService.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await budgetService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Copies one month's budgets to another month, without overwriting any.</summary>
    [HttpPost("copy")]
    [ProducesResponseType<CopyBudgetsResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CopyBudgetsResponse>> Copy(CopyBudgetsRequest request, CancellationToken cancellationToken) =>
        Ok(await budgetService.CopyAsync(request, cancellationToken));
}
