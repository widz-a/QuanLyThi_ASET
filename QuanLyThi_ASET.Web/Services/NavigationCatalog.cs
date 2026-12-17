using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Web.Services;

public sealed record NavigationItem(
    string Title,
    string Href,
    string Icon,
    string GroupName,
    IReadOnlyList<string>? AnyOfPermissions = null,
    bool MatchAll = false);

/// <summary>
/// Centralized RBAC-aware sidebar navigation catalog (SOURCE_REQUIREMENTS Section 10).
/// Automatically filters visible menu items according to the user's aggregated permissions;
/// strictly exposes ONLY implemented, end-to-end functional routes per completed slice.
/// </summary>
public static class NavigationCatalog
{
    public static IReadOnlyList<NavigationItem> GetVisibleItems(Func<string, bool>? hasPermission = null)
    {
        var allItems = new NavigationItem[]
        {
            new(
                Title: "Tổng quan hệ thống",
                Href: "/",
                Icon: "dashboard",
                GroupName: "ĐIỀU HÀNH CHUNG",
                AnyOfPermissions: null,
                MatchAll: true),

            new(
                Title: "Hồ sơ & Bảo mật cá nhân",
                Href: "/ho-so-ca-nhan",
                Icon: "badge",
                GroupName: "TÀI KHOẢN CÁ NHÂN",
                AnyOfPermissions: [PermissionCatalog.Audit.ViewOwnHistory],
                MatchAll: true),

            new(
                Title: "Lịch sử hoạt động cá nhân",
                Href: "/ho-so-ca-nhan/lich-su",
                Icon: "history",
                GroupName: "TÀI KHOẢN CÁ NHÂN",
                AnyOfPermissions: [PermissionCatalog.Audit.ViewOwnHistory]),

            new(
                Title: "Quản lý tài khoản & Phạm vi",
                Href: "/quan-tri/tai-khoan",
                Icon: "manage_accounts",
                GroupName: "QUẢN TRỊ & PHÂN QUYỀN",
                AnyOfPermissions:
                [
                    PermissionCatalog.Identity.ViewAccounts,
                    PermissionCatalog.Identity.ManageStaffAccounts,
                    PermissionCatalog.Identity.ManageFacultyAccounts,
                    PermissionCatalog.Identity.CreateStudentAccounts,
                    PermissionCatalog.Identity.AssignHomeroomRole,
                    PermissionCatalog.Identity.AssignInvigilatorRole
                ]),

            new(
                Title: "Ma trận Vai trò & Quyền",
                Href: "/quan-tri/vai-tro-quyen",
                Icon: "admin_panel_settings",
                GroupName: "QUẢN TRỊ & PHÂN QUYỀN",
                AnyOfPermissions: [PermissionCatalog.Identity.ManageRolesAndPermissions]),

            new(
                Title: "Trạng thái kỹ thuật & CSDL",
                Href: "/he-thong/trang-thai",
                Icon: "monitor_heart",
                GroupName: "QUẢN TRỊ KỸ THUẬT",
                AnyOfPermissions: [PermissionCatalog.System.ViewHealth])
        };

        return allItems
            .Where(item => item.AnyOfPermissions is null
                           || item.AnyOfPermissions.Count == 0
                           || (hasPermission is not null && item.AnyOfPermissions.Any(hasPermission)))
            .ToList();
    }
}
