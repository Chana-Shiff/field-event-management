using FieldEvents.Application.Abstractions;
using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;

namespace FieldEvents.Application.Events;

public sealed class EventQueryService(IEventRepository events) : IEventQueryService
{
    public async Task<IReadOnlyList<EventSummaryDto>> ListAsync(Actor actor, CancellationToken ct)
    {
        // Explicit on both branches: a null filter means "all events", so it must never be a fallback.
        Guid? technicianFilter = actor switch
        {
            { Role: UserRole.Dispatcher } => null,
            { Role: UserRole.Technician, UserId: { } id } => id,
            _ => throw new ForbiddenTransitionException("This user may not list events.")
        };

        var found = await events.ListAsync(technicianFilter, ct);
        return found.Select(e => e.ToSummaryDto()).ToList();
    }

    public Task<EventDetailsDto> GetAsync(Guid eventId, Actor actor, CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");

    public Task<IReadOnlyList<HistoryEntryDto>> GetHistoryAsync(Guid eventId, Actor actor, CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");

    public Task<IReadOnlyList<AvailableEventDto>> ListAvailableAsync(CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");

    public Task<IReadOnlyList<TechnicianStatusDto>> ListTechniciansAsync(CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");
}
