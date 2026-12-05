using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace FieldEvents.Agent.Outbox;

/// <summary>
/// Durable queue in a local SQLite file (ADR-04). Plain SQL rather than EF Core: two tables, no migrations,
/// and times kept as Unix milliseconds so that SQLite can compare and sort them.
/// </summary>
public sealed class SqliteOutboxStore : IOutboxStore
{
    private const string Columns =
        "Id, IngestionKey, PayloadJson, Status, Attempts, NextAttemptAt, LastError, CreatedAt, DeliveredAt";

    private readonly string _connectionString;

    public SqliteOutboxStore(IOptions<OutboxOptions> options)
    {
        var file = System.IO.Path.GetFullPath(options.Value.Path);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = file }.ToString();
        CreateSchema();
    }

    public Task AddAsync(OutboxMessage message, CancellationToken ct) => ExecuteAsync(
        $"""
        INSERT INTO Outbox ({Columns})
        VALUES ($id, $key, $payload, $status, $attempts, $next, NULL, $created, NULL);
        """,
        ct,
        ("$id", message.Id.ToString()),
        ("$key", message.IngestionKey),
        ("$payload", message.PayloadJson),
        ("$status", message.Status.ToString()),
        ("$attempts", message.Attempts),
        ("$next", ToStored(message.NextAttemptAt)),
        ("$created", ToStored(message.CreatedAt)));

    public Task<IReadOnlyList<OutboxMessage>> GetDueAsync(DateTimeOffset now, int maxCount, CancellationToken ct) =>
        QueryAsync(
            $"""
            SELECT {Columns} FROM Outbox
            WHERE Status = 'Pending' AND NextAttemptAt <= $now
            ORDER BY NextAttemptAt, CreatedAt LIMIT $max;
            """,
            ct,
            ("$now", ToStored(now)),
            ("$max", maxCount));

    public async Task<OutboxMessage?> GetNextPendingAsync(CancellationToken ct)
    {
        var found = await QueryAsync(
            $"SELECT {Columns} FROM Outbox WHERE Status = 'Pending' ORDER BY NextAttemptAt, CreatedAt LIMIT 1;", ct);
        return found.Count == 0 ? null : found[0];
    }

    public Task MarkDeliveredAsync(Guid id, DateTimeOffset at, CancellationToken ct) => ExecuteAsync(
        """
        UPDATE Outbox SET Status = 'Delivered', Attempts = Attempts + 1, DeliveredAt = $at, LastError = NULL
        WHERE Id = $id;
        """,
        ct,
        ("$id", id.ToString()),
        ("$at", ToStored(at)));

    public Task ScheduleRetryAsync(Guid id, DateTimeOffset nextAttemptAt, string error, CancellationToken ct) =>
        ExecuteAsync(
            "UPDATE Outbox SET Attempts = Attempts + 1, NextAttemptAt = $next, LastError = $error WHERE Id = $id;",
            ct,
            ("$id", id.ToString()),
            ("$next", ToStored(nextAttemptAt)),
            ("$error", error));

    public async Task MoveToDeadLetterAsync(Guid id, string reason, DateTimeOffset at, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var transaction = connection.BeginTransaction();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            """
            INSERT INTO DeadLetter (Id, IngestionKey, PayloadJson, Attempts, LastError, CreatedAt, Reason, FailedAt)
            SELECT Id, IngestionKey, PayloadJson, Attempts + 1, LastError, CreatedAt, $reason, $at
            FROM Outbox WHERE Id = $id;
            DELETE FROM Outbox WHERE Id = $id;
            """;
        command.Parameters.AddWithValue("$id", id.ToString());
        command.Parameters.AddWithValue("$reason", reason);
        command.Parameters.AddWithValue("$at", ToStored(at));
        await command.ExecuteNonQueryAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task<OutboxCounts> GetCountsAsync(CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT (SELECT COUNT(*) FROM Outbox WHERE Status = 'Pending'), (SELECT COUNT(*) FROM DeadLetter);";
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return new OutboxCounts(reader.GetInt32(0), reader.GetInt32(1));
    }

    private void CreateSchema()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS Outbox (
                Id TEXT PRIMARY KEY, IngestionKey TEXT NOT NULL, PayloadJson TEXT NOT NULL, Status TEXT NOT NULL,
                Attempts INTEGER NOT NULL, NextAttemptAt INTEGER NOT NULL, LastError TEXT NULL,
                CreatedAt INTEGER NOT NULL, DeliveredAt INTEGER NULL);
            CREATE INDEX IF NOT EXISTS IX_Outbox_Due ON Outbox (Status, NextAttemptAt);
            CREATE TABLE IF NOT EXISTS DeadLetter (
                Id TEXT PRIMARY KEY, IngestionKey TEXT NOT NULL, PayloadJson TEXT NOT NULL,
                Attempts INTEGER NOT NULL, LastError TEXT NULL, CreatedAt INTEGER NOT NULL,
                Reason TEXT NOT NULL, FailedAt INTEGER NOT NULL);
            """;
        command.ExecuteNonQuery();
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        // A commit reaches the disk before the source is told "accepted".
        command.CommandText = "PRAGMA synchronous = FULL;";
        await command.ExecuteNonQueryAsync(ct);
        return connection;
    }

    private async Task ExecuteAsync(string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = CreateCommand(connection, sql, parameters);
        await command.ExecuteNonQueryAsync(ct);
    }

    private async Task<IReadOnlyList<OutboxMessage>> QueryAsync(
        string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = CreateCommand(connection, sql, parameters);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var messages = new List<OutboxMessage>();
        while (await reader.ReadAsync(ct))
        {
            messages.Add(new OutboxMessage
            {
                Id = Guid.Parse(reader.GetString(0)),
                IngestionKey = reader.GetString(1),
                PayloadJson = reader.GetString(2),
                Status = Enum.Parse<OutboxStatus>(reader.GetString(3)),
                Attempts = reader.GetInt32(4),
                NextAttemptAt = FromStored(reader.GetInt64(5)),
                LastError = reader.IsDBNull(6) ? null : reader.GetString(6),
                CreatedAt = FromStored(reader.GetInt64(7)),
                DeliveredAt = reader.IsDBNull(8) ? null : FromStored(reader.GetInt64(8))
            });
        }

        return messages;
    }

    private static SqliteCommand CreateCommand(
        SqliteConnection connection, string sql, (string Name, object Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return command;
    }

    private static long ToStored(DateTimeOffset value) => value.ToUnixTimeMilliseconds();

    private static DateTimeOffset FromStored(long value) => DateTimeOffset.FromUnixTimeMilliseconds(value);
}
