using FieldEvents.Contracts;

namespace FieldEvents.Agent.Sources;

public sealed class SourceDefinition
{
    public string SourceId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string AdapterType { get; set; } = string.Empty;
    /// <summary>A configuration key that holds the secret. The secret itself is never in sources.json.</summary>
    public string SecretRef { get; set; } = string.Empty;
    public bool Active { get; set; }
}

public sealed class SourcesOptions
{
    public List<SourceDefinition> Sources { get; set; } = [];

    /// <summary>
    /// Ids are unique and contain no ':'. The id prefixes the IngestionKey, so this keeps one source from
    /// producing another source's keys.
    /// </summary>
    public static bool HasValidIds(SourcesOptions options) =>
        options.Sources.All(s => s.SourceId.Length is > 0 and <= IngestionLimits.SourceIdMaxLength
                                 && !s.SourceId.Contains(':'))
        && options.Sources.Select(s => s.SourceId).Distinct().Count() == options.Sources.Count;
}
