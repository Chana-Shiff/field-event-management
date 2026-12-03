namespace FieldEvents.Domain.Users;

/// <summary>Who performs an operation. <c>System</c> (no user) is used for ingestion from the Agent.</summary>
public sealed record Actor(Guid? UserId, UserRole? Role)
{
    public static Actor System { get; } = new(null, null);
}
