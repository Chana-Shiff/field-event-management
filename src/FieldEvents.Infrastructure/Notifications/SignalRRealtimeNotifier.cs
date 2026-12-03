using FieldEvents.Application.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace FieldEvents.Infrastructure.Notifications;

/// <summary>Generic over the hub type, so Infrastructure does not reference Api.</summary>
public sealed class SignalRRealtimeNotifier<THub>(IHubContext<THub> hub) : IRealtimeNotifier
    where THub : Hub
{
    public Task SendToGroupAsync(string group, NotificationMessage message, CancellationToken ct) =>
        hub.Clients.Group(group).SendAsync("notification", message, ct);
}
