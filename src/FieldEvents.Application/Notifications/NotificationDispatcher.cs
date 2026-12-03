using FieldEvents.Application.Abstractions;
using FieldEvents.Domain.Users;

namespace FieldEvents.Application.Notifications;

/// <summary>
/// Routing rule of ADR-06: SignalR is always sent (an empty group is a no-op);
/// Web Push is sent only to a user without an active connection.
/// </summary>
public sealed class NotificationDispatcher(
    IRealtimeNotifier realtime,
    IPushNotifier push,
    IPresenceTracker presence,
    IUserRepository users) : INotificationDispatcher
{
    public async Task DispatchAsync(NotificationRecipients recipients, NotificationMessage message, CancellationToken ct)
    {
        var pushCandidates = new HashSet<Guid>(recipients.UserIds);

        if (recipients.IncludeDispatchers)
        {
            await realtime.SendToGroupAsync(NotificationGroups.Dispatchers, message, ct);
            var dispatchers = await users.ListByRoleAsync(UserRole.Dispatcher, ct);
            pushCandidates.UnionWith(dispatchers.Select(d => d.Id));
        }

        foreach (var userId in recipients.UserIds)
        {
            await realtime.SendToGroupAsync(NotificationGroups.User(userId), message, ct);
        }

        foreach (var userId in pushCandidates.Where(id => !presence.IsOnline(id)))
        {
            await push.SendToUserAsync(userId, message, ct);
        }
    }
}
