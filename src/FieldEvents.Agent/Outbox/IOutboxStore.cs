namespace FieldEvents.Agent.Outbox;

public interface IOutboxStore
{
    /// <summary>Must be durable before it returns: the source gets 202 right after.</summary>
    Task AddAsync(OutboxMessage message, CancellationToken ct);

    /// <summary>Pending messages whose next attempt time has arrived.</summary>
    Task<IReadOnlyList<OutboxMessage>> GetDueAsync(DateTimeOffset now, int maxCount, CancellationToken ct);

    /// <summary>The pending message that has waited longest for an attempt, due or not. Used as a probe.</summary>
    Task<OutboxMessage?> GetNextPendingAsync(CancellationToken ct);

    Task MarkDeliveredAsync(Guid id, DateTimeOffset at, CancellationToken ct);

    /// <summary>Counts a failed attempt and sets the next one.</summary>
    Task ScheduleRetryAsync(Guid id, DateTimeOffset nextAttemptAt, string error, CancellationToken ct);

    Task MoveToDeadLetterAsync(Guid id, string reason, DateTimeOffset at, CancellationToken ct);

    Task<OutboxCounts> GetCountsAsync(CancellationToken ct);
}
