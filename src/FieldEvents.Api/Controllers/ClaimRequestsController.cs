using FieldEvents.Api.Auth;
using FieldEvents.Application.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldEvents.Api.Controllers;

[ApiController]
public sealed class ClaimRequestsController(IClaimRequestService claims) : ControllerBase
{
    [Authorize(Policy = Policies.TechnicianOnly)]
    [HttpPost("api/events/{eventId:guid}/claim-requests")]
    public Task<Guid> Create(Guid eventId, CancellationToken ct) => claims.RequestAsync(eventId, User.ToActor(), ct);

    [Authorize(Policy = Policies.DispatcherOnly)]
    [HttpPost("api/claim-requests/{id:guid}/approve")]
    public Task Approve(Guid id, CancellationToken ct) => claims.ApproveAsync(id, User.ToActor(), ct);

    [Authorize(Policy = Policies.DispatcherOnly)]
    [HttpPost("api/claim-requests/{id:guid}/reject")]
    public Task Reject(Guid id, CancellationToken ct) => claims.RejectAsync(id, User.ToActor(), ct);
}
