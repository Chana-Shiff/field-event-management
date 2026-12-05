using FieldEvents.Application.Notifications;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace FieldEvents.Infrastructure.Notifications;

/// <summary>Generic over the hub type, so Infrastructure does not reference Api.</summary>
public sealed class SignalRRealtimeNotifier<THub>(IHubContext<THub> hub, ILogger<SignalRRealtimeNotifier<THub>> logger)
    : IRealtimeNotifier
    where THub : Hub
{
    public async Task SendToGroupAsync(string group, NotificationMessage message, CancellationToken ct)
    {
        await hub.Clients.Group(group).SendAsync("notification", message, ct);
        logger.LogInformation("Realtime {Type} for event {EventId} sent to group {Group}.",
            message.Type, message.EventId, group);
    }
}
