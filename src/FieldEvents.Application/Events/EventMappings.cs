using FieldEvents.Domain.Events;

namespace FieldEvents.Application.Events;

/// <summary>Explicit outbound mapping only. There is no inbound mapping onto entities (ADR-09).</summary>
public static class EventMappings
{
    public static EventSummaryDto ToSummaryDto(this Event e) =>
        new(e.Id, e.Title, e.Priority, e.Status, e.LocationText, e.AssignedTechnicianId, e.OccurredAt, e.ReceivedAt);

    public static EventDetailsDto ToDetailsDto(this Event e) =>
        new(e.Id, e.SourceId, e.Title, e.Description, e.LocationText, e.Priority, e.Status, e.AssignedTechnicianId,
            e.OccurredAt, e.ReceivedAt, e.UpdatedAt, Convert.ToBase64String(e.RowVersion));

    public static AvailableEventDto ToAvailableDto(this Event e) =>
        new(e.Id, e.Title, e.Priority, e.LocationText);

    public static HistoryEntryDto ToDto(this EventStatusHistory h) =>
        new(h.FromStatus, h.ToStatus, h.Trigger, h.ActorUserId, h.OccurredAt, h.Note);
}
