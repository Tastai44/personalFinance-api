using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Controllers;

/// <summary>Moves money between your own accounts. Never counted as income or expense.</summary>
[ApiController]
[Route("api/transfers")]
[Authorize]
public sealed class TransfersController(ITransferService transferService) : ControllerBase
{
    [HttpGet("{id:guid}")]
    [ProducesResponseType<TransferResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransferResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await transferService.GetAsync(id, cancellationToken));

    [HttpPost]
    [ProducesResponseType<TransferResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TransferResponse>> Create(
        SaveTransferRequest request, CancellationToken cancellationToken)
    {
        var transfer = await transferService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = transfer.Id }, transfer);
    }

    /// <summary>Replaces a transfer, updating both legs together.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<TransferResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TransferResponse>> Update(
        Guid id, SaveTransferRequest request, CancellationToken cancellationToken) =>
        Ok(await transferService.UpdateAsync(id, request, cancellationToken));

    /// <summary>Deletes both legs of a transfer.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await transferService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
