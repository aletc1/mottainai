using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Mottainai.Web.Infrastructure.Persistence;

/// <summary>
/// Runs <c>SET ROLE</c> every time a connection is opened, so the migration job (signed in as the database administrator identity)
/// creates tables as the owner role <c>mottainai_owner</c>. The application never uses it and has no right to the owner role.
/// </summary>
public sealed class SetRoleConnectionInterceptor(string role) : DbConnectionInterceptor
{
    // The only variable part is the role name from operator configuration (Migrations:Role), quoted as an identifier: SET ROLE takes no parameters.
    private readonly string _statement = $"SET ROLE {new NpgsqlCommandBuilder().QuoteIdentifier(role)}";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = connection.CreateCommand();
        command.CommandText = _statement; // nosemgrep: csharp.lang.security.sqli.csharp-sqli.csharp-sqli
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = _statement; // nosemgrep: csharp.lang.security.sqli.csharp-sqli.csharp-sqli
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
