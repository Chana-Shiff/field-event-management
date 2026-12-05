using FieldEvents.Contracts;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace FieldEvents.Agent.Server;

public static class ServerClientSetup
{
    private const string AllowUntrustedKey = "Agent:AllowUntrustedServerCertificate";

    public static bool AllowsUntrustedCertificate(IConfiguration configuration, IHostEnvironment environment) =>
        environment.IsDevelopment() && configuration.GetValue<bool>(AllowUntrustedKey);

    public static IServiceCollection AddServerClient(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var options = configuration.GetSection(ServerOptions.SectionName).Get<ServerOptions>() ?? new ServerOptions();
        var allowUntrusted = AllowsUntrustedCertificate(configuration, environment);

        // Every channel is encrypted (ADR-10): refuse to start with anything but https.
        if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var baseUrl) || baseUrl.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("Server:BaseUrl must be an absolute https URL.");
        }

        services.AddHttpClient(ServerClient.HttpClientName, client =>
            {
                client.BaseAddress = baseUrl;
                if (!string.IsNullOrWhiteSpace(options.ApiKey))
                {
                    client.DefaultRequestHeaders.Add(AgentApi.ApiKeyHeader, options.ApiKey);
                }
            })
            .ConfigurePrimaryHttpMessageHandler(() =>
            {
                // A redirect is an unexpected answer. Following it could also hand the API key to another host.
                var handler = new HttpClientHandler { AllowAutoRedirect = false };
                if (allowUntrusted)
                {
                    handler.ServerCertificateCustomValidationCallback =
                        HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
                }

                return handler;
            })
            // No HTTP-level retry: the Outbox owns retries, durably. Two retry layers would multiply attempts.
            .AddResilienceHandler("server-delivery", pipeline =>
            {
                pipeline.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
                {
                    FailureRatio = 0.5,
                    // The default (100) would never trip at this message volume.
                    MinimumThroughput = 4,
                    SamplingDuration = TimeSpan.FromSeconds(30),
                    BreakDuration = TimeSpan.FromSeconds(15)
                });
                pipeline.AddTimeout(TimeSpan.FromSeconds(10));
            });

        services.AddSingleton<IServerClient, ServerClient>();
        return services;
    }
}
