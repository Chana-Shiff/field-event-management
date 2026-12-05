using FieldEvents.Application.Abstractions;
using FieldEvents.Application.Common;
using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FieldEvents.Infrastructure.Persistence;

internal sealed class EventRepository(AppDbContext db) : IEventRepository
{
    public Task<Event?> GetAsync(Guid id, CancellationToken ct) =>
        db.Events.Include(e => e.History).FirstOrDefaultAsync(e => e.Id == id, ct);

    public Task<Event?> FindByIngestionKeyAsync(string ingestionKey, CancellationToken ct) =>
        db.Events.FirstOrDefaultAsync(e => e.IngestionKey == ingestionKey, ct);

    public async Task<IReadOnlyList<Event>> ListAsync(Guid? assignedTechnicianId, CancellationToken ct)
    {
        var query = db.Events.AsNoTracking();
        if (assignedTechnicianId is not null)
        {
            query = query.Where(e => e.AssignedTechnicianId == assignedTechnicianId);
        }

        // By the time the event happened (ADR-04): delivery order is not guaranteed.
        // No index serves this order; the whole list is returned, so add one together with paging.
        return await query.OrderByDescending(e => e.OccurredAt).ThenByDescending(e => e.ReceivedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Event>> ListByStatusAsync(EventStatus status, CancellationToken ct) =>
        await db.Events.AsNoTracking().Where(e => e.Status == status)
            .OrderByDescending(e => e.ReceivedAt).ToListAsync(ct);

    public void Add(Event @event) => db.Events.Add(@event);
}

internal sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<User?> FindByUserNameAsync(string userName, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.UserName == userName, ct);

    public async Task<IReadOnlyList<User>> ListByRoleAsync(UserRole role, CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.Role == role).ToListAsync(ct);
}

internal sealed class PushSubscriptionRepository(AppDbContext db) : IPushSubscriptionRepository
{
    public async Task<IReadOnlyList<PushSubscription>> ListForUserAsync(Guid userId, CancellationToken ct) =>
        await db.PushSubscriptions.Where(s => s.UserId == userId).ToListAsync(ct);

    public void Add(PushSubscription subscription) => db.PushSubscriptions.Add(subscription);

    public void Remove(PushSubscription subscription) => db.PushSubscriptions.Remove(subscription);
}

internal sealed class ClaimRequestRepository(AppDbContext db) : IClaimRequestRepository
{
    public Task<ClaimRequest?> GetAsync(Guid id, CancellationToken ct) =>
        db.ClaimRequests.FirstOrDefaultAsync(c => c.Id == id, ct);

    public void Add(ClaimRequest claimRequest) => db.ClaimRequests.Add(claimRequest);
}

internal sealed class UnitOfWork(AppDbContext db) : IUnitOfWork
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyConflictException(ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException
            { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            throw new DuplicateKeyException(ex);
        }
    }
}
