using FieldEvents.Agent.Sources;

namespace FieldEvents.Agent.Adapters;

/// <summary>
/// STUB: legacy systems that drop files.
/// Authentication design: a folder per source, writable only by that source's account, plus a signature file
/// next to each data file. A system that cannot sign relies on folder permissions only (declared limitation).
/// </summary>
public sealed class FilePollingAdapter : ISourceAdapter
{
    public string AdapterType => "FilePolling";

    public Task<bool> AuthenticateAsync(SourceDefinition source, SourceMessage message, CancellationToken ct) =>
        throw new NotImplementedException("Stub.");

    public NormalizationResult Normalize(SourceDefinition source, SourceMessage message) =>
        throw new NotImplementedException("Stub.");
}
