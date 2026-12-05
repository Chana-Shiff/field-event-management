using FieldEvents.Agent.Adapters;

namespace FieldEvents.Agent.Pipeline;

public static class HttpIngestionEndpoint
{
    private const long MaxBodyBytes = 64 * 1024;

    public static IEndpointRouteBuilder MapHttpIngestion(this IEndpointRouteBuilder routes)
    {
        routes.MapPost("/sources/{sourceId}/events", HandleAsync);
        return routes;
    }

    private static async Task<IResult> HandleAsync(
        string sourceId, HttpRequest request, IIngestionPipeline pipeline, CancellationToken ct)
    {
        // Messages are small; reject anything large, or of unknown length, before buffering it.
        if (request.ContentLength is null)
        {
            return Results.StatusCode(StatusCodes.Status411LengthRequired);
        }

        if (request.ContentLength > MaxBodyBytes)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        using var buffer = new MemoryStream();
        await request.Body.CopyToAsync(buffer, ct);
        var headers = request.Headers.ToDictionary(
            h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase);

        try
        {
            var outcome = await pipeline.ProcessAsync(
                HttpWebhookAdapter.Type, sourceId, new SourceMessage(headers, buffer.ToArray()), ct);
            return outcome.Status switch
            {
                // 202: stored durably, not yet delivered.
                IngestionStatus.Accepted => Results.Accepted(),
                IngestionStatus.Unauthorized => Results.Unauthorized(),
                IngestionStatus.Invalid => Results.BadRequest(new { errors = outcome.Errors }),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
            };
        }
        catch (NotImplementedException)
        {
            return Results.Problem("Not implemented yet (skeleton).", statusCode: StatusCodes.Status501NotImplemented);
        }
    }
}
