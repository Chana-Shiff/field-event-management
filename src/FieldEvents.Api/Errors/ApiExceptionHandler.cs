using FieldEvents.Application.Common;
using FieldEvents.Domain.Events;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FieldEvents.Api.Errors;

public sealed class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            NotImplementedException => (StatusCodes.Status501NotImplemented, "Not implemented yet (skeleton)."),
            NotFoundException => (StatusCodes.Status404NotFound, "Not found."),
            DomainValidationException => (StatusCodes.Status400BadRequest, "The request is not valid."),
            ForbiddenTransitionException => (StatusCodes.Status403Forbidden, "This user may not perform the action."),
            InvalidTransitionException => (StatusCodes.Status409Conflict, "The transition is not allowed."),
            ConcurrencyConflictException => (StatusCodes.Status409Conflict, "The event was changed. Reload and retry."),
            _ => (0, string.Empty)
        };

        if (status == 0)
        {
            return false;
        }

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Title = title }, ct);
        return true;
    }
}
