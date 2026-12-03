using FieldEvents.Agent.Adapters;
using FieldEvents.Agent.Outbox;
using FieldEvents.Agent.Pipeline;
using FieldEvents.Agent.Server;
using FieldEvents.Agent.Sources;

var builder = WebApplication.CreateBuilder(args);

// Connecting a new source of an existing protocol is an entry in this file plus a secret.
builder.Configuration.AddJsonFile("sources.json", optional: false, reloadOnChange: true);
builder.Services.Configure<SourcesOptions>(builder.Configuration);

builder.Services.AddSingleton<ISourceRegistry, SourceRegistry>();
builder.Services.AddSingleton<ISecretResolver, ConfigurationSecretResolver>();

builder.Services.AddSingleton<ISourceAdapter, HttpWebhookAdapter>();
builder.Services.AddSingleton<ISourceAdapter, MqttAdapter>();
builder.Services.AddSingleton<ISourceAdapter, FilePollingAdapter>();

builder.Services.AddSingleton<IOutboxStore, SqliteOutboxStore>();
builder.Services.AddSingleton<IIngestionPipeline, IngestionPipeline>();
builder.Services.AddHostedService<OutboxDispatcher>();

builder.Services.AddServerClient(builder.Configuration, builder.Environment);
builder.Services.AddHealthChecks();

var app = builder.Build();

if (ServerClientSetup.AllowsUntrustedCertificate(app.Configuration, app.Environment))
{
    app.Logger.LogWarning("Server certificate validation is DISABLED (Development only).");
}

app.MapHttpIngestion();
app.MapHealthChecks("/health");

app.Run();
