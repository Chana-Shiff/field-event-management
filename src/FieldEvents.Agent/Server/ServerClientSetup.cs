using FieldEvents.Contracts;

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

        services.AddHttpClient(ServerClient.HttpClientName, client =>
            {
                if (Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var baseUrl))
                {
                    client.BaseAddress = baseUrl;
                }

                if (!string.IsNullOrWhiteSpace(options.ApiKey))
                {
                    client.DefaultRequestHeaders.Add(AgentApi.ApiKeyHeader, options.ApiKey);
                }
            })
            .ConfigurePrimaryHttpMessageHandler(() =>
            {
                var handler = new HttpClientHandler();
                if (allowUntrusted)
                {
                    handler.ServerCertificateCustomValidationCallback =
                        HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
                }

                return handler;
            });

        services.AddSingleton<IServerClient, ServerClient>();
        return services;
    }
}
