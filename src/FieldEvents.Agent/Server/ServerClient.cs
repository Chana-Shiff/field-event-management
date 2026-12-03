using FieldEvents.Contracts;

namespace FieldEvents.Agent.Server;

public sealed class ServerOptions
{
    public const string SectionName = "Server";

    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
}

public enum DeliveryOutcome
{
    Delivered,
    TransientFailure,
    PermanentFailure
}

public interface IServerClient
{
    Task<DeliveryOutcome> SendAsync(IncomingEventDto incoming, CancellationToken ct);
}

/// <summary>Skeleton: maps response codes to outcomes in step 5 (see open point C-5).</summary>
public sealed class ServerClient(IHttpClientFactory clients) : IServerClient
{
    public const string HttpClientName = "server";

    private readonly IHttpClientFactory _clients = clients;

    public Task<DeliveryOutcome> SendAsync(IncomingEventDto incoming, CancellationToken ct) =>
        throw new NotImplementedException("Step 5: delivery to the server.");
}
