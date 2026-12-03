namespace FieldEvents.Agent.Outbox;

/// <summary>
/// Background delivery loop. Step 5: read due rows, send, mark delivered; retry with exponential backoff
/// and jitter behind a circuit breaker; move permanent failures to DeadLetter.
/// </summary>
public sealed class OutboxDispatcher(ILogger<OutboxDispatcher> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogWarning("Outbox dispatcher is a skeleton: nothing is delivered yet.");
        return Task.CompletedTask;
    }
}
