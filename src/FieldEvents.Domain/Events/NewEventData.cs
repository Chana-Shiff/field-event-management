namespace FieldEvents.Domain.Events;

public sealed record NewEventData(
    string IngestionKey,
    string SourceId,
    string Title,
    string? Description,
    string? LocationText,
    EventPriority Priority,
    DateTimeOffset OccurredAt);
