using FieldEvents.Domain.Abstractions;
using FieldEvents.Domain.Users;

namespace FieldEvents.Domain.Events;

/// <summary>
/// Event aggregate. State changes only through domain methods, so no status change can skip history.
/// Skeleton: the transition table and the method bodies are implemented in step 4 (ADR-07).
/// </summary>
public sealed class Event
{
    private readonly List<EventStatusHistory> _history = [];

    private Event() { }

    public Guid Id { get; private set; }
    public string IngestionKey { get; private set; } = string.Empty;
    public string SourceId { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string? LocationText { get; private set; }
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    public EventPriority Priority { get; private set; }
    public EventStatus Status { get; private set; }
    public Guid? AssignedTechnicianId { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public DateTimeOffset ReceivedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public IReadOnlyCollection<EventStatusHistory> History => _history.AsReadOnly();

    /// <summary>Creates a New event and its first history record (null to New, actor = System).</summary>
    public static Event CreateFromIngestion(NewEventData data, IClock clock) =>
        throw new NotImplementedException("Step 4: State Machine.");

    /// <summary>Applies a transition; <paramref name="technicianId"/> is required for assignment triggers.</summary>
    public void Apply(EventTrigger trigger, Actor actor, IClock clock, Guid? technicianId = null, string? note = null) =>
        throw new NotImplementedException("Step 4: State Machine.");

    /// <summary>Dispatcher only, blocked in final states, adds a history record.</summary>
    public void ChangePriority(EventPriority priority, Actor actor, IClock clock) =>
        throw new NotImplementedException("Step 4: State Machine.");
}
