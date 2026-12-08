using System.Data.Common;
using Microsoft.Data.Sqlite;

namespace EorProvider.Api.Infrastructure.Database;

/// <summary>Opens SQLite connections. Slices take this and query with Dapper.</summary>
public sealed class SqliteConnectionFactory(string connectionString)
{
    public async Task<DbConnection> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
