using Microsoft.EntityFrameworkCore;
using PersonalFinance.API.Models.Entities;

namespace PersonalFinance.API.Data;

public static class AccountLocking
{
    /// <summary>
    /// Loads accounts of one user and locks their rows until the current database transaction ends.
    /// Without the lock, an account could be archived or change currency between our check and our
    /// save. Always locking in id order prevents two transfers in opposite directions (A to B and
    /// B to A) from waiting for each other forever.
    /// </summary>
    public static Task<List<Account>> LockAccountsAsync(
        this ApplicationDbContext db, Guid userId, Guid[] ids, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Row locks only last inside a transaction. Begin one first.");
        }

        // FromSql turns {userId} and {ids} into parameters, so this is safe from SQL injection.
        return db.Accounts
            .FromSql($"SELECT * FROM finance.accounts WHERE user_id = {userId} AND id = ANY({ids}) ORDER BY id FOR UPDATE")
            .ToListAsync(cancellationToken);
    }
}
