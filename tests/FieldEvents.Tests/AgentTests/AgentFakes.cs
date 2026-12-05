using FieldEvents.Agent.Outbox;
using FieldEvents.Agent.Server;
using FieldEvents.Agent.Sources;
using FieldEvents.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace FieldEvents.Tests.AgentTests;

internal sealed class ManualTime : TimeProvider
{
    public DateTimeOffset Now { get; private set; } = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;

    public void Advance(TimeSpan by) => Now += by;
}

internal sealed class FakeSecrets(string? secret) : ISecretResolver
{
    public string? Resolve(string secretRef) => secret;
}

/// <summary>A real SQLite file in a temporary folder: the store is tested as it runs.</summary>
internal sealed class TempOutbox : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "fieldevents-" + Guid.NewGuid().ToString("N"));

    public TempOutbox() => Store = Open();

    public SqliteOutboxStore Store { get; }

    public OutboxOptions Options => new() { Path = Path.Combine(_folder, "outbox.db") };

    public SqliteOutboxStore Open() => new(Microsoft.Extensions.Options.Options.Create(Options));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}

/// <summary>Answers with the queued outcomes in order, and records what was sent.</summary>
internal sealed class ScriptedServer : IServerClient
{
    public Queue<DeliveryOutcome> Answers { get; } = new();
    public List<string> Sent { get; } = [];

    public Task<DeliveryResult> SendAsync(IncomingEventDto incoming, CancellationToken ct)
    {
        Sent.Add(incoming.IngestionKey);
        var outcome = Answers.Dequeue();
        return Task.FromResult(new DeliveryResult(outcome, outcome.ToString()));
    }
}
