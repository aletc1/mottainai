using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Mottainai.Web.Infrastructure.Persistence;

/// <summary>Reads what PostgreSQL said without the application layer ever seeing an Npgsql type.</summary>
public static class PostgresErrors
{
    /// <summary>The save failed because a unique index refused a duplicate (another worker or replica got there first).</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) => exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
