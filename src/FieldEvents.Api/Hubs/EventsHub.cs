using FieldEvents.Api.Auth;
using FieldEvents.Application.Notifications;
using FieldEvents.Domain.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FieldEvents.Api.Hubs;

/// <summary>Server to client only. Business actions go through REST, so authorization has one place.</summary>
[Authorize]
public sealed class EventsHub(IPresenceTracker presence) : Hub
{
    public const string Path = "/hubs/events";

    public override async Task OnConnectedAsync()
    {
        var actor = Context.User!.ToActor();
        var userId = actor.UserId!.Value;

        // Group membership is decided on the server, from claims only.
        await Groups.AddToGroupAsync(Context.ConnectionId, NotificationGroups.User(userId));
        if (actor.Role == UserRole.Dispatcher)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, NotificationGroups.Dispatchers);
        }

        presence.Connected(userId, Context.ConnectionId);
        // TODO (skeleton): broadcast technician presence changes to dispatchers and update LastSeenAt.
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        presence.Disconnected(Context.User!.ToActor().UserId!.Value, Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
