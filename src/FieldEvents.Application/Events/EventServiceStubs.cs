using FieldEvents.Contracts;
using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;

namespace FieldEvents.Application.Events;

// Skeleton implementations. The Api maps NotImplementedException to HTTP 501.

public sealed class EventIngestionService : IEventIngestionService
{
    public Task<IngestionResult> IngestAsync(IncomingEventDto incoming, CancellationToken ct) =>
        throw new NotImplementedException("Step 5: ingestion flow.");
}

public sealed class EventQueryService : IEventQueryService
{
    public Task<IReadOnlyList<EventSummaryDto>> ListAsync(Actor actor, CancellationToken ct) =>
        throw new NotImplementedException("Step 6a: dispatcher screen.");

    public Task<EventDetailsDto> GetAsync(Guid eventId, Actor actor, CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");

    public Task<IReadOnlyList<HistoryEntryDto>> GetHistoryAsync(Guid eventId, Actor actor, CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");

    public Task<IReadOnlyList<AvailableEventDto>> ListAvailableAsync(CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");

    public Task<IReadOnlyList<TechnicianStatusDto>> ListTechniciansAsync(CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");
}

public sealed class EventWorkflowService : IEventWorkflowService
{
    public Task ApplyAsync(Guid eventId, EventTrigger trigger, Actor actor, Guid? technicianId, string? note, CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");

    public Task ChangePriorityAsync(Guid eventId, EventPriority priority, Actor actor, CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");

    public Task AddCommentAsync(Guid eventId, string text, Actor actor, CancellationToken ct) =>
        throw new NotImplementedException("Skeleton.");
}

public sealed class ClaimRequestService : IClaimRequestService
{
    public Task<Guid> RequestAsync(Guid eventId, Actor technician, CancellationToken ct) =>
        throw new NotImplementedException("Skeleton: ClaimRequest.");

    public Task ApproveAsync(Guid claimRequestId, Actor dispatcher, CancellationToken ct) =>
        throw new NotImplementedException("Skeleton: ClaimRequest.");

    public Task RejectAsync(Guid claimRequestId, Actor dispatcher, CancellationToken ct) =>
        throw new NotImplementedException("Skeleton: ClaimRequest.");
}
