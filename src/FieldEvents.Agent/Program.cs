using FieldEvents.Agent.Adapters;
using FieldEvents.Agent.Outbox;
using FieldEvents.Agent.Pipeline;
using FieldEvents.Agent.Server;
using FieldEvents.Agent.Sources;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Connecting a new source of an existing protocol is an entry in this file plus a secret.
builder.Configuration.AddJsonFile("sources.json", optional: false, reloadOnChange: true);

builder.Services.AddOptions<SourcesOptions>()
    .Bind(builder.Configuration)
    .Validate(SourcesOptions.HasValidIds, "sources.json: source ids must be unique, 1-64 characters, without ':'.")
    .ValidateOnStart();
builder.Services.Configure<OutboxOptions>(builder.Configuration.GetSection(OutboxOptions.SectionName));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ISourceRegistry, SourceRegistry>();
builder.Services.AddSingleton<ISecretResolver, ConfigurationSecretResolver>();

builder.Services.AddSingleton<ISourceAdapter, HttpWebhookAdapter>();
builder.Services.AddSingleton<ISourceAdapter, MqttAdapter>();
builder.Services.AddSingleton<ISourceAdapter, FilePollingAdapter>();

builder.Services.AddSingleton<IOutboxStore, SqliteOutboxStore>();
builder.Services.AddSingleton<IIngestionPipeline, IngestionPipeline>();
builder.Services.AddSingleton<OutboxProcessor>();
builder.Services.AddHostedService<OutboxDispatcher>();

builder.Services.AddServerClient(builder.Configuration, builder.Environment);
builder.Services.AddHealthChecks().AddCheck<OutboxHealthCheck>("outbox");

var app = builder.Build();

if (ServerClientSetup.AllowsUntrustedCertificate(app.Configuration, app.Environment))
{
    app.Logger.LogWarning("Server certificate validation is DISABLED (Development only).");
}

app.MapHttpIngestion();
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = (context, report) => context.Response.WriteAsJsonAsync(new
    {
        status = report.Status.ToString(),
        checks = report.Entries.ToDictionary(
            e => e.Key, e => new { status = e.Value.Status.ToString(), e.Value.Description, e.Value.Data })
    })
});

app.Run();
