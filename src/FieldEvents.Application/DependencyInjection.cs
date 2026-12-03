using FieldEvents.Application.Auth;
using FieldEvents.Application.Events;
using FieldEvents.Application.Notifications;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEvents.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IEventIngestionService, EventIngestionService>();
        services.AddScoped<IEventQueryService, EventQueryService>();
        services.AddScoped<IEventWorkflowService, EventWorkflowService>();
        services.AddScoped<IClaimRequestService, ClaimRequestService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<INotificationDispatcher, NotificationDispatcher>();
        return services;
    }
}
