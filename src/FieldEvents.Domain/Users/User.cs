namespace FieldEvents.Domain.Users;

public sealed class User
{
    private User() { }

    public User(Guid id, string userName, string displayName, UserRole role)
    {
        Id = id;
        UserName = userName;
        DisplayName = displayName;
        Role = role;
    }

    public Guid Id { get; private set; }
    public string UserName { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public DateTimeOffset? LastSeenAt { get; private set; }

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;

    public void MarkSeen(DateTimeOffset at) => LastSeenAt = at;
}
