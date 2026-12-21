using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Controllers;

[ApiController]
[Route("api/accounts")]
[Authorize]
public sealed class AccountsController(
    IAccountService accountService,
    ITransactionService transactionService) : ControllerBase
{
    /// <summary>Lists your accounts by name. Archived accounts are left out by default.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AccountResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AccountResponse>>> GetAll(
        CancellationToken cancellationToken, [FromQuery] bool includeArchived = false) =>
        Ok(await accountService.GetAllAsync(includeArchived, cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AccountResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await accountService.GetAsync(id, cancellationToken));

    [HttpPost]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> Create(SaveAccountRequest request, CancellationToken cancellationToken)
    {
        var account = await accountService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = account.Id }, account);
    }

    /// <summary>Replaces all editable fields of an account.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountResponse>> Update(
        Guid id, SaveAccountRequest request, CancellationToken cancellationToken) =>
        Ok(await accountService.UpdateAsync(id, request, cancellationToken));

    /// <summary>Permanently deletes an account. To hide it but keep its history, archive it.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await accountService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        await accountService.SetArchivedAsync(id, isArchived: true, cancellationToken);
        return NoContent();
    }

    /// <summary>Restores an archived account. Fails with 409 if its name has been reused.</summary>
    [HttpPost("{id:guid}/unarchive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Unarchive(Guid id, CancellationToken cancellationToken)
    {
        await accountService.SetArchivedAsync(id, isArchived: false, cancellationToken);
        return NoContent();
    }

    /// <summary>The balance at the end of a day, or including all transactions if no date is given.</summary>
    [HttpGet("{id:guid}/balance")]
    [ProducesResponseType<AccountBalanceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AccountBalanceResponse>> GetBalance(
        Guid id, CancellationToken cancellationToken, [FromQuery] DateOnly? asOf = null) =>
        Ok(await accountService.GetBalanceAsync(id, asOf, cancellationToken));

    /// <summary>The account's history. Takes the same filters as /api/transactions.</summary>
    [HttpGet("{id:guid}/transactions")]
    [ProducesResponseType<PagedResponse<TransactionResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<TransactionResponse>>> GetTransactions(
        Guid id, [FromQuery] TransactionQuery query, CancellationToken cancellationToken)
    {
        await accountService.GetAsync(id, cancellationToken); // 404 if it is not the user's account
        return Ok(await transactionService.GetPageAsync(query with { AccountId = id }, cancellationToken));
    }
}
