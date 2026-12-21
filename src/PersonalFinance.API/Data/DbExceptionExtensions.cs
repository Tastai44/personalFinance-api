using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace PersonalFinance.API.Data;

public static class DbExceptionExtensions
{
    /// <summary>True when Postgres rejected the save because of a unique index.</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
