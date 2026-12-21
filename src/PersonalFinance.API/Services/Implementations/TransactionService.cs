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

public sealed class TransactionService(ApplicationDbContext db, ICurrentUser currentUser) : ITransactionService
{
    public async Task<PagedResponse<TransactionResponse>> GetPageAsync(
        TransactionQuery query, CancellationToken cancellationToken)
    {
        var filtered = ApplyFilters(OwnedTransactions(), query);

        // Two small queries: how many match, and one page of them. Never the whole table.
        var totalCount = await filtered.CountAsync(cancellationToken);
        var items = await Project(ApplySort(filtered, query)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize))
            .ToListAsync(cancellationToken);

        return new PagedResponse<TransactionResponse>(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<TransactionResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await Project(OwnedTransactions().Where(t => t.Id == id)).SingleOrDefaultAsync(cancellationToken)
        ?? throw TransactionNotFound();

    public async Task<TransactionResponse> CreateAsync(SaveTransactionRequest request, CancellationToken cancellationToken)
    {
        await using var dbTransaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var account = await CheckReferencesAsync(request, existing: null, cancellationToken);
        var transaction = new Transaction
        {
            UserId = currentUser.UserId,
            Type = request.Type!.Value,
            Currency = account.Currency
        };
        Apply(request, account, transaction);

        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return await GetAsync(transaction.Id, cancellationToken);
    }

    public async Task<TransactionResponse> UpdateAsync(
        Guid id, SaveTransactionRequest request, CancellationToken cancellationToken)
    {
        await using var dbTransaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var transaction = await LoadEditableAsync(id, cancellationToken);
        var account = await CheckReferencesAsync(request, transaction, cancellationToken);
        Apply(request, account, transaction);

        // No balance to correct: balances are calculated from these rows when they are read.
        await db.SaveChangesAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        db.Transactions.Remove(await LoadEditableAsync(id, cancellationToken));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The starting point of EVERY query in this class; see AccountService.</summary>
    private IQueryable<Transaction> OwnedTransactions()
    {
        var userId = currentUser.UserId;
        return db.Transactions.Where(t => t.UserId == userId);
    }

    private static IQueryable<Transaction> ApplyFilters(IQueryable<Transaction> source, TransactionQuery query)
    {
        if (query.Type is not null)
        {
            source = source.Where(t => t.Type == query.Type);
        }

        if (query.AccountId is not null)
        {
            source = source.Where(t => t.AccountId == query.AccountId);
        }

        if (query.CategoryId is not null)
        {
            source = source.Where(t => t.CategoryId == query.CategoryId);
        }

        if (query.MinAmount is not null)
        {
            source = source.Where(t => t.Amount >= query.MinAmount);
        }

        if (query.MaxAmount is not null)
        {
            source = source.Where(t => t.Amount <= query.MaxAmount);
        }

        // Year/month becomes a date range. "WHERE extract(year ...) = 2026" would give
        // the same rows, but Postgres could not use the date index for it.
        var (from, to) = (query.From, query.To);
        if (query.Year is { } year)
        {
            from = new DateOnly(year, query.Month ?? 1, 1);
            to = (query.Month is null ? from.Value.AddYears(1) : from.Value.AddMonths(1)).AddDays(-1);
        }

        if (from is not null)
        {
            source = source.Where(t => t.TransactionDate >= from);
        }

        if (to is not null)
        {
            source = source.Where(t => t.TransactionDate <= to);
        }

        if (query.Search.TrimToNull() is { } search)
        {
            // % and _ are wildcards in LIKE. Escape them so that searching "50%" finds "50%".
            var pattern = $"%{search.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%";
            source = source.Where(t =>
                EF.Functions.ILike(t.Description!, pattern, @"\") || EF.Functions.ILike(t.Notes!, pattern, @"\"));
        }

        return source;
    }

    // Id breaks ties. Without it, rows with equal dates have no fixed order, and the same
    // row could appear on two pages while another is never shown.
    private static IQueryable<Transaction> ApplySort(IQueryable<Transaction> source, TransactionQuery query) =>
        (query.SortBy, query.SortDir) switch
        {
            (TransactionSortBy.Amount, SortDirection.Asc) => source.OrderBy(t => t.Amount).ThenBy(t => t.Id),
            (TransactionSortBy.Amount, _) => source.OrderByDescending(t => t.Amount).ThenByDescending(t => t.Id),
            (_, SortDirection.Asc) => source.OrderBy(t => t.TransactionDate).ThenBy(t => t.Id),
            _ => source.OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.Id)
        };

    // Select makes EF fetch only these columns and join the two names in one query,
    // instead of one extra query per row (the "N+1" problem).
    private static IQueryable<TransactionResponse> Project(IQueryable<Transaction> source) =>
        source.Select(t => new TransactionResponse(
            t.Id,
            t.Type,
            t.AccountId,
            t.Account.Name,
            t.CategoryId,
            t.Category!.Name,
            t.Amount,
            t.Currency,
            t.TransactionDate,
            t.Description,
            t.Notes,
            t.TransferGroupId,
            t.CreatedAt,
            t.UpdatedAt));

    private async Task<Transaction> LoadEditableAsync(Guid id, CancellationToken cancellationToken)
    {
        var transaction = await OwnedTransactions().SingleOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw TransactionNotFound();

        // Changing one leg alone would make money appear or disappear.
        return transaction.TransferGroupId is null
            ? transaction
            : throw new ConflictException(
                $"This transaction is part of a transfer. Use /api/transfers/{transaction.TransferGroupId} instead.");
    }

    /// <summary>
    /// Checks that the account and category are the user's own and usable. Archived ones are only
    /// accepted if the transaction already uses them, so old records can still be corrected.
    /// </summary>
    private async Task<Account> CheckReferencesAsync(
        SaveTransactionRequest request, Transaction? existing, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;

        var account = (await db.LockAccountsAsync(userId, [request.AccountId], cancellationToken)).SingleOrDefault()
            ?? throw new NotFoundException("Account not found.");
        if (account.IsArchived && existing?.AccountId != account.Id)
        {
            throw new BadRequestException("This account is archived. Unarchive it to add transactions.");
        }

        var category = await db.Categories.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == request.CategoryId && c.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("Category not found.");
        if (category.IsArchived && existing?.CategoryId != category.Id)
        {
            throw new BadRequestException("This category is archived. Unarchive it to use it.");
        }

        var expected = request.Type == TransactionType.Income ? CategoryType.Income : CategoryType.Expense;
        if (category.Type != expected)
        {
            throw new BadRequestException($"'{category.Name}' is not an {expected.ToString().ToLowerInvariant()} category.");
        }

        return account;
    }

    private static void Apply(SaveTransactionRequest request, Account account, Transaction transaction)
    {
        transaction.AccountId = account.Id;
        transaction.Currency = account.Currency;
        transaction.CategoryId = request.CategoryId;
        transaction.Type = request.Type!.Value;
        transaction.Amount = request.Amount;
        transaction.TransactionDate = request.TransactionDate;
        transaction.Description = request.Description.TrimToNull();
        transaction.Notes = request.Notes.TrimToNull();
    }

    private static NotFoundException TransactionNotFound() => new("Transaction not found.");
}
