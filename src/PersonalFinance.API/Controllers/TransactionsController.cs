using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Controllers;

[ApiController]
[Route("api/transactions")]
[Authorize]
public sealed class TransactionsController(ITransactionService transactionService) : ControllerBase
{
    /// <summary>Lists your transactions, newest first, including both legs of transfers.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<TransactionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResponse<TransactionResponse>>> GetPage(
        [FromQuery] TransactionQuery query, CancellationToken cancellationToken) =>
        Ok(await transactionService.GetPageAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransactionResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await transactionService.GetAsync(id, cancellationToken));

    /// <summary>Records an income or expense. For transfers, use /api/transfers.</summary>
    [HttpPost]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransactionResponse>> Create(
        SaveTransactionRequest request, CancellationToken cancellationToken)
    {
        var transaction = await transactionService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = transaction.Id }, transaction);
    }

    /// <summary>Replaces an income or expense. Fails with 409 for a leg of a transfer.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<TransactionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TransactionResponse>> Update(
        Guid id, SaveTransactionRequest request, CancellationToken cancellationToken) =>
        Ok(await transactionService.UpdateAsync(id, request, cancellationToken));

    /// <summary>Deletes an income or expense. Fails with 409 for a leg of a transfer.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await transactionService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
