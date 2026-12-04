using FieldEvents.Domain.Users;

namespace FieldEvents.Domain.Events;

/// <summary>One legal transition. <c>RequiresAssignee</c> means the caller must name the target technician.</summary>
public sealed record TransitionRule(
    EventStatus From,
    EventTrigger Trigger,
    EventStatus To,
    UserRole AllowedRole,
    bool RequiresAssignee = false);

/// <summary>
/// The single source of the workflow rules (ADR-07). A (status, trigger) pair that is not listed is blocked.
/// A rule allowed to <see cref="UserRole.Technician"/> is allowed only to the assigned technician.
/// </summary>
public static class EventTransitions
{
    private const UserRole Dispatcher = UserRole.Dispatcher;
    private const UserRole Technician = UserRole.Technician;

    public static IReadOnlyList<TransitionRule> Rules { get; } = Array.AsReadOnly<TransitionRule>(
    [
        new(EventStatus.New,        EventTrigger.Assign,       EventStatus.Assigned,   Dispatcher, RequiresAssignee: true),
        new(EventStatus.New,        EventTrigger.ApproveClaim, EventStatus.Assigned,   Dispatcher, RequiresAssignee: true),
        new(EventStatus.Assigned,   EventTrigger.Reassign,     EventStatus.Assigned,   Dispatcher, RequiresAssignee: true),
        new(EventStatus.InProgress, EventTrigger.Reassign,     EventStatus.Assigned,   Dispatcher, RequiresAssignee: true),
        new(EventStatus.OnHold,     EventTrigger.Reassign,     EventStatus.Assigned,   Dispatcher, RequiresAssignee: true),

        new(EventStatus.Assigned,   EventTrigger.Start,        EventStatus.InProgress, Technician),
        new(EventStatus.InProgress, EventTrigger.Hold,         EventStatus.OnHold,     Technician),
        new(EventStatus.OnHold,     EventTrigger.Resume,       EventStatus.InProgress, Technician),
        new(EventStatus.InProgress, EventTrigger.Complete,     EventStatus.Closed,     Technician),

        new(EventStatus.New,        EventTrigger.Close,        EventStatus.Closed,     Dispatcher),
        new(EventStatus.Assigned,   EventTrigger.Close,        EventStatus.Closed,     Dispatcher),
        new(EventStatus.InProgress, EventTrigger.Close,        EventStatus.Closed,     Dispatcher),
        new(EventStatus.OnHold,     EventTrigger.Close,        EventStatus.Closed,     Dispatcher),

        new(EventStatus.New,        EventTrigger.Cancel,       EventStatus.Cancelled,  Dispatcher),
        new(EventStatus.Assigned,   EventTrigger.Cancel,       EventStatus.Cancelled,  Dispatcher),
        new(EventStatus.InProgress, EventTrigger.Cancel,       EventStatus.Cancelled,  Dispatcher),
        new(EventStatus.OnHold,     EventTrigger.Cancel,       EventStatus.Cancelled,  Dispatcher),
    ]);

    // ToDictionary throws on a duplicate (status, trigger) pair, so the table cannot be ambiguous.
    private static readonly Dictionary<(EventStatus, EventTrigger), TransitionRule> Lookup =
        Rules.ToDictionary(r => (r.From, r.Trigger));

    public static TransitionRule? Find(EventStatus from, EventTrigger trigger) => Lookup.GetValueOrDefault((from, trigger));

    public static bool IsFinal(EventStatus status) => status is EventStatus.Closed or EventStatus.Cancelled;
}
