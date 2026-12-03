namespace FieldEvents.Application.Notifications;

/// <summary>A hint that something changed. The database stays the source of truth.</summary>
public sealed record NotificationMessage(string Type, Guid? EventId, string Title, string Body, string Url);

public static class NotificationTypes
{
    public const string EventCreated = "eventCreated";
    public const string EventChanged = "eventChanged";
    public const string TechnicianPresenceChanged = "technicianPresenceChanged";
}

public static class NotificationGroups
{
    public const string Dispatchers = "dispatchers";

    public static string User(Guid userId) => $"user:{userId}";
}

public sealed record NotificationRecipients(IReadOnlyCollection<Guid> UserIds, bool IncludeDispatchers);
