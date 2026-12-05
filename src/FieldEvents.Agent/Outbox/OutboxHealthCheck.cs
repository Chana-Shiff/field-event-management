using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace FieldEvents.Agent.Outbox;

/// <summary>Unhealthy while delivery is stopped; degraded when the queue grows past the threshold.</summary>
public sealed class OutboxHealthCheck(IOutboxStore store, OutboxProcessor processor, IOptions<OutboxOptions> options)
    : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var counts = await store.GetCountsAsync(cancellationToken);
        var data = new Dictionary<string, object>
        {
            ["pending"] = counts.Pending,
            ["deadLetter"] = counts.DeadLetter
        };

        if (processor.PauseReason is { } reason)
        {
            return HealthCheckResult.Unhealthy($"Delivery is stopped: {reason}.", data: data);
        }

        return counts.Pending > options.Value.PendingWarningThreshold
            ? HealthCheckResult.Degraded("The Outbox is growing.", data: data)
            : HealthCheckResult.Healthy(data: data);
    }
}
