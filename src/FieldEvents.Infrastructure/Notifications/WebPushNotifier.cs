using FieldEvents.Application.Notifications;
using Microsoft.Extensions.Logging;

namespace FieldEvents.Infrastructure.Notifications;

/// <summary>
/// STUB (ADR-06): Web Push is designed but not implemented in this submission.
/// A full implementation would load the user's PushSubscriptions, send an encrypted payload
/// (title, body, url; RFC 8291) signed with VAPID, and delete subscriptions that return 404 or 410.
/// </summary>
public sealed class WebPushNotifier(ILogger<WebPushNotifier> logger) : IPushNotifier
{
    public Task SendToUserAsync(Guid userId, NotificationMessage message, CancellationToken ct)
    {
        logger.LogDebug("Web Push stub: nothing sent to user {UserId} ({Type}).", userId, message.Type);
        return Task.CompletedTask;
    }
}
