using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Data;
using PersonalFinance.API.Exceptions;
using PersonalFinance.API.Extensions;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Models.Enums;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Services.Implementations;

public sealed class TransferService(ApplicationDbContext db, ICurrentUser currentUser) : ITransferService
{
    public async Task<TransferResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var (outgoing, incoming) = await LoadLegsAsync(id, cancellationToken);
        return ToResponse(outgoing, incoming);
    }

    public async Task<TransferResponse> CreateAsync(SaveTransferRequest request, CancellationToken cancellationToken)
    {
        await using var dbTransaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var currency = await CheckAccountsAsync(request, outgoing: null, incoming: null, cancellationToken);
        var transferId = Guid.CreateVersion7();
        var outgoing = NewLeg(transferId, TransactionType.TransferOut, currency);
        var incoming = NewLeg(transferId, TransactionType.TransferIn, currency);
        Apply(request, currency, outgoing, incoming);

        // One SaveChanges, one database transaction: both legs are stored, or neither.
        db.Transactions.AddRange(outgoing, incoming);
        await db.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return ToResponse(outgoing, incoming);
    }

    public async Task<TransferResponse> UpdateAsync(
        Guid id, SaveTransferRequest request, CancellationToken cancellationToken)
    {
        await using var dbTransaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var (outgoing, incoming) = await LoadLegsAsync(id, cancellationToken);
        var currency = await CheckAccountsAsync(request, outgoing, incoming, cancellationToken);
        Apply(request, currency, outgoing, incoming);

        await db.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return ToResponse(outgoing, incoming);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var (outgoing, incoming) = await LoadLegsAsync(id, cancellationToken);
        db.Transactions.RemoveRange(outgoing, incoming);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<(Transaction Outgoing, Transaction Incoming)> LoadLegsAsync(
        Guid id, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var legs = await db.Transactions
            .Where(t => t.TransferGroupId == id && t.UserId == userId)
            .ToListAsync(cancellationToken);

        return legs.Count == 0
            ? throw new NotFoundException("Transfer not found.")
            : (legs.Single(t => t.Type == TransactionType.TransferOut),
               legs.Single(t => t.Type == TransactionType.TransferIn));
    }

    /// <summary>Checks both accounts and returns their shared currency.</summary>
    private async Task<string> CheckAccountsAsync(
        SaveTransferRequest request, Transaction? outgoing, Transaction? incoming, CancellationToken cancellationToken)
    {
        var accounts = await db.LockAccountsAsync(
            currentUser.UserId, [request.FromAccountId, request.ToAccountId], cancellationToken);
        var from = accounts.SingleOrDefault(a => a.Id == request.FromAccountId)
            ?? throw new NotFoundException("The account to transfer from was not found.");
        var to = accounts.SingleOrDefault(a => a.Id == request.ToAccountId)
            ?? throw new NotFoundException("The account to transfer to was not found.");

        // As with transactions: an archived account is fine only if this leg already uses it.
        if ((from.IsArchived && outgoing?.AccountId != from.Id) || (to.IsArchived && incoming?.AccountId != to.Id))
        {
            throw new BadRequestException("Archived accounts cannot be used in a transfer.");
        }

        // Without exchange rates we cannot know how much arrives. The two-row design is
        // ready for it: each leg already has its own amount and currency.
        if (from.Currency != to.Currency)
        {
            throw new BadRequestException("Transfers between accounts with different currencies are not supported yet.");
        }

        return from.Currency;
    }

    private Transaction NewLeg(Guid transferId, TransactionType type, string currency) => new()
    {
        UserId = currentUser.UserId,
        TransferGroupId = transferId,
        Type = type,
        Currency = currency
    };

    private static void Apply(SaveTransferRequest request, string currency, Transaction outgoing, Transaction incoming)
    {
        outgoing.AccountId = request.FromAccountId;
        incoming.AccountId = request.ToAccountId;

        foreach (var leg in new[] { outgoing, incoming })
        {
            leg.Amount = request.Amount;
            leg.Currency = currency;
            leg.TransactionDate = request.TransactionDate;
            leg.Description = request.Description.TrimToNull();
            leg.Notes = request.Notes.TrimToNull();
        }
    }

    private static TransferResponse ToResponse(Transaction outgoing, Transaction incoming) => new(
        outgoing.TransferGroupId!.Value,
        outgoing.AccountId,
        incoming.AccountId,
        outgoing.Amount,
        outgoing.Currency,
        outgoing.TransactionDate,
        outgoing.Description,
        outgoing.Notes,
        outgoing.CreatedAt,
        outgoing.UpdatedAt);
}
