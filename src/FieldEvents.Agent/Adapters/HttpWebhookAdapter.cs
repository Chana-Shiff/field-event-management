using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FieldEvents.Agent.Sources;
using FieldEvents.Contracts;

namespace FieldEvents.Agent.Adapters;

/// <summary>
/// POST /sources/{sourceId}/events (ADR-02):
/// X-Signature = hex(HMAC-SHA256(secret, X-Timestamp + "." + body)), with a window of 5 minutes either way
/// and a constant-time comparison. The reason for a rejection goes to the log only.
/// </summary>
public sealed partial class HttpWebhookAdapter(
    ISecretResolver secrets, TimeProvider time, ILogger<HttpWebhookAdapter> logger) : ISourceAdapter
{
    public const string Type = "HttpWebhook";
    public const string TimestampHeader = "X-Timestamp";
    public const string SignatureHeader = "X-Signature";

    public static readonly TimeSpan AllowedClockSkew = TimeSpan.FromMinutes(5);

    public string AdapterType => Type;

    public Task<bool> AuthenticateAsync(SourceDefinition source, SourceMessage message, CancellationToken ct)
    {
        var failure = FindAuthenticationFailure(source, message);
        if (failure is not null)
        {
            logger.LogWarning("Rejected a message from source {SourceId}: {Reason}.", source.SourceId, failure);
        }

        return Task.FromResult(failure is null);
    }

    public static byte[] ComputeSignature(string secret, string timestamp, ReadOnlySpan<byte> body)
    {
        using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret));
        hmac.AppendData(Encoding.UTF8.GetBytes(timestamp + "."));
        hmac.AppendData(body);
        return hmac.GetHashAndReset();
    }

    public NormalizationResult Normalize(SourceDefinition source, SourceMessage message)
    {
        WebhookPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<WebhookPayload>(message.Body.Span, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            payload = null;
        }

        if (payload is null)
        {
            return new NormalizationResult(null, ["The body is not a valid JSON event."]);
        }

        var errors = new List<string>();
        var externalId = Clean(payload.ExternalId);
        var title = Clean(payload.Title);
        var description = Clean(payload.Description);
        var location = Clean(payload.Location);

        if (title is null)
        {
            errors.Add("title is required.");
        }

        Limit(title, IngestionLimits.TitleMaxLength, "title", errors);
        Limit(description, IngestionLimits.DescriptionMaxLength, "description", errors);
        Limit(location, IngestionLimits.LocationMaxLength, "location", errors);

        // An unknown value is rejected rather than defaulted: a typo must not silently downgrade "Critical".
        var priority = IngestionPriority.Normalize(payload.Priority);
        if (priority is null)
        {
            errors.Add($"priority must be one of: {string.Join(", ", IngestionPriority.Names)}.");
        }

        var occurredAt = ReadOccurredAt(payload.OccurredAt, externalId is not null, errors);

        // Without an external id the key comes from the content, so a re-signed resend keeps the same key.
        var key = externalId is not null
            ? $"{source.SourceId}:{externalId}"
            : $"{source.SourceId}:sha256:{Convert.ToHexStringLower(SHA256.HashData(message.Body.Span))}";
        Limit(key, IngestionLimits.IngestionKeyMaxLength, "externalId (with the source id)", errors);

        if (errors.Count > 0)
        {
            return new NormalizationResult(null, errors);
        }

        return new NormalizationResult(
            new IncomingEventDto(Guid.NewGuid(), key, source.SourceId, title!, description, location, priority,
                occurredAt),
            []);
    }

    private string? FindAuthenticationFailure(SourceDefinition source, SourceMessage message)
    {
        var secret = secrets.Resolve(source.SecretRef);
        if (string.IsNullOrWhiteSpace(secret))
        {
            return "no secret is configured for the source";
        }

        if (!message.Metadata.TryGetValue(TimestampHeader, out var timestamp)
            || !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
        {
            return "X-Timestamp is missing or is not Unix seconds";
        }

        var skew = time.GetUtcNow().ToUnixTimeSeconds() - seconds;
        if (Math.Abs(skew) > (long)AllowedClockSkew.TotalSeconds)
        {
            return $"X-Timestamp is {skew} seconds away from the Agent clock (check NTP at the source)";
        }

        if (!message.Metadata.TryGetValue(SignatureHeader, out var signature))
        {
            return "X-Signature is missing";
        }

        byte[] provided;
        try
        {
            provided = Convert.FromHexString(signature);
        }
        catch (FormatException)
        {
            return "X-Signature is not hexadecimal";
        }

        var expected = ComputeSignature(secret, timestamp, message.Body.Span);
        return CryptographicOperations.FixedTimeEquals(provided, expected) ? null : "the signature does not match";
    }

    private DateTimeOffset ReadOccurredAt(string? value, bool hasExternalId, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (!hasExternalId)
            {
                errors.Add("occurredAt is required when externalId is not provided.");
            }

            return time.GetUtcNow();
        }

        // A time without an offset would be read as the Agent's local time.
        if (IsoWithOffset().IsMatch(value)
            && DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return parsed.ToUniversalTime();
        }

        errors.Add("occurredAt must be ISO 8601 with an offset, for example 2026-12-05T08:15:00Z.");
        return default;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static void Limit(string? value, int maxLength, string field, List<string> errors)
    {
        if (value?.Length > maxLength)
        {
            errors.Add($"{field} is limited to {maxLength} characters.");
        }
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:\d{2})$")]
    private static partial Regex IsoWithOffset();

    private sealed record WebhookPayload(
        string? ExternalId, string? Title, string? Description, string? Location, string? Priority,
        string? OccurredAt);
}
