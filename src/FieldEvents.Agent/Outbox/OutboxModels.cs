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

public sealed record DeadLetter(OutboxMessage Message, string Reason, DateTimeOffset FailedAt);
