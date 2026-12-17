using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Domain.Audit;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Audit;

/// <summary>
/// Bounded DbContext for the immutable Business Audit Log and SQL-stored BusinessConfigurations ([Audit]) (ADR-009, ADR-014).
/// </summary>
public sealed class AuditDbContext(
    DbContextOptions<AuditDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Audit;

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BusinessConfiguration> BusinessConfigurations => Set<BusinessConfiguration>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AuditLog>(builder =>
        {
            builder.ToTable("AuditLogs");
            builder.HasKey(x => x.Id);
            builder.Ignore(x => x.DomainEvents);

            builder.Property(x => x.ActorIdentifier).HasMaxLength(256).IsRequired();
            builder.Property(x => x.Action).HasMaxLength(150).IsRequired();
            builder.Property(x => x.ObjectType).HasMaxLength(150).IsRequired();
            builder.Property(x => x.ObjectId).HasMaxLength(150).IsRequired();
            builder.Property(x => x.Reason).HasMaxLength(1000);
            builder.Property(x => x.IpAddress).HasMaxLength(64);
            builder.Property(x => x.CorrelationId).HasMaxLength(100);

            builder.HasIndex(x => x.OccurredAt)
                .IsDescending()
                .HasDatabaseName("IX_AuditLogs_OccurredAt");

            builder.HasIndex(x => new { x.ActorUserId, x.OccurredAt })
                .HasDatabaseName("IX_AuditLogs_ActorUserId_OccurredAt");

            builder.HasIndex(x => new { x.ObjectType, x.ObjectId })
                .HasDatabaseName("IX_AuditLogs_ObjectType_ObjectId");
        });

        modelBuilder.Entity<BusinessConfiguration>(builder =>
        {
            builder.ToTable("BusinessConfigurations");
            builder.HasKey(x => x.Id);
            builder.Ignore(x => x.DomainEvents);

            builder.Property(x => x.Key).HasMaxLength(150).IsRequired();
            builder.Property(x => x.Category).HasMaxLength(100).IsRequired();
            builder.Property(x => x.DisplayName).HasMaxLength(250).IsRequired();
            builder.Property(x => x.Description).HasMaxLength(1000);
            builder.Property(x => x.ValueJson).IsRequired();
            builder.Property(x => x.CreatedBy).HasMaxLength(256);
            builder.Property(x => x.UpdatedBy).HasMaxLength(256);
            builder.Property(x => x.RowVersion).IsRowVersion();

            builder.HasIndex(x => x.Key)
                .IsUnique()
                .HasDatabaseName("UX_BusinessConfigurations_Key");
        });
    }
}

/// <summary>
/// Persists business audit entries into [Audit].[AuditLogs] while scrubbing sensitive fields (SRS Section 5.2, FR-AUD-002).
/// </summary>
public sealed class AuditService(
    AuditDbContext auditDbContext,
    ICurrentUserService currentUser,
    ICorrelationContext correlationContext,
    IBusinessClock clock) : IAuditService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false
    };

    private static readonly HashSet<string> SensitiveKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Password",
        "PasswordHash",
        "NewPassword",
        "CurrentPassword",
        "Secret",
        "Token",
        "ConnectionString",
        "SmtpPassword"
    };

    public async Task RecordAsync(
        string action,
        string objectType,
        string objectId,
        object? beforeState = null,
        object? afterState = null,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        var actorName = currentUser.UserName ?? currentUser.UserId?.ToString() ?? "system";

        var entry = AuditLog.Create(
            currentUser.UserId,
            actorName,
            action,
            objectType,
            objectId,
            clock.BusinessNow,
            SerializeSanitized(beforeState),
            SerializeSanitized(afterState),
            reason,
            currentUser.IpAddress,
            correlationContext.CorrelationId);

        auditDbContext.AuditLogs.Add(entry);
        await auditDbContext.SaveChangesAsync(cancellationToken);
    }

    public static string? SerializeSanitized(object? state)
    {
        if (state is null)
        {
            return null;
        }

        var element = JsonSerializer.SerializeToElement(state, SerializerOptions);
        if (element.ValueKind != JsonValueKind.Object)
        {
            return element.GetRawText();
        }

        var sanitized = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var prop in element.EnumerateObject())
        {
            sanitized[prop.Name] = SensitiveKeys.Contains(prop.Name)
                ? "[REDACTED]"
                : prop.Value;
        }

        return JsonSerializer.Serialize(sanitized, SerializerOptions);
    }
}
