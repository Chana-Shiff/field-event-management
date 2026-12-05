namespace FieldEvents.Agent.Outbox;

public enum OutboxStatus
{
    Pending,
    Delivered
}

public sealed class OutboxMessage
{
    public Guid Id { get; set; }
    public string IngestionKey { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public OutboxStatus Status { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public string? LastError { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeliveredAt { get; set; }
}

public sealed record OutboxCounts(int Pending, int DeadLetter);

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    /// <summary>The SQLite file. A Docker volume in the compose setup.</summary>
    public string Path { get; set; } = "data/outbox.db";
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(1);
    public int BatchSize { get; set; } = 20;
    public TimeSpan BaseRetryDelay { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromSeconds(60);
    /// <summary>After a transient failure, a message older than this goes to DeadLetter.</summary>
    public TimeSpan MaxAge { get; set; } = TimeSpan.FromDays(7);
    /// <summary>How often to try again while delivery is stopped by a configuration fault.</summary>
    public TimeSpan ProbeInterval { get; set; } = TimeSpan.FromMinutes(1);
    public int PendingWarningThreshold { get; set; } = 100;
}
