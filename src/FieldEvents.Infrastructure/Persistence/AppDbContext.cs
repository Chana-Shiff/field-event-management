using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace FieldEvents.Infrastructure.Persistence;

/// <summary>Data model of ADR-08. The first migration is added in step 5.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<EventStatusHistory> EventStatusHistory => Set<EventStatusHistory>();
    public DbSet<EventComment> EventComments => Set<EventComment>();
    public DbSet<ClaimRequest> ClaimRequests => Set<ClaimRequest>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Enums are stored as strings: readable in the database while debugging.
        builder.Properties<EventStatus>().HaveConversion<string>().HaveMaxLength(32);
        builder.Properties<EventTrigger>().HaveConversion<string>().HaveMaxLength(32);
        builder.Properties<EventPriority>().HaveConversion<string>().HaveMaxLength(32);
        builder.Properties<UserRole>().HaveConversion<string>().HaveMaxLength(32);
        builder.Properties<ClaimRequestStatus>().HaveConversion<string>().HaveMaxLength(32);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
}
