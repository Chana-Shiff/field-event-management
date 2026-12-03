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
}
