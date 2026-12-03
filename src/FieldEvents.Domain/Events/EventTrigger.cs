namespace FieldEvents.Domain.Events;

public enum EventTrigger
{
    /// <summary>History only: the first record (null to New).</summary>
    Created,
    Assign,
    ApproveClaim,
    Reassign,
    Start,
    Hold,
    Resume,
    Complete,
    Close,
    Cancel,
    /// <summary>History only: written by <c>ChangePriority</c>.</summary>
    PriorityChanged
}
