using Microsoft.Extensions.Options;

namespace FieldEvents.Agent.Outbox;

/// <summary>The background loop. The rules live in <see cref="OutboxProcessor"/>, which is tested without it.</summary>
public sealed class OutboxDispatcher(
    OutboxProcessor processor, IOptions<OutboxOptions> options, ILogger<OutboxDispatcher> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.PollInterval);
        do
        {
            try
            {
                await processor.RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "The Outbox delivery cycle failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
