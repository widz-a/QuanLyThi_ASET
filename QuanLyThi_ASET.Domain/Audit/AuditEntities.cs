using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Audit;

/// <summary>
/// Immutable business audit record (SRS FR-AUD-001..004, ADR-014).
/// Strictly separated from technical Serilog application logs.
/// </summary>
public sealed class AuditLog : EntityBase
{
    public Guid? ActorUserId { get; private set; }
    public string ActorIdentifier { get; private set; } = string.Empty;
    public string Action { get; private set; } = string.Empty;
    public string ObjectType { get; private set; } = string.Empty;
    public string ObjectId { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
    public string? BeforeDataJson { get; private set; }
    public string? AfterDataJson { get; private set; }
    public string? Reason { get; private set; }
    public string? IpAddress { get; private set; }
    public string? CorrelationId { get; private set; }

    private AuditLog()
    {
    }

    public static AuditLog Create(
        Guid? actorUserId,
        string actorIdentifier,
        string action,
        string objectType,
        string objectId,
        DateTimeOffset occurredAt,
        string? beforeDataJson = null,
        string? afterDataJson = null,
        string? reason = null,
        string? ipAddress = null,
        string? correlationId = null)
    {
        return new AuditLog
        {
            Id = Guid.NewGuid(),
            ActorUserId = actorUserId,
            ActorIdentifier = Guard.AgainstNullOrWhiteSpace(actorIdentifier, "AUDIT_ACTOR_REQUIRED", "Thiếu định danh người thực hiện cho nhật ký nghiệp vụ."),
            Action = Guard.AgainstNullOrWhiteSpace(action, "AUDIT_ACTION_REQUIRED", "Thiếu mã hành động cho nhật ký nghiệp vụ."),
            ObjectType = Guard.AgainstNullOrWhiteSpace(objectType, "AUDIT_OBJECT_TYPE_REQUIRED", "Thiếu loại đối tượng tác động cho nhật ký nghiệp vụ."),
            ObjectId = Guard.AgainstNullOrWhiteSpace(objectId, "AUDIT_OBJECT_ID_REQUIRED", "Thiếu mã đối tượng tác động cho nhật ký nghiệp vụ."),
            OccurredAt = occurredAt,
            BeforeDataJson = beforeDataJson,
            AfterDataJson = afterDataJson,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim(),
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId.Trim()
        };
    }
}

/// <summary>
/// Active business configuration stored in SQL Server (SOURCE_REQUIREMENTS Section 14, ADR-009, ADR-012).
/// Single current configuration set; every mutation must be audited.
/// </summary>
public sealed class BusinessConfiguration : AuditableEntity, IConcurrencyTracked
{
    public string Key { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public string ValueJson { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private BusinessConfiguration()
    {
    }

    public static BusinessConfiguration Create(
        string key,
        string category,
        string valueJson,
        string displayName,
        string? description,
        DateTimeOffset now,
        string? actor)
    {
        var config = new BusinessConfiguration
        {
            Id = Guid.NewGuid(),
            Key = Guard.AgainstNullOrWhiteSpace(key, "CONFIG_KEY_REQUIRED", "Mã cấu hình nghiệp vụ không được để trống."),
            Category = Guard.AgainstNullOrWhiteSpace(category, "CONFIG_CATEGORY_REQUIRED", "Nhóm cấu hình nghiệp vụ không được để trống."),
            ValueJson = Guard.AgainstNullOrWhiteSpace(valueJson, "CONFIG_VALUE_REQUIRED", "Giá trị cấu hình nghiệp vụ không được để trống."),
            DisplayName = Guard.AgainstNullOrWhiteSpace(displayName, "CONFIG_NAME_REQUIRED", "Tên hiển thị cấu hình không được để trống."),
            Description = description?.Trim()
        };

        config.MarkCreated(now, actor);
        return config;
    }

    public void UpdateValue(string newValueJson, DateTimeOffset now, string? actor)
    {
        ValueJson = Guard.AgainstNullOrWhiteSpace(newValueJson, "CONFIG_VALUE_REQUIRED", "Giá trị cấu hình nghiệp vụ không được để trống.");
        MarkUpdated(now, actor);
    }
}
