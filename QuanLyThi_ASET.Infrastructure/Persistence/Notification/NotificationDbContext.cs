using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Notification;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Notification;

/// <summary>
/// Bounded DbContext for the Notification, Deadlines & Durable Background Work schema ([Notification]) (ADR-008).
/// Slice 0 initializes OutboxMessages and BackgroundJobs; Slice 8 adds Notifications, NotificationDeliveries, NotificationPreferences, and BusinessDeadlines.
/// </summary>
public sealed class NotificationDbContext(
    DbContextOptions<NotificationDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Notification;

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<BackgroundJobRecord> BackgroundJobs => Set<BackgroundJobRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<OutboxMessage>(builder =>
        {
            builder.ToTable("OutboxMessages");
            builder.HasKey(x => x.Id);
            builder.Ignore(x => x.DomainEvents);

            builder.Property(x => x.EventType).HasMaxLength(200).IsRequired();
            builder.Property(x => x.PayloadJson).IsRequired();
            builder.Property(x => x.IdempotencyKey).HasMaxLength(200);
            builder.Property(x => x.CorrelationId).HasMaxLength(100);
            builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            builder.Property(x => x.LastError).HasMaxLength(2000);

            builder.HasIndex(x => new { x.Status, x.NextRetryAt })
                .HasDatabaseName("IX_OutboxMessages_Status_NextRetryAt");

            builder.HasIndex(x => x.IdempotencyKey)
                .IsUnique()
                .HasFilter("[IdempotencyKey] IS NOT NULL")
                .HasDatabaseName("UX_OutboxMessages_IdempotencyKey");
        });

        modelBuilder.Entity<BackgroundJobRecord>(builder =>
        {
            builder.ToTable("BackgroundJobs");
            builder.HasKey(x => x.Id);
            builder.Ignore(x => x.DomainEvents);

            builder.Property(x => x.JobType).HasMaxLength(200).IsRequired();
            builder.Property(x => x.PayloadJson).IsRequired();
            builder.Property(x => x.DeduplicationKey).HasMaxLength(200);
            builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            builder.Property(x => x.LastError).HasMaxLength(2000);

            builder.HasIndex(x => new { x.Status, x.ScheduledAt })
                .HasDatabaseName("IX_BackgroundJobs_Status_ScheduledAt");

            builder.HasIndex(x => x.DeduplicationKey)
                .IsUnique()
                .HasFilter("[DeduplicationKey] IS NOT NULL")
                .HasDatabaseName("UX_BackgroundJobs_DeduplicationKey");
        });
    }
}
