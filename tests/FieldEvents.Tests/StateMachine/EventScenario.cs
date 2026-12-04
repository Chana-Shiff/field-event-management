using FieldEvents.Domain.Abstractions;
using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;

namespace FieldEvents.Tests.StateMachine;

internal sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = new(2026, 12, 4, 8, 0, 0, TimeSpan.Zero);

    public void Advance() => UtcNow = UtcNow.AddMinutes(1);
}

/// <summary>Builds events through the public domain methods only, so every state under test is reachable.</summary>
internal sealed class EventScenario
{
    public FakeClock Clock { get; } = new();
    public Actor Dispatcher { get; } = new(Guid.NewGuid(), UserRole.Dispatcher);
    public Actor Assignee { get; } = new(Guid.NewGuid(), UserRole.Technician);
    public Actor OtherTechnician { get; } = new(Guid.NewGuid(), UserRole.Technician);

    public NewEventData Data { get; } = new("sensor-01:A-1001", "sensor-01", "Pump failure", "Pressure drop",
        "Site 4", EventPriority.Normal, new DateTimeOffset(2026, 12, 4, 9, 45, 0, TimeSpan.FromHours(2)));

    public Event Create() => Event.CreateFromIngestion(Data, Clock);

    public Event In(EventStatus status)
    {
        var e = Create();
        switch (status)
        {
            case EventStatus.New:
                break;
            case EventStatus.Assigned:
                Assign(e);
                break;
            case EventStatus.InProgress:
                Assign(e);
                e.Apply(EventTrigger.Start, Assignee, Clock);
                break;
            case EventStatus.OnHold:
                Assign(e);
                e.Apply(EventTrigger.Start, Assignee, Clock);
                e.Apply(EventTrigger.Hold, Assignee, Clock);
                break;
            case EventStatus.Closed:
                e.Apply(EventTrigger.Close, Dispatcher, Clock);
                break;
            case EventStatus.Cancelled:
                e.Apply(EventTrigger.Cancel, Dispatcher, Clock);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status));
        }

        return e;
    }

    public Actor ActorFor(UserRole role) => role == UserRole.Dispatcher ? Dispatcher : Assignee;

    /// <summary>A valid target for the trigger: someone new for Reassign, none for non-assignment triggers.</summary>
    public Guid? TargetFor(EventTrigger trigger) => trigger switch
    {
        EventTrigger.Assign or EventTrigger.ApproveClaim => Assignee.UserId,
        EventTrigger.Reassign => OtherTechnician.UserId,
        _ => null
    };

    private void Assign(Event e) => e.Apply(EventTrigger.Assign, Dispatcher, Clock, Assignee.UserId);
}
