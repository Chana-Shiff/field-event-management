using FieldEvents.Api.Auth;
using FieldEvents.Application.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FieldEvents.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.DispatcherOnly)]
[Route("api/technicians")]
public sealed class TechniciansController(IEventQueryService queries) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TechnicianStatusDto>> List(CancellationToken ct) => queries.ListTechniciansAsync(ct);
}
