using FieldEvents.Application.Auth;
using FieldEvents.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FieldEvents.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    private static readonly (string UserName, string DisplayName, UserRole Role)[] DemoUsers =
    [
        ("dispatcher", "סדרן תורן", UserRole.Dispatcher),
        ("tech1", "טכנאי 1", UserRole.Technician),
        ("tech2", "טכנאי 2", UserRole.Technician)
    ];

    /// <summary>Applies migrations and creates the demo users. For Development only (ADR-05, ADR-08).</summary>
    public static async Task InitializeDevelopmentDatabaseAsync(
        this IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(ct);

        var password = provider.GetRequiredService<IConfiguration>()["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            provider.GetRequiredService<ILogger<AppDbContext>>()
                .LogWarning("Seed:DemoPassword is not set; demo users were not created.");
            return;
        }

        var passwords = provider.GetRequiredService<IPasswordService>();
        var existing = await db.Users.Select(u => u.UserName).ToListAsync(ct);
        foreach (var (userName, displayName, role) in DemoUsers.Where(u => !existing.Contains(u.UserName)))
        {
            var user = new User(Guid.NewGuid(), userName, displayName, role);
            user.SetPasswordHash(passwords.Hash(user, password));
            db.Users.Add(user);
        }

        await db.SaveChangesAsync(ct);
    }
}
