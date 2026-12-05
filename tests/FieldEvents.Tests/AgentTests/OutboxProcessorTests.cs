using System.Text.Json;
using FieldEvents.Agent.Outbox;
using FieldEvents.Agent.Server;
using FieldEvents.Contracts;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FieldEvents.Tests.AgentTests;

public sealed class OutboxProcessorTests : IDisposable
{
    private readonly TempOutbox _outbox = new();
    private readonly ManualTime _time = new();
    private readonly ScriptedServer _server = new();
    private readonly OutboxProcessor _processor;

    public OutboxProcessorTests() => _processor = new OutboxProcessor(
        _outbox.Store, _server, _time, Options.Create(_outbox.Options), NullLogger<OutboxProcessor>.Instance);

    public void Dispose() => _outbox.Dispose();

    [Fact]
    public async Task A_delivered_message_leaves_the_queue()
    {
        await Add("a");

        await Run(DeliveryOutcome.Delivered);

        await AssertCounts(pending: 0, deadLetter: 0);
    }

    [Fact]
    public async Task A_rejected_message_goes_to_dead_letter_at_once()
    {
        await Add("a");

        await Run(DeliveryOutcome.Rejected);

        await AssertCounts(pending: 0, deadLetter: 1);
    }

    [Fact]
    public async Task A_transient_failure_is_retried_later()
    {
        await Add("a");

        await Run(DeliveryOutcome.TransientFailure);

        Assert.Empty(await Due());
        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(1, Assert.Single(await Due()).Attempts);
    }

    [Fact]
    public async Task A_transient_failure_past_the_maximum_age_goes_to_dead_letter()
    {
        await Add("a");
        _time.Advance(TimeSpan.FromDays(7));

        await Run(DeliveryOutcome.TransientFailure);

        await AssertCounts(pending: 0, deadLetter: 1);
    }

    [Fact]
    public async Task An_open_circuit_counts_no_attempt_and_ends_the_cycle()
    {
        await Add("a");
        await Add("b");

        await Run(DeliveryOutcome.NotAttempted);

        Assert.Single(_server.Sent);
        Assert.All(await Due(), m => Assert.Equal(0, m.Attempts));
    }

    [Fact]
    public async Task A_configuration_fault_stops_the_whole_queue()
    {
        await Add("a");
        await Add("b");

        await Run(DeliveryOutcome.ConfigurationFault);
        _time.Advance(TimeSpan.FromSeconds(59));
        await _processor.RunOnceAsync(CancellationToken.None);

        Assert.NotNull(_processor.PauseReason);
        Assert.Single(_server.Sent);
        await AssertCounts(pending: 2, deadLetter: 0);
    }

    [Fact]
    public async Task A_stopped_queue_never_moves_to_dead_letter_because_of_age()
    {
        await Add("a");
        await Run(DeliveryOutcome.ConfigurationFault);
        _time.Advance(TimeSpan.FromDays(30));

        await Run(DeliveryOutcome.TransientFailure);

        Assert.NotNull(_processor.PauseReason);
        await AssertCounts(pending: 1, deadLetter: 0);
    }

    [Fact]
    public async Task The_probe_tries_another_message_and_delivery_resumes()
    {
        await Add("a");
        await Add("b");
        await Run(DeliveryOutcome.ConfigurationFault);
        _time.Advance(TimeSpan.FromMinutes(1));

        await Run(DeliveryOutcome.Delivered);

        // One message that draws an unexpected answer does not hold the queue.
        Assert.NotEqual(_server.Sent[0], _server.Sent[1]);
        Assert.Null(_processor.PauseReason);
        await AssertCounts(pending: 1, deadLetter: 0);
    }

    [Fact]
    public async Task Pending_messages_survive_a_restart()
    {
        await Add("a");

        var reopened = _outbox.Open();

        Assert.Equal("a", Assert.Single(await reopened.GetDueAsync(_time.Now, 10, CancellationToken.None)).IngestionKey);
    }

    [Theory]
    [InlineData(0, 0.0, 1)]
    [InlineData(0, 1.0, 2)]
    [InlineData(3, 1.0, 16)]
    [InlineData(500, 0.0, 30)]
    [InlineData(500, 1.0, 60)]
    public void The_retry_delay_doubles_with_jitter_up_to_a_cap(int attempts, double jitter, int expectedSeconds)
    {
        var delay = OutboxProcessor.RetryDelay(attempts, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(60), jitter);

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), delay);
    }

    private Task Add(string key)
    {
        var incoming = new IncomingEventDto(Guid.NewGuid(), key, "sensor-01", "x", null, null, "Normal", _time.Now);
        return _outbox.Store.AddAsync(
            new OutboxMessage
            {
                Id = incoming.Id,
                IngestionKey = key,
                PayloadJson = JsonSerializer.Serialize(incoming, JsonSerializerOptions.Web),
                Status = OutboxStatus.Pending,
                CreatedAt = _time.Now,
                NextAttemptAt = _time.Now
            },
            CancellationToken.None);
    }

    private async Task Run(DeliveryOutcome answer)
    {
        _server.Answers.Enqueue(answer);
        // The cycle stops after one answer in these scenarios, or there is only one message to send.
        await _processor.RunOnceAsync(CancellationToken.None);
    }

    private Task<IReadOnlyList<OutboxMessage>> Due() => _outbox.Store.GetDueAsync(_time.Now, 10, CancellationToken.None);

    private async Task AssertCounts(int pending, int deadLetter) =>
        Assert.Equal(new OutboxCounts(pending, deadLetter), await _outbox.Store.GetCountsAsync(CancellationToken.None));
}
