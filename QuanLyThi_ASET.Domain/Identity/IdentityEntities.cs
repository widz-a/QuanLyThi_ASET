using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Identity;

/// <summary>
/// Functional permission catalog entry persisted in [Identity].[Permissions].
/// </summary>
public sealed class Permission : EntityBase
{
    public string Code { get; private set; } = string.Empty;
    public string DisplayName { get; private set; } = string.Empty;
    public string ModuleGroup { get; private set; } = string.Empty;
    public string? Description { get; private set; }

    private Permission()
    {
    }

    public static Permission Create(string code, string displayName, string moduleGroup, string? description = null)
    {
        return new Permission
        {
            Id = Guid.NewGuid(),
            Code = Guard.AgainstNullOrWhiteSpace(code, "PERMISSION_CODE_REQUIRED", "Mã quyền không được để trống."),
            DisplayName = Guard.AgainstNullOrWhiteSpace(displayName, "PERMISSION_NAME_REQUIRED", "Tên quyền không được để trống."),
            ModuleGroup = Guard.AgainstNullOrWhiteSpace(moduleGroup, "PERMISSION_GROUP_REQUIRED", "Nhóm quyền không được để trống."),
            Description = description?.Trim()
        };
    }

    public void UpdateMetadata(string displayName, string moduleGroup, string? description)
    {
        DisplayName = Guard.AgainstNullOrWhiteSpace(displayName, "PERMISSION_NAME_REQUIRED", "Tên quyền không được để trống.");
        ModuleGroup = Guard.AgainstNullOrWhiteSpace(moduleGroup, "PERMISSION_GROUP_REQUIRED", "Nhóm quyền không được để trống.");
        Description = description?.Trim();
    }
}

/// <summary>
/// Join entity linking an Identity Role to a functional Permission ([Identity].[RolePermissions]).
/// </summary>
public sealed class RolePermission : EntityBase
{
    public Guid RoleId { get; private set; }
    public Guid PermissionId { get; private set; }
    public DateTimeOffset GrantedAt { get; private set; }
    public string? GrantedBy { get; private set; }

    private RolePermission()
    {
    }

    public static RolePermission Create(Guid roleId, Guid permissionId, DateTimeOffset grantedAt, string? grantedBy)
    {
        Guard.Ensure(roleId != Guid.Empty, "ROLE_ID_REQUIRED", "Mã vai trò không hợp lệ.");
        Guard.Ensure(permissionId != Guid.Empty, "PERMISSION_ID_REQUIRED", "Mã quyền không hợp lệ.");

        return new RolePermission
        {
            Id = Guid.NewGuid(),
            RoleId = roleId,
            PermissionId = permissionId,
            GrantedAt = grantedAt,
            GrantedBy = grantedBy?.Trim()
        };
    }
}

/// <summary>
/// Explicit Data Scope assignment for a user ([Identity].[UserDataScopes]) (FR-IAM-004, 03_DOMAIN_MODEL_ERD.md).
/// Preserves history when revoked instead of physical deletion.
/// </summary>
public sealed class UserDataScope : EntityBase
{
    public Guid UserId { get; private set; }
    public DataScopeType ScopeType { get; private set; }
    public Guid? TargetEntityId { get; private set; }
    public string? TargetCode { get; private set; }
    public string? TargetDisplayName { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset GrantedAt { get; private set; }
    public string? GrantedBy { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevokedBy { get; private set; }
    public string? RevokeReason { get; private set; }

    private UserDataScope()
    {
    }

    public static UserDataScope Grant(
        Guid userId,
        DataScopeType scopeType,
        Guid? targetEntityId,
        string? targetCode,
        string? targetDisplayName,
        DateTimeOffset now,
        string? grantedBy)
    {
        Guard.Ensure(userId != Guid.Empty, "SCOPE_USER_REQUIRED", "Phải xác định người dùng được gán phạm vi dữ liệu.");

        if (scopeType is DataScopeType.Faculty or DataScopeType.Class or DataScopeType.CourseOffering or DataScopeType.SessionRoom)
        {
            Guard.Ensure(
                targetEntityId.HasValue && targetEntityId.Value != Guid.Empty,
                "SCOPE_TARGET_ID_REQUIRED",
                $"Phạm vi dữ liệu loại '{scopeType}' bắt buộc phải chỉ định đối tượng cụ thể (Khoa/Lớp/Học phần/Phòng thi).");
        }

        return new UserDataScope
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ScopeType = scopeType,
            TargetEntityId = targetEntityId,
            TargetCode = string.IsNullOrWhiteSpace(targetCode) ? null : targetCode.Trim(),
            TargetDisplayName = string.IsNullOrWhiteSpace(targetDisplayName) ? null : targetDisplayName.Trim(),
            IsActive = true,
            GrantedAt = now,
            GrantedBy = grantedBy?.Trim()
        };
    }

    public void Revoke(DateTimeOffset now, string? revokedBy, string? reason = null)
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        RevokedAt = now;
        RevokedBy = revokedBy?.Trim();
        RevokeReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}

/// <summary>
/// Active authentication session record supporting immediate revocation and "logout all devices" (FR-IAM-009).
/// </summary>
public sealed class UserSession : EntityBase
{
    public Guid UserId { get; private set; }
    public string SessionKey { get; private set; } = string.Empty;
    public string? IpAddress { get; private set; }
    public string? UserAgent { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset LastSeenAt { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevokedReason { get; private set; }

    private UserSession()
    {
    }

    public static UserSession Start(
        Guid userId,
        DateTimeOffset now,
        TimeSpan lifetime,
        string? ipAddress = null,
        string? userAgent = null)
    {
        Guard.Ensure(userId != Guid.Empty, "SESSION_USER_REQUIRED", "Mã người dùng của phiên đăng nhập không hợp lệ.");
        Guard.Ensure(lifetime > TimeSpan.Zero, "SESSION_INVALID_LIFETIME", "Thời hạn phiên đăng nhập phải lớn hơn 0.");

        var clippedAgent = string.IsNullOrWhiteSpace(userAgent)
            ? null
            : (userAgent.Length > 400 ? userAgent[..400] : userAgent.Trim());

        return new UserSession
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            SessionKey = Guid.NewGuid().ToString("N"),
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim(),
            UserAgent = clippedAgent,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now.Add(lifetime)
        };
    }

    public bool IsValidAt(DateTimeOffset now)
        => RevokedAt is null && ExpiresAt > now;

    public void Touch(DateTimeOffset now, TimeSpan slidingExtension)
    {
        if (!IsValidAt(now))
        {
            return;
        }

        LastSeenAt = now;
        var candidateExpiry = now.Add(slidingExtension);
        if (candidateExpiry > ExpiresAt)
        {
            ExpiresAt = candidateExpiry;
        }
    }

    public void Revoke(DateTimeOffset now, string reason)
    {
        if (RevokedAt is not null)
        {
            return;
        }

        RevokedAt = now;
        RevokedReason = string.IsNullOrWhiteSpace(reason) ? "Thu hồi phiên đăng nhập" : reason.Trim();
    }
}
