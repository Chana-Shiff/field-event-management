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
