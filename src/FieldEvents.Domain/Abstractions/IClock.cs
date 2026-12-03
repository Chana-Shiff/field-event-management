namespace FieldEvents.Domain.Abstractions;

/// <summary>
/// Time source. Lives in Domain because <c>Event.Apply</c> receives it and Domain has no references.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
