using Microsoft.Extensions.Options;

namespace FieldEvents.Agent.Sources;

public interface ISourceRegistry
{
    SourceDefinition? FindActive(string sourceId);
}

public sealed class SourceRegistry(IOptionsMonitor<SourcesOptions> options) : ISourceRegistry
{
    public SourceDefinition? FindActive(string sourceId) =>
        options.CurrentValue.Sources.FirstOrDefault(s => s.Active && s.SourceId == sourceId);
}

public interface ISecretResolver
{
    string? Resolve(string secretRef);
}

/// <summary>Reads from environment variables, user secrets or Docker secrets (Key Vault in production).</summary>
public sealed class ConfigurationSecretResolver(IConfiguration configuration) : ISecretResolver
{
    public string? Resolve(string secretRef) => configuration[secretRef];
}
