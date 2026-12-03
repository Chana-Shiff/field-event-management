using FieldEvents.Agent.Sources;
using FieldEvents.Contracts;

namespace FieldEvents.Agent.Adapters;

/// <summary>A raw message as received, before any trust is given to it.</summary>
public sealed record SourceMessage(IReadOnlyDictionary<string, string> Metadata, ReadOnlyMemory<byte> Body);

public sealed record NormalizationResult(IncomingEventDto? Event, IReadOnlyList<string> Errors);

/// <summary>
/// One implementation per source protocol (ADR-01). Authentication depends on the protocol, so it belongs
/// to the adapter (ADR-02). Persisting and delivery are shared by the pipeline.
/// </summary>
public interface ISourceAdapter
{
    string AdapterType { get; }

    Task<bool> AuthenticateAsync(SourceDefinition source, SourceMessage message, CancellationToken ct);

    NormalizationResult Normalize(SourceDefinition source, SourceMessage message);
}
