namespace FieldEvents.Agent.Outbox;

public interface IOutboxStore
{
    /// <summary>Must be durable before it returns: the source gets 202 right after.</summary>
    Task AddAsync(OutboxMessage message, CancellationToken ct);
    Task<IReadOnlyList<OutboxMessage>> GetDueAsync(DateTimeOffset now, int maxCount, CancellationToken ct);
    Task MarkDeliveredAsync(Guid id, DateTimeOffset at, CancellationToken ct);
    Task ScheduleRetryAsync(Guid id, DateTimeOffset nextAttemptAt, string error, CancellationToken ct);
    Task MoveToDeadLetterAsync(Guid id, string reason, DateTimeOffset at, CancellationToken ct);
    Task<int> CountPendingAsync(CancellationToken ct);
}

/// <summary>Skeleton: SQLite on a Docker volume, implemented in step 5.</summary>
public sealed class SqliteOutboxStore : IOutboxStore
{
    public Task AddAsync(OutboxMessage message, CancellationToken ct) => throw NotYet();
    public Task<IReadOnlyList<OutboxMessage>> GetDueAsync(DateTimeOffset now, int maxCount, CancellationToken ct) => throw NotYet();
    public Task MarkDeliveredAsync(Guid id, DateTimeOffset at, CancellationToken ct) => throw NotYet();
    public Task ScheduleRetryAsync(Guid id, DateTimeOffset nextAttemptAt, string error, CancellationToken ct) => throw NotYet();
    public Task MoveToDeadLetterAsync(Guid id, string reason, DateTimeOffset at, CancellationToken ct) => throw NotYet();
    public Task<int> CountPendingAsync(CancellationToken ct) => throw NotYet();

    private static NotImplementedException NotYet() => new("Step 5: SQLite Outbox.");
}
