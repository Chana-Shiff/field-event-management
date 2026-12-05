using FieldEvents.Application.Abstractions;
using FieldEvents.Application.Auth;
using FieldEvents.Application.Notifications;
using FieldEvents.Domain.Abstractions;
using FieldEvents.Infrastructure.Auth;
using FieldEvents.Infrastructure.Notifications;
using FieldEvents.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEvents.Infrastructure;

public static class DependencyInjection
{
    /// <summary>The caller registers <see cref="IRealtimeNotifier"/>, because it depends on the hub type.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(
            configuration.GetConnectionString("Default"),
            sql => sql.EnableRetryOnFailure()));

        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IPushSubscriptionRepository, PushSubscriptionRepository>();
        services.AddScoped<IClaimRequestRepository, ClaimRequestRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPresenceTracker, InMemoryPresenceTracker>();
        services.AddScoped<IPushNotifier, WebPushNotifier>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordService, PasswordService>();
        return services;
    }
}
