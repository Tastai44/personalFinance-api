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

public sealed class AccountService(ApplicationDbContext db, ICurrentUser currentUser) : IAccountService
{
    public async Task<IReadOnlyList<AccountResponse>> GetAllAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        var accounts = OwnedAccounts()
            .Where(a => includeArchived || !a.IsArchived)
            .OrderBy(a => a.Name)
            .ThenBy(a => a.Id);

        return await WithBalance(accounts).ToListAsync(cancellationToken);
    }

    public async Task<AccountResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await WithBalance(OwnedAccounts().Where(a => a.Id == id)).SingleOrDefaultAsync(cancellationToken)
        ?? throw AccountNotFound();

    public async Task<AccountBalanceResponse> GetBalanceAsync(Guid id, DateOnly? asOf, CancellationToken cancellationToken)
    {
        var account = await WithBalance(OwnedAccounts().Where(a => a.Id == id), asOf)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw AccountNotFound();

        return new AccountBalanceResponse(account.Id, account.Currency, asOf, account.CurrentBalance);
    }

    public async Task<AccountResponse> CreateAsync(SaveAccountRequest request, CancellationToken cancellationToken)
    {
        var account = new Account
        {
            UserId = currentUser.UserId,
            Name = request.Name.Trim(),
            Currency = request.Currency
        };
        Apply(request, account);

        db.Accounts.Add(account);
        await SaveAsync(cancellationToken);

        return await GetAsync(account.Id, cancellationToken);
    }

    public async Task<AccountResponse> UpdateAsync(Guid id, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        await using var dbTransaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Locked, so no transaction can be added between the currency check and the save.
        var account = (await db.LockAccountsAsync(currentUser.UserId, [id], cancellationToken)).SingleOrDefault()
            ?? throw AccountNotFound();

        // 100 AUD must not turn into 100 THB just because the account was edited.
        if (request.Currency != account.Currency
            && await db.Transactions.AnyAsync(t => t.AccountId == id, cancellationToken))
        {
            throw new ConflictException("The currency cannot be changed because this account has transactions.");
        }

        Apply(request, account);
        await SaveAsync(cancellationToken);
        await dbTransaction.CommitAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task SetArchivedAsync(Guid id, bool isArchived, CancellationToken cancellationToken)
    {
        var account = await LoadAsync(id, cancellationToken);

        // Archiving twice changes nothing, and EF then sends no UPDATE.
        account.IsArchived = isArchived;
        await SaveAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        db.Accounts.Remove(await LoadAsync(id, cancellationToken));

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsForeignKeyViolation())
        {
            // The foreign key (ON DELETE RESTRICT) protects the history; we only explain it.
            throw new ConflictException("This account has transactions and cannot be deleted. Archive it instead.");
        }
    }

    /// <summary>
    /// The starting point of EVERY query in this class. Using db.Accounts directly
    /// for reading would bypass the ownership check.
    /// </summary>
    private IQueryable<Account> OwnedAccounts()
    {
        var userId = currentUser.UserId;
        return db.Accounts.Where(a => a.UserId == userId);
    }

    /// <summary>
    /// The one place a balance is calculated: opening balance, plus money in, minus money out.
    /// It becomes a subquery in the same SQL statement, so listing 10 accounts is still one query.
    /// </summary>
    private IQueryable<AccountResponse> WithBalance(IQueryable<Account> accounts, DateOnly? asOf = null) =>
        accounts.Select(a => new AccountResponse(
            a.Id,
            a.Name,
            a.Type,
            a.Currency,
            a.OpeningBalance,
            a.OpeningBalance + db.Transactions
                .Where(t => t.AccountId == a.Id && (asOf == null || t.TransactionDate <= asOf))
                .Sum(t => t.Type == TransactionType.Income || t.Type == TransactionType.TransferIn
                    ? t.Amount
                    : -t.Amount),
            a.Description,
            a.IsArchived,
            a.CreatedAt,
            a.UpdatedAt));

    // Someone else's account and a non-existent one give the same 404,
    // so a caller cannot find out which ids exist.
    private async Task<Account> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await OwnedAccounts().SingleOrDefaultAsync(a => a.Id == id, cancellationToken) ?? throw AccountNotFound();

    private static NotFoundException AccountNotFound() => new("Account not found.");

    private static void Apply(SaveAccountRequest request, Account account)
    {
        account.Name = request.Name.Trim();
        account.Type = request.Type!.Value; // the validator guarantees it is set
        account.Currency = request.Currency;
        account.OpeningBalance = request.OpeningBalance;
        account.Description = request.Description.TrimToNull();
    }

    // No "does this name exist?" query first: the unique index answers that on its own,
    // in one round trip and without a race. Create, rename and unarchive can all hit it.
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw new ConflictException("You already have an active account with this name.");
        }
    }
}
