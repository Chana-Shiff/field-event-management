using FieldEvents.Agent.Sources;

namespace FieldEvents.Agent.Adapters;

/// <summary>
/// STUB: sensors over MQTT (MQTTnet).
/// Authentication design: TLS to the broker, a credential or certificate per device, permission to publish
/// only to its own topic, and an HMAC signature inside the message. Messages may be delayed, so no
/// 5 minute window is assumed; duplicates are stopped by IngestionKey.
/// Relying on broker permissions alone was rejected.
/// </summary>
public sealed class MqttAdapter : ISourceAdapter
{
    public string AdapterType => "Mqtt";

    public Task<bool> AuthenticateAsync(SourceDefinition source, SourceMessage message, CancellationToken ct) =>
        throw new NotImplementedException("Stub.");

    public NormalizationResult Normalize(SourceDefinition source, SourceMessage message) =>
        throw new NotImplementedException("Stub.");
}
