using FieldEvents.Contracts;
using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;

namespace FieldEvents.Application.Events;

public sealed record IngestionResult(Guid EventId, bool IsDuplicate);

public interface IEventIngestionService
{
    /// <summary>Dedup by IngestionKey; save event and first history row in one transaction; notify after commit.</summary>
    Task<IngestionResult> IngestAsync(IncomingEventDto incoming, CancellationToken ct);
}

public interface IEventQueryService
{
    /// <summary>A dispatcher sees everything; a technician only events assigned to them.</summary>
    Task<IReadOnlyList<EventSummaryDto>> ListAsync(Actor actor, CancellationToken ct);
    Task<EventDetailsDto> GetAsync(Guid eventId, Actor actor, CancellationToken ct);
    Task<IReadOnlyList<HistoryEntryDto>> GetHistoryAsync(Guid eventId, Actor actor, CancellationToken ct);
    Task<IReadOnlyList<AvailableEventDto>> ListAvailableAsync(CancellationToken ct);
    Task<IReadOnlyList<TechnicianStatusDto>> ListTechniciansAsync(CancellationToken ct);
}

public interface IEventWorkflowService
{
    Task ApplyAsync(Guid eventId, EventTrigger trigger, Actor actor, Guid? technicianId, string? note, CancellationToken ct);
    Task ChangePriorityAsync(Guid eventId, EventPriority priority, Actor actor, CancellationToken ct);
    Task AddCommentAsync(Guid eventId, string text, Actor actor, CancellationToken ct);
}

public interface IClaimRequestService
{
    Task<Guid> RequestAsync(Guid eventId, Actor technician, CancellationToken ct);
    Task ApproveAsync(Guid claimRequestId, Actor dispatcher, CancellationToken ct);
    Task RejectAsync(Guid claimRequestId, Actor dispatcher, CancellationToken ct);
}
