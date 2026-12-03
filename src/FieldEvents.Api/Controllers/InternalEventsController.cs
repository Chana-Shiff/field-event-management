using FieldEvents.Api.Auth;
using FieldEvents.Application.Events;
using FieldEvents.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldEvents.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.AgentOnly)]
public sealed class InternalEventsController(IEventIngestionService ingestion) : ControllerBase
{
    /// <summary>201 created, 200 duplicate (ADR-03). The Agent relies on these codes.</summary>
    [HttpPost(AgentApi.EventsPath)]
    public async Task<ActionResult<IngestEventResponse>> Ingest(IncomingEventDto incoming, CancellationToken ct)
    {
        var result = await ingestion.IngestAsync(incoming, ct);
        var body = new IngestEventResponse(result.EventId);
        return result.IsDuplicate ? Ok(body) : Created($"/api/events/{result.EventId}", body);
    }
}
