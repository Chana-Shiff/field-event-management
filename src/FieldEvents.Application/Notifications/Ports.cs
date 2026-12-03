namespace FieldEvents.Application.Notifications;

public interface IRealtimeNotifier
{
    Task SendToGroupAsync(string group, NotificationMessage message, CancellationToken ct);
}

public interface IPushNotifier
{
    Task SendToUserAsync(Guid userId, NotificationMessage message, CancellationToken ct);
}

public interface IPresenceTracker
{
    /// <returns>True if this is the user's first active connection.</returns>
    bool Connected(Guid userId, string connectionId);

    /// <returns>True if the user has no active connection left.</returns>
    bool Disconnected(Guid userId, string connectionId);

    bool IsOnline(Guid userId);
}

public interface INotificationDispatcher
{
    Task DispatchAsync(NotificationRecipients recipients, NotificationMessage message, CancellationToken ct);
}
