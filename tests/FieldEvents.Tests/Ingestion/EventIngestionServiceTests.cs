using FieldEvents.Application.Abstractions;
using FieldEvents.Application.Common;
using FieldEvents.Application.Events;
using FieldEvents.Application.Notifications;
using FieldEvents.Contracts;
using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;
using FieldEvents.Tests.StateMachine;
using Microsoft.Extensions.Logging.Abstractions;

namespace FieldEvents.Tests.Ingestion;

public class EventIngestionServiceTests
{
    private readonly Store _store = new();
    private readonly RecordingDispatcher _notifications;

    public EventIngestionServiceTests() => _notifications = new RecordingDispatcher(_store);

    private static IncomingEventDto Incoming(string key = "sensor-01:1", string title = "Pump failure",
        string? priority = "High") =>
        new(Guid.NewGuid(), key, "sensor-01", title, null, "Site 4", priority,
            new DateTimeOffset(2026, 12, 5, 8, 0, 0, TimeSpan.Zero));

    private Task<IngestionResult> Ingest(IncomingEventDto incoming) =>
        new EventIngestionService(_store, _store, _notifications, new FakeClock(),
                NullLogger<EventIngestionService>.Instance)
            .IngestAsync(incoming, CancellationToken.None);

    [Fact]
    public async Task A_new_event_is_saved_and_dispatchers_are_notified_after_the_commit()
    {
        var result = await Ingest(Incoming());

        Assert.False(result.IsDuplicate);
        Assert.Equal(result.EventId, Assert.Single(_store.Saved).Id);
        var sent = Assert.Single(_notifications.Sent);
        Assert.True(sent.Recipients.IncludeDispatchers);
        Assert.Equal(result.EventId, sent.Message.EventId);
        Assert.Equal(1, sent.SavedAtThatMoment);
    }

    [Fact]
    public async Task A_repeated_key_returns_the_existing_event_without_a_second_notification()
    {
        var first = await Ingest(Incoming());
        var second = await Ingest(Incoming());

        Assert.True(second.IsDuplicate);
        Assert.Equal(first.EventId, second.EventId);
        Assert.Single(_store.Saved);
        Assert.Single(_notifications.Sent);
    }

    [Fact]
    public async Task Losing_a_race_on_the_unique_index_is_reported_as_a_duplicate()
    {
        var competitor = Event.CreateFromIngestion(
            new NewEventData("sensor-01:1", "sensor-01", "x", null, null, EventPriority.Low, DateTimeOffset.UnixEpoch),
            new FakeClock());
        _store.OnSave = _ =>
        {
            _store.Saved.Add(competitor);
            throw new DuplicateKeyException(new Exception());
        };

        var result = await Ingest(Incoming());

        Assert.True(result.IsDuplicate);
        Assert.Equal(competitor.Id, result.EventId);
        Assert.Empty(_notifications.Sent);
    }

    [Fact]
    public async Task Our_own_insert_retried_after_a_lost_acknowledgement_still_notifies()
    {
        _store.OnSave = pending =>
        {
            _store.Saved.Add(pending);
            throw new DuplicateKeyException(new Exception());
        };

        var result = await Ingest(Incoming());

        Assert.False(result.IsDuplicate);
        Assert.Single(_notifications.Sent);
    }

    [Fact]
    public async Task A_failed_notification_does_not_fail_the_ingestion()
    {
        _notifications.Fails = true;

        var result = await Ingest(Incoming());

        Assert.False(result.IsDuplicate);
        Assert.Single(_store.Saved);
    }

    [Fact]
    public async Task An_unknown_priority_is_refused()
    {
        await Assert.ThrowsAsync<DomainValidationException>(() => Ingest(Incoming(priority: "Urgent")));
        Assert.Empty(_store.Saved);
    }

    [Fact]
    public async Task A_field_longer_than_its_column_is_refused_rather_than_failing_in_the_database()
    {
        var title = new string('a', IngestionLimits.TitleMaxLength + 1);

        await Assert.ThrowsAsync<DomainValidationException>(() => Ingest(Incoming(title: title)));
    }

    [Fact]
    public void The_wire_priorities_match_the_domain()
    {
        Assert.Equal(Enum.GetNames<EventPriority>(), IngestionPriority.Names);
    }

    [Fact]
    public async Task The_event_list_is_filtered_by_the_role_of_the_caller()
    {
        var technicianId = Guid.NewGuid();
        var queries = new EventQueryService(_store);

        await queries.ListAsync(new Actor(Guid.NewGuid(), UserRole.Dispatcher), CancellationToken.None);
        Assert.Null(_store.LastListFilter);

        await queries.ListAsync(new Actor(technicianId, UserRole.Technician), CancellationToken.None);
        Assert.Equal(technicianId, _store.LastListFilter);

        // A caller without a user must never fall through to "all events".
        await Assert.ThrowsAsync<ForbiddenTransitionException>(
            () => queries.ListAsync(new Actor(null, UserRole.Technician), CancellationToken.None));
    }

    private sealed class Store : IEventRepository, IUnitOfWork
    {
        private Event? _pending;

        public List<Event> Saved { get; } = [];
        public Action<Event>? OnSave { get; set; }
        public Guid? LastListFilter { get; private set; }

        public Task<Event?> GetAsync(Guid id, CancellationToken ct) =>
            Task.FromResult(Saved.FirstOrDefault(e => e.Id == id));

        public Task<Event?> FindByIngestionKeyAsync(string ingestionKey, CancellationToken ct) =>
            Task.FromResult(Saved.FirstOrDefault(e => e.IngestionKey == ingestionKey));

        public Task<IReadOnlyList<Event>> ListAsync(Guid? assignedTechnicianId, CancellationToken ct)
        {
            LastListFilter = assignedTechnicianId;
            return Task.FromResult<IReadOnlyList<Event>>([]);
        }

        public Task<IReadOnlyList<Event>> ListByStatusAsync(EventStatus status, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Event>>([]);

        public void Add(Event @event) => _pending = @event;

        public Task SaveChangesAsync(CancellationToken ct)
        {
            OnSave?.Invoke(_pending!);
            Saved.Add(_pending!);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingDispatcher(Store store) : INotificationDispatcher
    {
        public List<(NotificationRecipients Recipients, NotificationMessage Message, int SavedAtThatMoment)> Sent { get; }
            = [];

        public bool Fails { get; set; }

        public Task DispatchAsync(NotificationRecipients recipients, NotificationMessage message, CancellationToken ct)
        {
            if (Fails)
            {
                throw new InvalidOperationException("hub unavailable");
            }

            Sent.Add((recipients, message, store.Saved.Count));
            return Task.CompletedTask;
        }
    }
}
