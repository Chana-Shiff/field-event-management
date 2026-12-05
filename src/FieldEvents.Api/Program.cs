using System.Text.Json.Serialization;
using FieldEvents.Api.Auth;
using FieldEvents.Api.Errors;
using FieldEvents.Api.Hubs;
using FieldEvents.Application;
using FieldEvents.Application.Notifications;
using FieldEvents.Infrastructure;
using FieldEvents.Infrastructure.Notifications;
using FieldEvents.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IRealtimeNotifier, SignalRRealtimeNotifier<EventsHub>>();

builder.AddFieldEventsAuth();
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSignalR();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddHealthChecks();

var app = builder.Build();

// Automatic migrations and demo users in Development only; in production this is a deploy step (ADR-08).
if (app.Environment.IsDevelopment())
{
    await app.Services.InitializeDevelopmentDatabaseAsync();
}

app.UseExceptionHandler();
app.UseHsts();

// The Angular build is served from wwwroot: same origin, one certificate, no CORS (ADR-10).
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<EventsHub>(EventsHub.Path);
app.MapHealthChecks("/health");
app.Map("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();
