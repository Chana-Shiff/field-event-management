using FieldEvents.Agent.Adapters;
using FieldEvents.Agent.Outbox;
using FieldEvents.Agent.Sources;

namespace FieldEvents.Agent.Pipeline;

public enum IngestionStatus
{
    Accepted,
    Unauthorized,
    Invalid
}

public sealed record IngestionOutcome(IngestionStatus Status, IReadOnlyList<string> Errors);

public interface IIngestionPipeline
{
    Task<IngestionOutcome> ProcessAsync(string sourceId, SourceMessage message, CancellationToken ct);
}

/// <summary>Authenticate, validate, normalize, persist to the Outbox, and only then acknowledge.</summary>
public sealed class IngestionPipeline(
    ISourceRegistry sources,
    IEnumerable<ISourceAdapter> adapters,
    IOutboxStore outbox) : IIngestionPipeline
{
    private readonly ISourceRegistry _sources = sources;
    private readonly IEnumerable<ISourceAdapter> _adapters = adapters;
    private readonly IOutboxStore _outbox = outbox;

    public Task<IngestionOutcome> ProcessAsync(string sourceId, SourceMessage message, CancellationToken ct) =>
        throw new NotImplementedException("Step 5: ingestion pipeline.");
}
