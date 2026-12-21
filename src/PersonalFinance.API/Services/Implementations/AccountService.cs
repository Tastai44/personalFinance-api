using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Data;
using PersonalFinance.API.Exceptions;
using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;
using PersonalFinance.API.Models.Entities;
using PersonalFinance.API.Services.Interfaces;

namespace PersonalFinance.API.Services.Implementations;

public sealed class AccountService(ApplicationDbContext db, ICurrentUser currentUser) : IAccountService
{
    public async Task<IReadOnlyList<AccountResponse>> GetAllAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        var accounts = await OwnedAccounts()
            .AsNoTracking()
            .Where(a => includeArchived || !a.IsArchived)
            .OrderBy(a => a.Name)
            .ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);

        return accounts.ConvertAll(AccountResponse.FromEntity);
    }

    public async Task<AccountResponse> GetAsync(Guid id, CancellationToken cancellationToken) =>
        AccountResponse.FromEntity(await LoadAsync(id, cancellationToken));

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

        return AccountResponse.FromEntity(account);
    }

    public async Task<AccountResponse> UpdateAsync(Guid id, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        var account = await LoadAsync(id, cancellationToken);

        Apply(request, account);
        await SaveAsync(cancellationToken);

        return AccountResponse.FromEntity(account);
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
        await db.SaveChangesAsync(cancellationToken);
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

    // Someone else's account and a non-existent one give the same 404,
    // so a caller cannot find out which ids exist.
    private async Task<Account> LoadAsync(Guid id, CancellationToken cancellationToken) =>
        await OwnedAccounts().SingleOrDefaultAsync(a => a.Id == id, cancellationToken)
        ?? throw new NotFoundException("Account not found.");

    private static void Apply(SaveAccountRequest request, Account account)
    {
        account.Name = request.Name.Trim();
        account.Type = request.Type!.Value; // the validator guarantees it is set
        account.Currency = request.Currency;
        account.OpeningBalance = request.OpeningBalance;
        account.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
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
