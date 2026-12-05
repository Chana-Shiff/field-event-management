namespace FieldEvents.Contracts;

/// <summary>Canonical event sent by the Agent to the server (ADR-03).</summary>
public sealed record IncomingEventDto(
    Guid Id,
    string IngestionKey,
    string SourceId,
    string Title,
    string? Description,
    string? Location,
    string? Priority,
    DateTimeOffset OccurredAt);

/// <summary>Body of 201 (created) and 200 (duplicate).</summary>
public sealed record IngestEventResponse(Guid EventId);

public static class AgentApi
{
    public const string EventsPath = "/api/internal/v1/events";
    public const string ApiKeyHeader = "X-Agent-Api-Key";
}

/// <summary>Limits of the ingestion contract. Enforced by the Agent at the edge and again by the server.</summary>
public static class IngestionLimits
{
    public const int SourceIdMaxLength = 64;
    public const int IngestionKeyMaxLength = 256;
    public const int TitleMaxLength = 200;
    public const int DescriptionMaxLength = 4000;
    public const int LocationMaxLength = 400;
}

/// <summary>Priority values on the wire. A test keeps them equal to the Domain enum.</summary>
public static class IngestionPriority
{
    public const string Default = "Normal";

    public static IReadOnlyList<string> Names { get; } = ["Low", "Normal", "High", "Critical"];

    /// <returns>The canonical name; the default when none was given; null when the value is unknown.</returns>
    public static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value)
        ? Default
        : Names.FirstOrDefault(name => string.Equals(name, value.Trim(), StringComparison.OrdinalIgnoreCase));
}
