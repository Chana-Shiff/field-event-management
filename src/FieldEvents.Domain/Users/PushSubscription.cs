namespace FieldEvents.Domain.Users;

/// <summary>Web Push subscription of one browser/device (ADR-06). Delivery is not implemented in this submission.</summary>
public sealed class PushSubscription
{
    private PushSubscription() { }

    public PushSubscription(Guid id, Guid userId, string endpoint, string p256dh, string auth, string? userAgent, DateTimeOffset createdAt)
    {
        Id = id;
        UserId = userId;
        Endpoint = endpoint;
        P256dh = p256dh;
        Auth = auth;
        UserAgent = userAgent;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Endpoint { get; private set; } = string.Empty;
    public string P256dh { get; private set; } = string.Empty;
    public string Auth { get; private set; } = string.Empty;
    public string? UserAgent { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? LastSuccessAt { get; private set; }
}
