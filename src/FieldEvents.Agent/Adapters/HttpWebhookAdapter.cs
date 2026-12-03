using FieldEvents.Agent.Sources;

namespace FieldEvents.Agent.Adapters;

/// <summary>
/// POST /sources/{sourceId}/events. Step 5 implements:
/// X-Signature = HMAC-SHA256(secret, X-Timestamp + "." + body), a window of 5 minutes either way,
/// constant-time comparison, and 401 without detail (the reason goes to the log only).
/// IngestionKey = sourceId:externalId, or sourceId:sha256:SHA256(body) with occurredAt required.
/// </summary>
public sealed class HttpWebhookAdapter(ISecretResolver secrets) : ISourceAdapter
{
    public const string Type = "HttpWebhook";

    private readonly ISecretResolver _secrets = secrets;

    public string AdapterType => Type;

    public Task<bool> AuthenticateAsync(SourceDefinition source, SourceMessage message, CancellationToken ct) =>
        throw new NotImplementedException("Step 5: HMAC authentication.");

    public NormalizationResult Normalize(SourceDefinition source, SourceMessage message) =>
        throw new NotImplementedException("Step 5: normalization.");
}
