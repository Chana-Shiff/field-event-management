using FieldEvents.Contracts;
using FieldEvents.Domain.Events;
using FieldEvents.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FieldEvents.Infrastructure.Persistence;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.UserName).HasMaxLength(64).IsRequired();
        b.Property(x => x.DisplayName).HasMaxLength(128).IsRequired();
        b.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        b.HasIndex(x => x.UserName).IsUnique();
    }
}

internal sealed class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        // Binary collation: under the default case-insensitive one, two external ids that differ only in
        // case would count as duplicates, and the second event would be silently dropped.
        b.Property(x => x.IngestionKey).HasMaxLength(IngestionLimits.IngestionKeyMaxLength).IsRequired()
            .UseCollation("Latin1_General_100_BIN2");
        b.Property(x => x.SourceId).HasMaxLength(IngestionLimits.SourceIdMaxLength).IsRequired();
        b.Property(x => x.Title).HasMaxLength(IngestionLimits.TitleMaxLength).IsRequired();
        b.Property(x => x.Description).HasMaxLength(IngestionLimits.DescriptionMaxLength);
        b.Property(x => x.LocationText).HasMaxLength(IngestionLimits.LocationMaxLength);
        b.Property(x => x.Latitude).HasPrecision(9, 6);
        b.Property(x => x.Longitude).HasPrecision(9, 6);
        b.Property(x => x.RowVersion).IsRowVersion();

        b.HasIndex(x => x.IngestionKey).IsUnique();
        b.HasIndex(x => new { x.AssignedTechnicianId, x.Status });
        b.HasIndex(x => new { x.Status, x.ReceivedAt });

        b.HasOne<User>().WithMany().HasForeignKey(x => x.AssignedTechnicianId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.History).WithOne().HasForeignKey(h => h.EventId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.History).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class EventStatusHistoryConfiguration : IEntityTypeConfiguration<EventStatusHistory>
{
    public void Configure(EntityTypeBuilder<EventStatusHistory> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Note).HasMaxLength(EventStatusHistory.MaxNoteLength);
        b.HasIndex(x => new { x.EventId, x.OccurredAt });
        b.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class EventCommentConfiguration : IEntityTypeConfiguration<EventComment>
{
    public void Configure(EntityTypeBuilder<EventComment> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Text).HasMaxLength(2000).IsRequired();
        b.HasOne<Event>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ClaimRequestConfiguration : IEntityTypeConfiguration<ClaimRequest>
{
    public void Configure(EntityTypeBuilder<ClaimRequest> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<Event>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.TechnicianId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<User>().WithMany().HasForeignKey(x => x.DecidedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> b)
    {
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedNever();
        // 800 characters keeps the unique index within SQL Server's 1700 byte key limit.
        b.Property(x => x.Endpoint).HasMaxLength(800).IsRequired();
        b.Property(x => x.P256dh).HasMaxLength(256).IsRequired();
        b.Property(x => x.Auth).HasMaxLength(128).IsRequired();
        b.Property(x => x.UserAgent).HasMaxLength(512);
        b.HasIndex(x => x.Endpoint).IsUnique();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
