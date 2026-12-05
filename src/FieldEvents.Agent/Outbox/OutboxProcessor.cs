using System.Text.Json;
using FieldEvents.Agent.Server;
using FieldEvents.Contracts;
using Microsoft.Extensions.Options;

namespace FieldEvents.Agent.Outbox;

/// <summary>
/// One delivery cycle, with the retry rules of ADR-03/ADR-04:
/// accepted: done; broken message: DeadLetter at once; transient failure: backoff, and DeadLetter only past
/// the maximum age; configuration fault: stop the whole queue and probe periodically.
/// </summary>
public sealed class OutboxProcessor(
    IOutboxStore store,
    IServerClient server,
    TimeProvider time,
    IOptions<OutboxOptions> options,
    ILogger<OutboxProcessor> logger)
{
    private readonly OutboxOptions _options = options.Value;
    private volatile string? _pauseReason;
    private DateTimeOffset _nextProbeAt;

    /// <summary>Not null while delivery is stopped because of a configuration fault.</summary>
    public string? PauseReason => _pauseReason;

    public static TimeSpan RetryDelay(int previousAttempts, TimeSpan baseDelay, TimeSpan maxDelay, double jitter)
    {
        var exponential = baseDelay.TotalMilliseconds * Math.Pow(2, Math.Min(previousAttempts, 30));
        var capped = Math.Min(exponential, maxDelay.TotalMilliseconds);
        // Between half and all of the delay: messages that failed together do not return together.
        return TimeSpan.FromMilliseconds(capped / 2 * (1 + jitter));
    }

    public async Task RunOnceAsync(CancellationToken ct)
    {
        if (_pauseReason is not null)
        {
            await ProbeAsync(ct);
            return;
        }

        foreach (var message in await store.GetDueAsync(time.GetUtcNow(), _options.BatchSize, ct))
        {
            var result = await SendAsync(message, ct);
            switch (result.Outcome)
            {
                case DeliveryOutcome.Delivered:
                    await DeliveredAsync(message, ct);
                    break;
                case DeliveryOutcome.Rejected:
                    await DeadLetterAsync(message, $"rejected by the server ({result.Detail})", ct);
                    break;
                case DeliveryOutcome.TransientFailure:
                    await RetryLaterAsync(message, result.Detail, ct);
                    break;
                case DeliveryOutcome.NotAttempted:
                    // The circuit is open. Nothing was sent, so no attempt is counted.
                    return;
                default:
                    await PauseAsync(message, result.Detail, ct);
                    return;
            }
        }
    }

    private async Task ProbeAsync(CancellationToken ct)
    {
        if (time.GetUtcNow() < _nextProbeAt)
        {
            return;
        }

        if (await store.GetNextPendingAsync(ct) is not { } message)
        {
            _pauseReason = null;
            return;
        }

        var result = await SendAsync(message, ct);
        switch (result.Outcome)
        {
            case DeliveryOutcome.Delivered:
                Resume();
                await DeliveredAsync(message, ct);
                break;
            case DeliveryOutcome.Rejected:
                Resume();
                await DeadLetterAsync(message, $"rejected by the server ({result.Detail})", ct);
                break;
            case DeliveryOutcome.NotAttempted:
                break;
            default:
                // Still stopped. No age check here: a stopped queue never moves to DeadLetter.
                await PauseAsync(message, result.Detail, ct);
                break;
        }
    }

    private async Task<DeliveryResult> SendAsync(OutboxMessage message, CancellationToken ct)
    {
        IncomingEventDto? incoming;
        try
        {
            incoming = JsonSerializer.Deserialize<IncomingEventDto>(message.PayloadJson, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            incoming = null;
        }

        if (incoming is null)
        {
            return new DeliveryResult(DeliveryOutcome.Rejected, "the stored payload cannot be read");
        }

        try
        {
            return await server.SendAsync(incoming, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // An unforeseen error must not leave one message blocking the head of the queue.
            logger.LogError(ex, "Unexpected error while sending {IngestionKey}.", message.IngestionKey);
            return new DeliveryResult(DeliveryOutcome.TransientFailure, ex.GetType().Name);
        }
    }

    private async Task DeliveredAsync(OutboxMessage message, CancellationToken ct)
    {
        await store.MarkDeliveredAsync(message.Id, time.GetUtcNow(), ct);
        logger.LogInformation("Delivered {IngestionKey}.", message.IngestionKey);
    }

    private async Task RetryLaterAsync(OutboxMessage message, string detail, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        if (now - message.CreatedAt >= _options.MaxAge)
        {
            await DeadLetterAsync(message, $"older than {_options.MaxAge}; last failure: {detail}", ct);
            return;
        }

        var delay = RetryDelay(
            message.Attempts, _options.BaseRetryDelay, _options.MaxRetryDelay, Random.Shared.NextDouble());
        await store.ScheduleRetryAsync(message.Id, now + delay, detail, ct);
        logger.LogWarning("Delivery of {IngestionKey} failed ({Detail}). Next attempt in {Delay}.",
            message.IngestionKey, detail, delay);
    }

    private async Task DeadLetterAsync(OutboxMessage message, string reason, CancellationToken ct)
    {
        await store.MoveToDeadLetterAsync(message.Id, reason, time.GetUtcNow(), ct);
        logger.LogError("Moved {IngestionKey} to DeadLetter: {Reason}.", message.IngestionKey, reason);
    }

    private async Task PauseAsync(OutboxMessage message, string detail, CancellationToken ct)
    {
        var next = time.GetUtcNow() + _options.ProbeInterval;
        // Moving the probe message back lets the next probe pick another one, so a single message that
        // draws an unexpected answer cannot hold the queue forever.
        await store.ScheduleRetryAsync(message.Id, next, detail, ct);
        _nextProbeAt = next;
        _pauseReason = detail;
        logger.LogError(
            "Delivery is stopped for the whole queue ({Detail}). Check the Agent configuration. " +
            "Ingestion continues; the next probe is in {Interval}.", detail, _options.ProbeInterval);
    }

    private void Resume()
    {
        _pauseReason = null;
        logger.LogInformation("The server answers again; delivery resumes.");
    }
}
