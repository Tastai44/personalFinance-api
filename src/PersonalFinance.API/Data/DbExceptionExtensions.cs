using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace PersonalFinance.API.Data;

public static class DbExceptionExtensions
{
    /// <summary>True when Postgres rejected the save because of a unique index.</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    /// <summary>
    /// True when a row is still referenced, or refers to a row that is gone.
    /// Postgres 18 reports the first case with its own code.
    /// </summary>
    public static bool IsForeignKeyViolation(this DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation
        };

    /// <summary>
    /// True when text contained a NUL character (\u0000). It is valid in JSON, but Postgres cannot
    /// store it. Checking here covers every text field and search, including future ones.
    /// </summary>
    public static bool IsInvalidText(this Exception exception) =>
        exception.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.CharacterNotInRepertoire };
}
