using Dapper;

namespace EorProvider.Api.Infrastructure.Database;

/// <summary>Creates the schema on startup. Every statement must be idempotent.</summary>
public sealed class DatabaseInitializer(SqliteConnectionFactory connections)
{
    private const string Schema = """
        PRAGMA journal_mode = WAL;

        CREATE TABLE IF NOT EXISTS providers (
            id                INTEGER PRIMARY KEY,
            name              TEXT    NOT NULL UNIQUE,
            website           TEXT    NOT NULL,
            base_price_usd    INTEGER NOT NULL,
            countries_covered INTEGER NOT NULL
        );
        """;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(Schema, cancellationToken: cancellationToken));
    }
}
