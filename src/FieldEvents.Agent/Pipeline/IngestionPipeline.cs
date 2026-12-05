using System.Text.Json;
using FieldEvents.Agent.Adapters;
using FieldEvents.Agent.Outbox;
using FieldEvents.Agent.Sources;

namespace FieldEvents.Agent.Pipeline;

public enum IngestionStatus
{
    Accepted,
    Unauthorized,
    Invalid,
    /// <summary>The adapter failed. Nothing was stored, so the source must send again.</summary>
    Failed
}

public sealed record IngestionOutcome(IngestionStatus Status, IReadOnlyList<string> Errors);

public interface IIngestionPipeline
{
    /// <param name="adapterType">
    /// The protocol the message arrived on. A source is accepted only on its own protocol, so a source
    /// whose trust relies on one channel (folder permissions, for example) cannot be reached through another.
    /// </param>
    Task<IngestionOutcome> ProcessAsync(
        string adapterType, string sourceId, SourceMessage message, CancellationToken ct);
}

/// <summary>Authenticate, validate, normalize, persist to the Outbox, and only then acknowledge.</summary>
public sealed class IngestionPipeline(
    ISourceRegistry sources,
    IEnumerable<ISourceAdapter> adapters,
    IOutboxStore outbox,
    TimeProvider time,
    ILogger<IngestionPipeline> logger) : IIngestionPipeline
{
    public async Task<IngestionOutcome> ProcessAsync(
        string adapterType, string sourceId, SourceMessage message, CancellationToken ct)
    {
        var source = sources.FindActive(sourceId);
        var adapter = adapters.FirstOrDefault(a => a.AdapterType == adapterType);
        if (source is null || adapter is null || source.AdapterType != adapterType)
        {
            logger.LogWarning(
                "Rejected a {AdapterType} message: source {SourceId} is unknown, inactive or uses another protocol.",
                adapterType, sourceId);
            return Outcome(IngestionStatus.Unauthorized);
        }

        NormalizationResult normalized;
        try
        {
            if (!await adapter.AuthenticateAsync(source, message, ct))
            {
                return Outcome(IngestionStatus.Unauthorized);
            }

            normalized = adapter.Normalize(source, message);
        }
        catch (Exception ex) when (ex is not (OperationCanceledException or NotImplementedException))
        {
            // One faulty adapter must not take the others down (ADR-01).
            logger.LogError(ex, "Adapter {AdapterType} failed on a message from {SourceId}.", adapterType, sourceId);
            return Outcome(IngestionStatus.Failed);
        }

        if (normalized.Event is not { } incoming)
        {
            return new IngestionOutcome(IngestionStatus.Invalid, normalized.Errors);
        }

        var now = time.GetUtcNow();
        await outbox.AddAsync(
            new OutboxMessage
            {
                Id = incoming.Id,
                IngestionKey = incoming.IngestionKey,
                PayloadJson = JsonSerializer.Serialize(incoming, JsonSerializerOptions.Web),
                Status = OutboxStatus.Pending,
                CreatedAt = now,
                NextAttemptAt = now
            },
            ct);

        logger.LogInformation("Stored {IngestionKey} in the Outbox.", incoming.IngestionKey);
        return Outcome(IngestionStatus.Accepted);
    }

    private static IngestionOutcome Outcome(IngestionStatus status) => new(status, []);
}
