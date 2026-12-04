namespace FieldEvents.Domain.Events;

/// <summary>The (status, trigger) pair is not in the transition table.</summary>
public sealed class InvalidTransitionException(EventStatus from, EventTrigger trigger)
    : Exception($"Trigger '{trigger}' is not allowed from status '{from}'.")
{
    public EventStatus From { get; } = from;
    public EventTrigger Trigger { get; } = trigger;
}

/// <summary>The transition exists, but this actor may not perform it.</summary>
public sealed class ForbiddenTransitionException(string reason) : Exception(reason);

/// <summary>The input of a domain operation is missing or not acceptable.</summary>
public sealed class DomainValidationException(string reason) : Exception(reason);
