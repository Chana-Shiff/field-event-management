using FieldEvents.Domain.Abstractions;
using FieldEvents.Domain.Users;

namespace FieldEvents.Domain.Events;

/// <summary>
/// Event aggregate. State changes only through domain methods, so no status change can skip history.
/// Every method validates first and mutates last: a rejected call leaves the event untouched.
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
    public static Event CreateFromIngestion(NewEventData data, IClock clock)
    {
        RequireText(data.IngestionKey, nameof(data.IngestionKey));
        RequireText(data.SourceId, nameof(data.SourceId));
        RequireText(data.Title, nameof(data.Title));
        RequireDefined(data.Priority);

        var now = clock.UtcNow;
        var created = new Event
        {
            Id = Guid.NewGuid(),
            IngestionKey = data.IngestionKey,
            SourceId = data.SourceId,
            Title = data.Title,
            Description = data.Description,
            LocationText = data.LocationText,
            Priority = data.Priority,
            Status = EventStatus.New,
            OccurredAt = data.OccurredAt.ToUniversalTime(),
            ReceivedAt = now
        };
        created.Record(null, EventTrigger.Created, Actor.System, now, null);
        return created;
    }

    /// <summary>
    /// Applies a transition from <see cref="EventTransitions"/>. <paramref name="technicianId"/> is required for
    /// assignment triggers and rejected for all others. The caller must verify that it belongs to a technician.
    /// </summary>
    /// <exception cref="InvalidTransitionException">The trigger is not allowed from the current status.</exception>
    /// <exception cref="ForbiddenTransitionException">Wrong role, or not the assigned technician.</exception>
    /// <exception cref="DomainValidationException">Bad target technician or note.</exception>
    public void Apply(EventTrigger trigger, Actor actor, IClock clock, Guid? technicianId = null, string? note = null)
    {
        var rule = EventTransitions.Find(Status, trigger) ?? throw new InvalidTransitionException(Status, trigger);

        RequireRole(actor, rule.AllowedRole);
        if (rule.AllowedRole == UserRole.Technician && actor.UserId != AssignedTechnicianId)
        {
            throw new ForbiddenTransitionException("Only the assigned technician may perform this action.");
        }

        RequireValidTarget(rule, technicianId);
        var historyNote = ComposeNote(trigger, technicianId, note);

        var from = Status;
        Status = rule.To;
        if (rule.RequiresAssignee)
        {
            AssignedTechnicianId = technicianId;
        }

        Record(from, trigger, actor, clock.UtcNow, historyNote);
    }

    /// <summary>Dispatcher only, blocked in final states, adds a history record. Same priority is a no-op.</summary>
    public void ChangePriority(EventPriority priority, Actor actor, IClock clock)
    {
        if (EventTransitions.IsFinal(Status))
        {
            throw new InvalidTransitionException(Status, EventTrigger.PriorityChanged);
        }

        RequireRole(actor, UserRole.Dispatcher);
        RequireDefined(priority);
        if (priority == Priority)
        {
            return;
        }

        var note = $"{Priority} → {priority}";
        Priority = priority;
        Record(Status, EventTrigger.PriorityChanged, actor, clock.UtcNow, note);
    }

    private void Record(EventStatus? from, EventTrigger trigger, Actor actor, DateTimeOffset at, string? note)
    {
        UpdatedAt = at;
        _history.Add(new EventStatusHistory(Id, from, Status, trigger, actor.UserId, at, note));
    }

    /// <summary>Requires a real user: a role without a user id would be recorded in history as System.</summary>
    private static void RequireRole(Actor actor, UserRole role)
    {
        if (actor.UserId is null || actor.Role != role)
        {
            throw new ForbiddenTransitionException($"This action requires the {role} role.");
        }
    }

    private void RequireValidTarget(TransitionRule rule, Guid? technicianId)
    {
        if (!rule.RequiresAssignee)
        {
            if (technicianId is not null)
            {
                throw new DomainValidationException($"Trigger '{rule.Trigger}' does not accept a technician.");
            }

            return;
        }

        if (technicianId is null || technicianId == Guid.Empty)
        {
            throw new DomainValidationException($"Trigger '{rule.Trigger}' requires a technician.");
        }

        // Would silently throw an InProgress or OnHold event back to Assigned.
        if (rule.Trigger == EventTrigger.Reassign && technicianId == AssignedTechnicianId)
        {
            throw new DomainValidationException("The event is already assigned to this technician.");
        }
    }

    private string? ComposeNote(EventTrigger trigger, Guid? technicianId, string? note)
    {
        var text = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (text?.Length > EventStatusHistory.MaxUserNoteLength)
        {
            throw new DomainValidationException($"A note is limited to {EventStatusHistory.MaxUserNoteLength} characters.");
        }

        if (trigger != EventTrigger.Reassign)
        {
            return text;
        }

        var change = $"Technician {AssignedTechnicianId} → {technicianId}";
        return text is null ? change : $"{change}. {text}";
    }

    private static void RequireText(string value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainValidationException($"{field} is required.");
        }
    }

    private static void RequireDefined(EventPriority priority)
    {
        if (!Enum.IsDefined(priority))
        {
            throw new DomainValidationException($"Unknown priority '{priority}'.");
        }
    }
}
