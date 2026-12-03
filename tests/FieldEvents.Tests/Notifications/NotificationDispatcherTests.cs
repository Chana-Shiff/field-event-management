using FieldEvents.Application.Abstractions;
using FieldEvents.Application.Notifications;
using FieldEvents.Domain.Users;
using FieldEvents.Infrastructure.Notifications;

namespace FieldEvents.Tests.Notifications;

public class NotificationDispatcherTests
{
    private static readonly NotificationMessage Message = new(NotificationTypes.EventChanged, null, "t", "b", "/");

    private readonly Recorder _recorder = new();
    private readonly InMemoryPresenceTracker _presence = new();

    private NotificationDispatcher CreateDispatcher(params User[] users) =>
        new(_recorder, _recorder, _presence, new FakeUsers(users));

    [Fact]
    public async Task Offline_user_gets_realtime_and_push()
    {
        var userId = Guid.NewGuid();

        await CreateDispatcher().DispatchAsync(new([userId], false), Message, CancellationToken.None);

        Assert.Equal(NotificationGroups.User(userId), Assert.Single(_recorder.Groups));
        Assert.Equal(userId, Assert.Single(_recorder.Pushed));
    }

    [Fact]
    public async Task Online_user_gets_realtime_only()
    {
        var userId = Guid.NewGuid();
        _presence.Connected(userId, "tab-1");

        await CreateDispatcher().DispatchAsync(new([userId], false), Message, CancellationToken.None);

        Assert.Single(_recorder.Groups);
        Assert.Empty(_recorder.Pushed);
    }

    [Fact]
    public async Task Dispatchers_group_is_always_notified_and_only_offline_dispatchers_are_pushed()
    {
        var online = new User(Guid.NewGuid(), "d1", "D1", UserRole.Dispatcher);
        var offline = new User(Guid.NewGuid(), "d2", "D2", UserRole.Dispatcher);
        _presence.Connected(online.Id, "tab-1");

        await CreateDispatcher(online, offline).DispatchAsync(new([], true), Message, CancellationToken.None);

        Assert.Equal(NotificationGroups.Dispatchers, Assert.Single(_recorder.Groups));
        Assert.Equal(offline.Id, Assert.Single(_recorder.Pushed));
    }

    [Fact]
    public void User_stays_online_until_the_last_tab_closes()
    {
        var userId = Guid.NewGuid();

        Assert.True(_presence.Connected(userId, "tab-1"));
        Assert.False(_presence.Connected(userId, "tab-2"));
        Assert.False(_presence.Disconnected(userId, "tab-1"));
        Assert.True(_presence.IsOnline(userId));
        Assert.True(_presence.Disconnected(userId, "tab-2"));
        Assert.False(_presence.IsOnline(userId));
    }

    private sealed class Recorder : IRealtimeNotifier, IPushNotifier
    {
        public List<string> Groups { get; } = [];
        public List<Guid> Pushed { get; } = [];

        public Task SendToGroupAsync(string group, NotificationMessage message, CancellationToken ct)
        {
            Groups.Add(group);
            return Task.CompletedTask;
        }

        public Task SendToUserAsync(Guid userId, NotificationMessage message, CancellationToken ct)
        {
            Pushed.Add(userId);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUsers(IReadOnlyList<User> users) : IUserRepository
    {
        public Task<User?> FindByUserNameAsync(string userName, CancellationToken ct) =>
            Task.FromResult(users.FirstOrDefault(u => u.UserName == userName));

        public Task<IReadOnlyList<User>> ListByRoleAsync(UserRole role, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<User>>(users.Where(u => u.Role == role).ToList());
    }
}
