namespace FieldEvents.Domain.Events;

/// <summary>Append-only record. Created only by the <see cref="Event"/> aggregate.</summary>
public sealed class EventStatusHistory
{
    /// <summary>Column size of <see cref="Note"/>.</summary>
    public const int MaxNoteLength = 500;

    /// <summary>Limit on caller text; the rest of the column is left for the generated Reassign prefix.</summary>
    public const int MaxUserNoteLength = 400;

    private EventStatusHistory() { }

    internal EventStatusHistory(Guid eventId, EventStatus? fromStatus, EventStatus toStatus, EventTrigger trigger,
        Guid? actorUserId, DateTimeOffset occurredAt, string? note)
    {
        EventId = eventId;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        Trigger = trigger;
        ActorUserId = actorUserId;
        OccurredAt = occurredAt;
        Note = note;
    }

    /// <summary>Database identity: never exposed as a resource, and breaks ties between equal timestamps.</summary>
    public long Id { get; private set; }
    public Guid EventId { get; private set; }
    public EventStatus? FromStatus { get; private set; }
    public EventStatus ToStatus { get; private set; }
    public EventTrigger Trigger { get; private set; }
    /// <summary>Null means System.</summary>
    public Guid? ActorUserId { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public string? Note { get; private set; }
}
