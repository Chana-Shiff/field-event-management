using System.Net;
using FieldEvents.Contracts;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace FieldEvents.Agent.Server;

public sealed class ServerOptions
{
    public const string SectionName = "Server";

    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

public enum DeliveryOutcome
{
    /// <summary>201 or 200: the server has the event.</summary>
    Delivered,
    /// <summary>400 or 422: the message itself is broken.</summary>
    Rejected,
    /// <summary>408, 429, 5xx or no answer.</summary>
    TransientFailure,
    /// <summary>401, 403 or any unexpected answer.</summary>
    ConfigurationFault,
    /// <summary>The circuit breaker is open, so nothing was sent.</summary>
    NotAttempted
}

public sealed record DeliveryResult(DeliveryOutcome Outcome, string Detail);

public interface IServerClient
{
    Task<DeliveryResult> SendAsync(IncomingEventDto incoming, CancellationToken ct);
}

public sealed class ServerClient(IHttpClientFactory clients) : IServerClient
{
    public const string HttpClientName = "server";

    /// <summary>The response codes are the contract between the Agent and the server (ADR-03).</summary>
    public static DeliveryOutcome Classify(HttpStatusCode status) => (int)status switch
    {
        200 or 201 => DeliveryOutcome.Delivered,
        400 or 422 => DeliveryOutcome.Rejected,
        408 or 429 or (>= 500 and <= 599) => DeliveryOutcome.TransientFailure,
        _ => DeliveryOutcome.ConfigurationFault
    };

    public async Task<DeliveryResult> SendAsync(IncomingEventDto incoming, CancellationToken ct)
    {
        try
        {
            var client = clients.CreateClient(HttpClientName);
            using var response = await client.PostAsJsonAsync(AgentApi.EventsPath, incoming, ct);
            return new DeliveryResult(Classify(response.StatusCode), $"HTTP {(int)response.StatusCode}");
        }
        catch (BrokenCircuitException)
        {
            return new DeliveryResult(DeliveryOutcome.NotAttempted, "circuit open");
        }
        catch (TimeoutRejectedException)
        {
            return new DeliveryResult(DeliveryOutcome.TransientFailure, "timeout");
        }
        catch (HttpRequestException ex)
        {
            return new DeliveryResult(DeliveryOutcome.TransientFailure, $"no answer: {ex.Message}");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new DeliveryResult(DeliveryOutcome.TransientFailure, "timeout");
        }
    }
}
