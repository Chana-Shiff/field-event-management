using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;

namespace FieldEvents.Tests.StateMachine;

public class HistoryAndPriorityTests
{
    private readonly EventScenario _scenario = new();

    [Fact]
    public void Ingestion_creates_a_new_event_with_a_system_history_record()
    {
        var e = _scenario.Create();

        Assert.NotEqual(Guid.Empty, e.Id);
        Assert.Equal(EventStatus.New, e.Status);
        Assert.Null(e.AssignedTechnicianId);
        Assert.Equal(_scenario.Data.IngestionKey, e.IngestionKey);
        Assert.Equal(_scenario.Data.Title, e.Title);
        Assert.Equal(_scenario.Clock.UtcNow, e.ReceivedAt);
        Assert.Equal(_scenario.Clock.UtcNow, e.UpdatedAt);
        Assert.Equal(_scenario.Data.OccurredAt, e.OccurredAt);
        Assert.Equal(TimeSpan.Zero, e.OccurredAt.Offset);

        var record = Assert.Single(e.History);
        Assert.Null(record.FromStatus);
        Assert.Equal(EventStatus.New, record.ToStatus);
        Assert.Equal(EventTrigger.Created, record.Trigger);
        Assert.Null(record.ActorUserId);
        Assert.Equal(_scenario.Clock.UtcNow, record.OccurredAt);
    }

    [Theory]
    [InlineData("", "source", "title")]
    [InlineData("key", " ", "title")]
    [InlineData("key", "source", "")]
    public void Ingestion_requires_key_source_and_title(string key, string source, string title)
    {
        var data = _scenario.Data with { IngestionKey = key, SourceId = source, Title = title };

        Assert.Throws<DomainValidationException>(() => Event.CreateFromIngestion(data, _scenario.Clock));
    }

    [Fact]
    public void Full_lifecycle_is_recorded_in_order_with_time_and_user()
    {
        var e = _scenario.Create();
        var dispatcher = _scenario.Dispatcher;
        var technician = _scenario.Assignee;

        Step(e, EventTrigger.Assign, dispatcher, technician.UserId);
        Step(e, EventTrigger.Start, technician);
        Step(e, EventTrigger.Hold, technician);
        Step(e, EventTrigger.Resume, technician);
        Step(e, EventTrigger.Complete, technician);

        Assert.Equal(
            new[]
            {
                EventTrigger.Created, EventTrigger.Assign, EventTrigger.Start, EventTrigger.Hold,
                EventTrigger.Resume, EventTrigger.Complete
            }.ToList(),
            e.History.Select(h => h.Trigger).ToList());
        Assert.Equal(
            new[] { null, dispatcher.UserId, technician.UserId, technician.UserId, technician.UserId, technician.UserId }
                .ToList(),
            e.History.Select(h => h.ActorUserId).ToList());
        // Each record starts where the previous one ended, one minute apart.
        Assert.All(e.History.Zip(e.History.Skip(1)), pair =>
        {
            Assert.Equal(pair.First.ToStatus, pair.Second.FromStatus);
            Assert.Equal(pair.First.OccurredAt.AddMinutes(1), pair.Second.OccurredAt);
        });
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData(" Waiting for parts ", "Waiting for parts")]
    public void Note_is_trimmed_and_blank_is_stored_as_null(string? input, string? stored)
    {
        var e = _scenario.In(EventStatus.InProgress);

        e.Apply(EventTrigger.Hold, _scenario.Assignee, _scenario.Clock, note: input);

        Assert.Equal(stored, e.History.Last().Note);
    }

    [Fact]
    public void Longest_allowed_note_fits_the_column_even_on_reassign()
    {
        var e = _scenario.In(EventStatus.Assigned);

        e.Apply(EventTrigger.Reassign, _scenario.Dispatcher, _scenario.Clock, _scenario.OtherTechnician.UserId,
            new string('x', EventStatusHistory.MaxUserNoteLength));

        Assert.True(e.History.Last().Note!.Length <= EventStatusHistory.MaxNoteLength);
    }

    [Fact]
    public void Too_long_note_is_rejected_without_changing_the_event()
    {
        var e = _scenario.In(EventStatus.InProgress);
        var records = e.History.Count;

        Assert.Throws<DomainValidationException>(() => e.Apply(EventTrigger.Hold, _scenario.Assignee,
            _scenario.Clock, note: new string('x', EventStatusHistory.MaxUserNoteLength + 1)));

        Assert.Equal(EventStatus.InProgress, e.Status);
        Assert.Equal(records, e.History.Count);
    }

    [Theory]
    [InlineData(EventStatus.New)]
    [InlineData(EventStatus.Assigned)]
    [InlineData(EventStatus.InProgress)]
    [InlineData(EventStatus.OnHold)]
    public void Dispatcher_changes_priority_and_it_is_recorded(EventStatus status)
    {
        var e = _scenario.In(status);
        var records = e.History.Count;
        _scenario.Clock.Advance();

        e.ChangePriority(EventPriority.High, _scenario.Dispatcher, _scenario.Clock);

        Assert.Equal(EventPriority.High, e.Priority);
        Assert.Equal(status, e.Status);
        Assert.Equal(_scenario.Clock.UtcNow, e.UpdatedAt);
        Assert.Equal(records + 1, e.History.Count);
        var record = e.History.Last();
        Assert.Equal(status, record.FromStatus);
        Assert.Equal(status, record.ToStatus);
        Assert.Equal(EventTrigger.PriorityChanged, record.Trigger);
        Assert.Equal(_scenario.Dispatcher.UserId, record.ActorUserId);
        Assert.Equal(_scenario.Clock.UtcNow, record.OccurredAt);
        Assert.Equal("Normal → High", record.Note);
    }

    [Theory]
    [InlineData(EventStatus.Closed)]
    [InlineData(EventStatus.Cancelled)]
    public void Priority_is_frozen_in_final_states(EventStatus status)
    {
        var e = _scenario.In(status);
        var records = e.History.Count;

        Assert.Throws<InvalidTransitionException>(
            () => e.ChangePriority(EventPriority.High, _scenario.Dispatcher, _scenario.Clock));

        Assert.Equal(EventPriority.Normal, e.Priority);
        Assert.Equal(records, e.History.Count);
    }

    [Fact]
    public void Only_a_dispatcher_may_change_priority()
    {
        var e = _scenario.In(EventStatus.Assigned);
        var records = e.History.Count;

        foreach (var actor in new[] { _scenario.Assignee, Actor.System, new Actor(null, UserRole.Dispatcher) })
        {
            Assert.Throws<ForbiddenTransitionException>(
                () => e.ChangePriority(EventPriority.High, actor, _scenario.Clock));
        }

        Assert.Equal(EventPriority.Normal, e.Priority);
        Assert.Equal(records, e.History.Count);
    }

    [Fact]
    public void Same_priority_adds_no_history()
    {
        var e = _scenario.Create();

        e.ChangePriority(e.Priority, _scenario.Dispatcher, _scenario.Clock);

        Assert.Single(e.History);
    }

    [Fact]
    public void Unknown_priority_is_rejected()
    {
        var e = _scenario.Create();

        Assert.Throws<DomainValidationException>(
            () => e.ChangePriority((EventPriority)99, _scenario.Dispatcher, _scenario.Clock));

        Assert.Single(e.History);
    }

    private void Step(Event e, EventTrigger trigger, Actor actor, Guid? technicianId = null)
    {
        _scenario.Clock.Advance();
        e.Apply(trigger, actor, _scenario.Clock, technicianId);
    }
}
