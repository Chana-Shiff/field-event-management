using FieldEvents.Domain.Events;

namespace FieldEvents.Application.Events;

public sealed record EventSummaryDto(Guid Id, string Title, EventPriority Priority, EventStatus Status,
    string? Location, Guid? AssignedTechnicianId, DateTimeOffset OccurredAt, DateTimeOffset ReceivedAt);

public sealed record EventDetailsDto(Guid Id, string SourceId, string Title, string? Description, string? Location,
    EventPriority Priority, EventStatus Status, Guid? AssignedTechnicianId, DateTimeOffset OccurredAt,
    DateTimeOffset ReceivedAt, DateTimeOffset UpdatedAt, string RowVersion);

/// <summary>The only fields a technician sees for an unassigned event (ADR-05).</summary>
public sealed record AvailableEventDto(Guid Id, string Title, EventPriority Priority, string? Location);

public sealed record HistoryEntryDto(EventStatus? FromStatus, EventStatus ToStatus, EventTrigger Trigger,
    Guid? ActorUserId, DateTimeOffset OccurredAt, string? Note);

public sealed record TechnicianStatusDto(Guid Id, string DisplayName, bool IsOnline, DateTimeOffset? LastSeenAt);
