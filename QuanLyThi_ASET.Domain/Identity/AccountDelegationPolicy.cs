using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Identity;

public sealed record ScopeAssignmentSpec(
    DataScopeType ScopeType,
    Guid? TargetEntityId,
    string? TargetCode,
    string? TargetDisplayName);

/// <summary>
/// Pure domain policy enforcing delegated account creation and role/scope management rules
/// confirmed in SRS FR-IAM-004..006 and 04_RBAC_PERMISSION_MATRIX.md.
/// </summary>
public static class AccountDelegationPolicy
{
    public const int MinPasswordLength = 8;

    public static void ValidatePasswordPolicy(string? password, string fieldLabel = "Mật khẩu")
    {
        Guard.Ensure(
            !string.IsNullOrEmpty(password) && password.Length >= MinPasswordLength,
            "PASSWORD_TOO_SHORT",
            $"{fieldLabel} phải có tối thiểu {MinPasswordLength} ký tự (SOURCE_REQUIREMENTS mục 13).");
    }

    /// <summary>
    /// Validates whether an actor with given permissions and data scopes is allowed to create an account
    /// with the requested category, roles, and scopes.
    /// </summary>
    public static void ValidateAccountCreationAuthority(
        IReadOnlySet<string> actorPermissions,
        IReadOnlySet<Guid> actorFacultyIds,
        IReadOnlySet<Guid> actorHomeroomClassIds,
        bool actorHasInstitutionStudentScope,
        AccountCategory targetCategory,
        IReadOnlyCollection<string> targetRoles,
        IReadOnlyCollection<ScopeAssignmentSpec> targetScopes)
    {
        Guard.Ensure(targetRoles.Count > 0, "ACCOUNT_ROLE_REQUIRED", "Tài khoản mới bắt buộc phải có ít nhất một vai trò.");

        foreach (var role in targetRoles)
        {
            Guard.Ensure(
                SystemRoles.All.Contains(role, StringComparer.OrdinalIgnoreCase),
                "ACCOUNT_UNKNOWN_ROLE",
                $"Vai trò '{role}' không tồn tại trong danh mục hệ thống.");
        }

        if (targetCategory == AccountCategory.Student)
        {
            // Only PQLHV (institution-wide) or Homeroom Teacher (assigned class scope) can create Student accounts by default (FR-IAM-005).
            Guard.Ensure(
                actorPermissions.Contains(PermissionCatalog.Identity.CreateStudentAccounts),
                "DELEGATION_STUDENT_CREATE_FORBIDDEN",
                "Bạn không có thẩm quyền tạo tài khoản học viên (chỉ PQLHV hoặc Chủ nhiệm lớp được giao).");

            Guard.Ensure(
                targetRoles.Count == 1 && targetRoles.Contains(SystemRoles.Student, StringComparer.OrdinalIgnoreCase),
                "DELEGATION_STUDENT_INVALID_ROLE",
                "Tài khoản thuộc nhóm Học viên chỉ được gán vai trò Học viên (HOC_VIEN).");

            if (!actorHasInstitutionStudentScope)
            {
                var classScopes = targetScopes
                    .Where(s => s.ScopeType == DataScopeType.Class && s.TargetEntityId.HasValue)
                    .Select(s => s.TargetEntityId!.Value)
                    .ToList();

                Guard.Ensure(
                    classScopes.Count > 0 && classScopes.All(actorHomeroomClassIds.Contains),
                    "DELEGATION_HOMEROOM_OUT_OF_SCOPE",
                    "Chủ nhiệm chỉ được tạo tài khoản học viên thuộc đúng lớp/trung đội mình được phân công quản lý.");
            }

            return;
        }

        // Staff or Technical account creation
        Guard.Ensure(
            !targetRoles.Contains(SystemRoles.Student, StringComparer.OrdinalIgnoreCase),
            "DELEGATION_STAFF_CANNOT_BE_STUDENT",
            "Tài khoản nhân sự/kỹ thuật không được gán vai trò Học viên.");

        if (actorPermissions.Contains(PermissionCatalog.Identity.ManageStaffAccounts))
        {
            // System Admin (or authorized staff manager) can create staff/technical accounts
            if (targetCategory == AccountCategory.Technical
                || targetRoles.Contains(SystemRoles.SystemAdmin, StringComparer.OrdinalIgnoreCase))
            {
                Guard.Ensure(
                    actorPermissions.Contains(PermissionCatalog.Identity.ManageRolesAndPermissions),
                    "DELEGATION_ADMIN_ROLE_FORBIDDEN",
                    "Chỉ Quản trị hệ thống có quyền quản trị vai trò mới được cấp vai trò ADMIN.");
            }

            return;
        }

        // Faculty Head creating Lecturer account within their own Faculty (FR-IAM-006)
        if (actorPermissions.Contains(PermissionCatalog.Identity.ManageFacultyAccounts))
        {
            Guard.Ensure(
                targetCategory == AccountCategory.Staff,
                "DELEGATION_FACULTY_CATEGORY_FORBIDDEN",
                "Khoa chỉ được phép tạo tài khoản nhân sự giảng viên thuộc khoa mình.");

            var allowedFacultyRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                SystemRoles.Lecturer
            };

            Guard.Ensure(
                targetRoles.All(allowedFacultyRoles.Contains),
                "DELEGATION_FACULTY_ROLE_EXCEEDED",
                "Khoa chỉ được cấp vai trò Giảng viên (GIANG_VIEN) cho nhân sự thuộc khoa mình.");

            var targetFacultyIds = targetScopes
                .Where(s => s.ScopeType == DataScopeType.Faculty && s.TargetEntityId.HasValue)
                .Select(s => s.TargetEntityId!.Value)
                .ToList();

            Guard.Ensure(
                targetFacultyIds.Count > 0 && targetFacultyIds.All(actorFacultyIds.Contains),
                "DELEGATION_FACULTY_OUT_OF_SCOPE",
                "Khoa chỉ được tạo và quản lý tài khoản giảng viên thuộc đúng Khoa mình quản lý.");

            return;
        }

        throw new DomainException(
            "DELEGATION_CREATE_ACCOUNT_FORBIDDEN",
            "Bạn không có thẩm quyền tạo loại tài khoản này.");
    }

    /// <summary>
    /// Validates delegated role modifications on an existing account (FR-IAM-006):
    /// - Admin with ManageRolesAndPermissions/ManageStaffAccounts: full staff roles
    /// - PQLHV (AssignHomeroomRole): may add/remove CHU_NHIEM + Class scope on Staff
    /// - QLĐT (AssignInvigilatorRole): may add/remove COI_THI + SessionRoom scope on Staff
    /// - Khoa (ManageFacultyAccounts): may manage GIANG_VIEN within their own Faculty scope
    /// </summary>
    public static void ValidateRoleModificationAuthority(
        IReadOnlySet<string> actorPermissions,
        IReadOnlySet<Guid> actorFacultyIds,
        AccountCategory targetCategory,
        IReadOnlySet<Guid> targetExistingFacultyIds,
        IReadOnlySet<string> existingRoles,
        IReadOnlySet<string> desiredRoles)
    {
        Guard.Ensure(desiredRoles.Count > 0, "ACCOUNT_ROLE_REQUIRED", "Tài khoản phải giữ ít nhất một vai trò hợp lệ.");

        if (targetCategory == AccountCategory.Student)
        {
            Guard.Ensure(
                desiredRoles.Count == 1 && desiredRoles.Contains(SystemRoles.Student),
                "DELEGATION_STUDENT_ROLE_FIXED",
                "Không được gán vai trò cán bộ/quản trị cho tài khoản Học viên.");
            return;
        }

        var addedRoles = desiredRoles.Except(existingRoles, StringComparer.OrdinalIgnoreCase).ToList();
        var removedRoles = existingRoles.Except(desiredRoles, StringComparer.OrdinalIgnoreCase).ToList();
        var changedRoles = addedRoles.Concat(removedRoles).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (actorPermissions.Contains(PermissionCatalog.Identity.ManageStaffAccounts))
        {
            if (changedRoles.Contains(SystemRoles.SystemAdmin, StringComparer.OrdinalIgnoreCase))
            {
                Guard.Ensure(
                    actorPermissions.Contains(PermissionCatalog.Identity.ManageRolesAndPermissions),
                    "DELEGATION_ADMIN_ROLE_FORBIDDEN",
                    "Chỉ người có quyền quản trị vai trò hệ thống mới được cấp hoặc thu hồi vai trò ADMIN.");
            }

            return;
        }

        foreach (var changedRole in changedRoles)
        {
            if (string.Equals(changedRole, SystemRoles.HomeroomTeacher, StringComparison.OrdinalIgnoreCase)
                && actorPermissions.Contains(PermissionCatalog.Identity.AssignHomeroomRole))
            {
                continue;
            }

            if (string.Equals(changedRole, SystemRoles.Invigilator, StringComparison.OrdinalIgnoreCase)
                && actorPermissions.Contains(PermissionCatalog.Identity.AssignInvigilatorRole))
            {
                continue;
            }

            if (string.Equals(changedRole, SystemRoles.Lecturer, StringComparison.OrdinalIgnoreCase)
                && actorPermissions.Contains(PermissionCatalog.Identity.ManageFacultyAccounts)
                && targetExistingFacultyIds.Count > 0
                && targetExistingFacultyIds.All(actorFacultyIds.Contains))
            {
                continue;
            }

            throw new DomainException(
                "DELEGATION_ROLE_CHANGE_FORBIDDEN",
                $"Bạn không có thẩm quyền cấp hoặc thu hồi vai trò '{SystemRoles.GetDisplayName(changedRole)}' trên tài khoản này.");
        }
    }
}
