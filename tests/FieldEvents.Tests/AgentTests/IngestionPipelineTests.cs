using FieldEvents.Agent.Adapters;
using FieldEvents.Agent.Pipeline;
using FieldEvents.Agent.Sources;
using FieldEvents.Contracts;
using Microsoft.Extensions.Logging.Abstractions;

namespace FieldEvents.Tests.AgentTests;

public sealed class IngestionPipelineTests : IDisposable
{
    private readonly TempOutbox _outbox = new();

    public void Dispose() => _outbox.Dispose();

    [Fact]
    public async Task An_accepted_message_is_already_stored_when_the_call_returns()
    {
        var outcome = await Process(new StubAdapter(), "web-1");

        Assert.Equal(IngestionStatus.Accepted, outcome.Status);
        Assert.Equal(1, (await _outbox.Store.GetCountsAsync(CancellationToken.None)).Pending);
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("disabled")]
    [InlineData("files-1")] // registered for another protocol
    public async Task A_source_that_may_not_use_this_channel_is_unauthorized(string sourceId)
    {
        var outcome = await Process(new StubAdapter(), sourceId);

        Assert.Equal(IngestionStatus.Unauthorized, outcome.Status);
        Assert.Equal(0, (await _outbox.Store.GetCountsAsync(CancellationToken.None)).Pending);
    }

    [Fact]
    public async Task A_failing_adapter_is_contained_and_nothing_is_stored()
    {
        var outcome = await Process(new StubAdapter { Fails = true }, "web-1");

        Assert.Equal(IngestionStatus.Failed, outcome.Status);
        Assert.Equal(0, (await _outbox.Store.GetCountsAsync(CancellationToken.None)).Pending);
    }

    private Task<IngestionOutcome> Process(ISourceAdapter adapter, string sourceId)
    {
        var pipeline = new IngestionPipeline(
            new Registry(), [adapter], _outbox.Store, new ManualTime(), NullLogger<IngestionPipeline>.Instance);
        var message = new SourceMessage(new Dictionary<string, string>(), Array.Empty<byte>());
        return pipeline.ProcessAsync("HttpWebhook", sourceId, message, CancellationToken.None);
    }

    private sealed class Registry : ISourceRegistry
    {
        public SourceDefinition? FindActive(string sourceId) => sourceId switch
        {
            "web-1" => new SourceDefinition { SourceId = sourceId, AdapterType = "HttpWebhook", Active = true },
            "files-1" => new SourceDefinition { SourceId = sourceId, AdapterType = "FilePolling", Active = true },
            _ => null
        };
    }

    private sealed class StubAdapter : ISourceAdapter
    {
        public bool Fails { get; init; }

        public string AdapterType => "HttpWebhook";

        public Task<bool> AuthenticateAsync(SourceDefinition source, SourceMessage message, CancellationToken ct) =>
            Task.FromResult(true);

        public NormalizationResult Normalize(SourceDefinition source, SourceMessage message) => Fails
            ? throw new InvalidOperationException("adapter bug")
            : new NormalizationResult(
                new IncomingEventDto(Guid.NewGuid(), "web-1:1", source.SourceId, "x", null, null, "Normal",
                    DateTimeOffset.UnixEpoch),
                []);
    }
}
