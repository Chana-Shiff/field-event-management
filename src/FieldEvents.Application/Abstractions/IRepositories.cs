using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;

namespace FieldEvents.Application.Abstractions;

public interface IEventRepository
{
    Task<Event?> GetAsync(Guid id, CancellationToken ct);
    Task<Event?> FindByIngestionKeyAsync(string ingestionKey, CancellationToken ct);
    Task<IReadOnlyList<Event>> ListAsync(Guid? assignedTechnicianId, CancellationToken ct);
    Task<IReadOnlyList<Event>> ListByStatusAsync(EventStatus status, CancellationToken ct);
    void Add(Event @event);
}

public interface IUserRepository
{
    Task<User?> FindByUserNameAsync(string userName, CancellationToken ct);
    Task<IReadOnlyList<User>> ListByRoleAsync(UserRole role, CancellationToken ct);
}

public interface IPushSubscriptionRepository
{
    Task<IReadOnlyList<PushSubscription>> ListForUserAsync(Guid userId, CancellationToken ct);
    void Add(PushSubscription subscription);
    void Remove(PushSubscription subscription);
}

public interface IClaimRequestRepository
{
    Task<ClaimRequest?> GetAsync(Guid id, CancellationToken ct);
    void Add(ClaimRequest claimRequest);
}

public interface IUnitOfWork
{
    /// <exception cref="Common.ConcurrencyConflictException">A concurrent update won.</exception>
    /// <exception cref="Common.DuplicateKeyException">A unique index rejected the insert.</exception>
    Task SaveChangesAsync(CancellationToken ct);
}
