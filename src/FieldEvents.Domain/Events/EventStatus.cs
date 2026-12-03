namespace FieldEvents.Domain.Events;

/// <summary>ADR-07. <c>Closed</c> and <c>Cancelled</c> are final.</summary>
public enum EventStatus
{
    New,
    Assigned,
    InProgress,
    OnHold,
    Closed,
    Cancelled
}
