using FieldEvents.Application.Notifications;

namespace FieldEvents.Infrastructure.Notifications;

/// <summary>
/// userId to connection ids, so several tabs are supported. Fits a single server instance;
/// scale-out replaces this class with a Redis-backed one (ADR-06).
/// </summary>
public sealed class InMemoryPresenceTracker : IPresenceTracker
{
    private readonly Dictionary<Guid, HashSet<string>> _connections = [];
    private readonly object _gate = new();

    public bool Connected(Guid userId, string connectionId)
    {
        lock (_gate)
        {
            if (!_connections.TryGetValue(userId, out var set))
            {
                _connections[userId] = set = [];
            }

            set.Add(connectionId);
            return set.Count == 1;
        }
    }

    public bool Disconnected(Guid userId, string connectionId)
    {
        lock (_gate)
        {
            if (!_connections.TryGetValue(userId, out var set) || !set.Remove(connectionId) || set.Count > 0)
            {
                return false;
            }

            _connections.Remove(userId);
            return true;
        }
    }

    public bool IsOnline(Guid userId)
    {
        lock (_gate)
        {
            return _connections.ContainsKey(userId);
        }
    }
}
