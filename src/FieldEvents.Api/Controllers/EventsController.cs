using FieldEvents.Api.Auth;
using FieldEvents.Application.Events;
using FieldEvents.Domain.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldEvents.Api.Controllers;

public sealed record AssignRequest(Guid TechnicianId);
public sealed record TransitionRequest(EventTrigger Trigger, string? Note);
public sealed record ChangePriorityRequest(EventPriority Priority);
public sealed record AddCommentRequest(string Text);

[ApiController]
[Authorize]
[Route("api/events")]
public sealed class EventsController(IEventQueryService queries, IEventWorkflowService workflow) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<EventSummaryDto>> List(CancellationToken ct) => queries.ListAsync(User.ToActor(), ct);

    [HttpGet("{id:guid}")]
    public Task<EventDetailsDto> Get(Guid id, CancellationToken ct) => queries.GetAsync(id, User.ToActor(), ct);

    [HttpGet("{id:guid}/history")]
    public Task<IReadOnlyList<HistoryEntryDto>> History(Guid id, CancellationToken ct) =>
        queries.GetHistoryAsync(id, User.ToActor(), ct);

    [HttpGet("available")]
    public Task<IReadOnlyList<AvailableEventDto>> Available(CancellationToken ct) => queries.ListAvailableAsync(ct);

    [Authorize(Policy = Policies.DispatcherOnly)]
    [HttpPost("{id:guid}/assign")]
    public Task Assign(Guid id, AssignRequest request, CancellationToken ct) =>
        workflow.ApplyAsync(id, EventTrigger.Assign, User.ToActor(), request.TechnicianId, null, ct);

    [Authorize(Policy = Policies.DispatcherOnly)]
    [HttpPost("{id:guid}/reassign")]
    public Task Reassign(Guid id, AssignRequest request, CancellationToken ct) =>
        workflow.ApplyAsync(id, EventTrigger.Reassign, User.ToActor(), request.TechnicianId, null, ct);

    /// <summary>Role and ownership per trigger are enforced by the Domain transition table.</summary>
    [HttpPost("{id:guid}/transitions")]
    public Task Transition(Guid id, TransitionRequest request, CancellationToken ct) =>
        workflow.ApplyAsync(id, request.Trigger, User.ToActor(), null, request.Note, ct);

    [Authorize(Policy = Policies.DispatcherOnly)]
    [HttpPut("{id:guid}/priority")]
    public Task ChangePriority(Guid id, ChangePriorityRequest request, CancellationToken ct) =>
        workflow.ChangePriorityAsync(id, request.Priority, User.ToActor(), ct);

    [Authorize(Policy = Policies.TechnicianOnly)]
    [HttpPost("{id:guid}/comments")]
    public Task AddComment(Guid id, AddCommentRequest request, CancellationToken ct) =>
        workflow.AddCommentAsync(id, request.Text, User.ToActor(), ct);
}
