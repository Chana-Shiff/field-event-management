using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;

namespace FieldEvents.Tests.StateMachine;

public class TransitionTests
{
    /// <summary>
    /// Written out independently of the production table (architecture document, 4.3),
    /// so an accidental change to <see cref="EventTransitions"/> fails here.
    /// </summary>
    private static readonly (EventStatus From, EventTrigger Trigger, EventStatus To, UserRole Role)[] Specification =
    [
        (EventStatus.New, EventTrigger.Assign, EventStatus.Assigned, UserRole.Dispatcher),
        (EventStatus.New, EventTrigger.ApproveClaim, EventStatus.Assigned, UserRole.Dispatcher),
        (EventStatus.Assigned, EventTrigger.Reassign, EventStatus.Assigned, UserRole.Dispatcher),
        (EventStatus.InProgress, EventTrigger.Reassign, EventStatus.Assigned, UserRole.Dispatcher),
        (EventStatus.OnHold, EventTrigger.Reassign, EventStatus.Assigned, UserRole.Dispatcher),
        (EventStatus.Assigned, EventTrigger.Start, EventStatus.InProgress, UserRole.Technician),
        (EventStatus.InProgress, EventTrigger.Hold, EventStatus.OnHold, UserRole.Technician),
        (EventStatus.OnHold, EventTrigger.Resume, EventStatus.InProgress, UserRole.Technician),
        (EventStatus.InProgress, EventTrigger.Complete, EventStatus.Closed, UserRole.Technician),
        (EventStatus.New, EventTrigger.Close, EventStatus.Closed, UserRole.Dispatcher),
        (EventStatus.Assigned, EventTrigger.Close, EventStatus.Closed, UserRole.Dispatcher),
        (EventStatus.InProgress, EventTrigger.Close, EventStatus.Closed, UserRole.Dispatcher),
        (EventStatus.OnHold, EventTrigger.Close, EventStatus.Closed, UserRole.Dispatcher),
        (EventStatus.New, EventTrigger.Cancel, EventStatus.Cancelled, UserRole.Dispatcher),
        (EventStatus.Assigned, EventTrigger.Cancel, EventStatus.Cancelled, UserRole.Dispatcher),
        (EventStatus.InProgress, EventTrigger.Cancel, EventStatus.Cancelled, UserRole.Dispatcher),
        (EventStatus.OnHold, EventTrigger.Cancel, EventStatus.Cancelled, UserRole.Dispatcher)
    ];

    public static TheoryData<EventStatus, EventTrigger, EventStatus, UserRole> LegalTransitions()
    {
        var data = new TheoryData<EventStatus, EventTrigger, EventStatus, UserRole>();
        foreach (var t in Specification)
        {
            data.Add(t.From, t.Trigger, t.To, t.Role);
        }

        return data;
    }

    public static TheoryData<EventStatus, EventTrigger> IllegalPairs()
    {
        var data = new TheoryData<EventStatus, EventTrigger>();
        foreach (var status in Enum.GetValues<EventStatus>())
        {
            foreach (var trigger in Enum.GetValues<EventTrigger>())
            {
                if (!Specification.Any(t => t.From == status && t.Trigger == trigger))
                {
                    data.Add(status, trigger);
                }
            }
        }

        return data;
    }

    [Fact]
    public void Table_matches_the_specification_exactly()
    {
        var actual = EventTransitions.Rules.Select(r => (r.From, r.Trigger, r.To, Role: r.AllowedRole));

        Assert.Equal(Specification.Order().ToList(), actual.Order().ToList());
    }

    [Fact]
    public void Only_assignment_triggers_require_a_target_technician()
    {
        Assert.All(EventTransitions.Rules, r => Assert.Equal(
            r.Trigger is EventTrigger.Assign or EventTrigger.ApproveClaim or EventTrigger.Reassign,
            r.RequiresAssignee));
    }

    [Theory]
    [MemberData(nameof(LegalTransitions))]
    public void Legal_transition_changes_status_and_records_history(
        EventStatus from, EventTrigger trigger, EventStatus to, UserRole role)
    {
        var scenario = new EventScenario();
        var e = scenario.In(from);
        var recordsBefore = e.History.Count;
        var actor = scenario.ActorFor(role);
        scenario.Clock.Advance();

        e.Apply(trigger, actor, scenario.Clock, scenario.TargetFor(trigger));

        Assert.Equal(to, e.Status);
        Assert.Equal(scenario.Clock.UtcNow, e.UpdatedAt);
        Assert.Equal(recordsBefore + 1, e.History.Count);
        var record = e.History.Last();
        Assert.Equal(e.Id, record.EventId);
        Assert.Equal(from, record.FromStatus);
        Assert.Equal(to, record.ToStatus);
        Assert.Equal(trigger, record.Trigger);
        Assert.Equal(actor.UserId, record.ActorUserId);
        Assert.Equal(scenario.Clock.UtcNow, record.OccurredAt);
    }

    [Theory]
    [MemberData(nameof(IllegalPairs))]
    public void Every_other_pair_is_blocked_for_any_actor(EventStatus from, EventTrigger trigger)
    {
        var scenario = new EventScenario();
        var e = scenario.In(from);
        var before = Snapshot(e);

        foreach (var actor in new[] { scenario.Dispatcher, scenario.Assignee, Actor.System })
        {
            var error = Assert.Throws<InvalidTransitionException>(
                () => e.Apply(trigger, actor, scenario.Clock, scenario.TargetFor(trigger)));

            Assert.Equal(from, error.From);
            Assert.Equal(trigger, error.Trigger);
        }

        Assert.Equal(before, Snapshot(e));
    }

    [Theory]
    [InlineData(EventStatus.Closed)]
    [InlineData(EventStatus.Cancelled)]
    public void Final_states_have_no_outgoing_transition(EventStatus status)
    {
        Assert.True(EventTransitions.IsFinal(status));
        Assert.DoesNotContain(EventTransitions.Rules, r => r.From == status);
    }

    public static TheoryData<EventStatus, EventTrigger, UserRole> LegalTriggers()
    {
        var data = new TheoryData<EventStatus, EventTrigger, UserRole>();
        foreach (var t in Specification)
        {
            data.Add(t.From, t.Trigger, t.Role);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(LegalTriggers))]
    public void Wrong_role_or_no_user_is_forbidden(EventStatus from, EventTrigger trigger, UserRole role)
    {
        var scenario = new EventScenario();
        var e = scenario.In(from);
        var before = Snapshot(e);
        var wrongRole = role == UserRole.Dispatcher ? scenario.Assignee : scenario.Dispatcher;
        var roleWithoutUser = new Actor(null, role);

        foreach (var actor in new[] { wrongRole, roleWithoutUser, Actor.System })
        {
            Assert.Throws<ForbiddenTransitionException>(
                () => e.Apply(trigger, actor, scenario.Clock, scenario.TargetFor(trigger)));
        }

        Assert.Equal(before, Snapshot(e));
    }

    [Theory]
    [InlineData(EventStatus.Assigned, EventTrigger.Start)]
    [InlineData(EventStatus.InProgress, EventTrigger.Hold)]
    [InlineData(EventStatus.OnHold, EventTrigger.Resume)]
    [InlineData(EventStatus.InProgress, EventTrigger.Complete)]
    public void Technician_who_is_not_assigned_is_forbidden(EventStatus from, EventTrigger trigger)
    {
        var scenario = new EventScenario();
        var e = scenario.In(from);
        var before = Snapshot(e);

        Assert.Throws<ForbiddenTransitionException>(
            () => e.Apply(trigger, scenario.OtherTechnician, scenario.Clock));

        Assert.Equal(before, Snapshot(e));
    }

    [Theory]
    [InlineData(EventTrigger.Assign)]
    [InlineData(EventTrigger.ApproveClaim)]
    public void Assignment_sets_the_technician(EventTrigger trigger)
    {
        var scenario = new EventScenario();
        var e = scenario.Create();

        e.Apply(trigger, scenario.Dispatcher, scenario.Clock, scenario.Assignee.UserId);

        Assert.Equal(scenario.Assignee.UserId, e.AssignedTechnicianId);
    }

    [Theory]
    [InlineData(EventStatus.Assigned)]
    [InlineData(EventStatus.InProgress)]
    [InlineData(EventStatus.OnHold)]
    public void Reassign_moves_the_event_and_notes_both_technicians(EventStatus from)
    {
        var scenario = new EventScenario();
        var e = scenario.In(from);

        e.Apply(EventTrigger.Reassign, scenario.Dispatcher, scenario.Clock, scenario.OtherTechnician.UserId,
            "  Shift ended  ");

        Assert.Equal(EventStatus.Assigned, e.Status);
        Assert.Equal(scenario.OtherTechnician.UserId, e.AssignedTechnicianId);
        Assert.Equal(
            $"Technician {scenario.Assignee.UserId} → {scenario.OtherTechnician.UserId}. Shift ended",
            e.History.Last().Note);
    }

    [Fact]
    public void After_reassign_only_the_new_technician_may_start()
    {
        var scenario = new EventScenario();
        var e = scenario.In(EventStatus.InProgress);
        e.Apply(EventTrigger.Reassign, scenario.Dispatcher, scenario.Clock, scenario.OtherTechnician.UserId);

        Assert.Throws<ForbiddenTransitionException>(
            () => e.Apply(EventTrigger.Start, scenario.Assignee, scenario.Clock));
        e.Apply(EventTrigger.Start, scenario.OtherTechnician, scenario.Clock);

        Assert.Equal(EventStatus.InProgress, e.Status);
    }

    [Fact]
    public void Reassign_to_the_current_technician_is_rejected()
    {
        var scenario = new EventScenario();
        var e = scenario.In(EventStatus.InProgress);
        var before = Snapshot(e);

        Assert.Throws<DomainValidationException>(
            () => e.Apply(EventTrigger.Reassign, scenario.Dispatcher, scenario.Clock, scenario.Assignee.UserId));

        Assert.Equal(before, Snapshot(e));
    }

    [Theory]
    [InlineData(EventStatus.New, EventTrigger.Assign)]
    [InlineData(EventStatus.New, EventTrigger.ApproveClaim)]
    [InlineData(EventStatus.Assigned, EventTrigger.Reassign)]
    public void Assignment_without_a_technician_is_rejected(EventStatus from, EventTrigger trigger)
    {
        var scenario = new EventScenario();
        var e = scenario.In(from);
        var before = Snapshot(e);

        foreach (var target in new Guid?[] { null, Guid.Empty })
        {
            Assert.Throws<DomainValidationException>(
                () => e.Apply(trigger, scenario.Dispatcher, scenario.Clock, target));
        }

        Assert.Equal(before, Snapshot(e));
    }

    [Fact]
    public void Other_triggers_reject_a_technician_argument()
    {
        var scenario = new EventScenario();
        var e = scenario.In(EventStatus.Assigned);
        var before = Snapshot(e);

        Assert.Throws<DomainValidationException>(
            () => e.Apply(EventTrigger.Close, scenario.Dispatcher, scenario.Clock, scenario.OtherTechnician.UserId));

        Assert.Equal(before, Snapshot(e));
    }

    [Theory]
    [InlineData(EventTrigger.Close)]
    [InlineData(EventTrigger.Cancel)]
    public void Ending_an_event_keeps_the_assigned_technician(EventTrigger trigger)
    {
        var scenario = new EventScenario();
        var e = scenario.In(EventStatus.InProgress);

        e.Apply(trigger, scenario.Dispatcher, scenario.Clock);

        Assert.Equal(scenario.Assignee.UserId, e.AssignedTechnicianId);
    }

    private static (EventStatus, EventPriority, Guid?, DateTimeOffset, int) Snapshot(Event e) =>
        (e.Status, e.Priority, e.AssignedTechnicianId, e.UpdatedAt, e.History.Count);
}
