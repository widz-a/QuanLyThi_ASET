namespace QuanLyThi_ASET.Web.Services;

public sealed record NavigationItem(
    string Title,
    string Href,
    string Icon,
    string GroupName,
    string? RequiredPermission = null,
    bool MatchAll = false);

/// <summary>
/// Centralized RBAC-aware sidebar navigation catalog (SOURCE_REQUIREMENTS Section 10).
/// Strictly exposes ONLY implemented, end-to-end functional routes per completed slice (no fake/dead menu items).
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
                RequiredPermission: null,
                MatchAll: true),
            new(
                Title: "Trạng thái hệ thống & CSDL",
                Href: "/he-thong/trang-thai",
                Icon: "monitor_heart",
                GroupName: "QUẢN TRỊ KỸ THUẬT",
                RequiredPermission: null,
                MatchAll: false)
        };

        return allItems
            .Where(item => string.IsNullOrWhiteSpace(item.RequiredPermission)
                           || (hasPermission?.Invoke(item.RequiredPermission) ?? false))
            .ToList();
    }
}
