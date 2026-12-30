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
                Title: "Thời khóa biểu & Tiến độ tiết",
                Href: "/hoc-thuat/thoi-khoa-bieu",
                Icon: "event_note",
                GroupName: "QUẢN LÝ HỌC THUẬT",
                AnyOfPermissions:
                [
                    PermissionCatalog.TeachingSchedule.View,
                    PermissionCatalog.TeachingSchedule.Manage
                ]),

            new(
                Title: "Sổ đầu bài điện tử",
                Href: "/hoc-thuat/so-dau-bai",
                Icon: "fact_check",
                GroupName: "QUẢN LÝ HỌC THUẬT",
                AnyOfPermissions:
                [
                    PermissionCatalog.ClassJournal.View,
                    PermissionCatalog.ClassJournal.WriteAndConfirm,
                    PermissionCatalog.ClassJournal.VerifyClass,
                    PermissionCatalog.ClassJournal.Reopen
                ]),

            new(
                Title: "Chuyên cần & Cảnh báo 20%",
                Href: "/hoc-thuat/chuyen-can",
                Icon: "how_to_reg",
                GroupName: "QUẢN LÝ HỌC THUẬT",
                AnyOfPermissions:
                [
                    PermissionCatalog.Attendance.View
                ]),

            new(
                Title: "Xét tư cách dự thi",
                Href: "/hoc-thuat/xet-tu-cach-du-thi",
                Icon: "assignment_turned_in",
                GroupName: "QUẢN LÝ HỌC THUẬT",
                AnyOfPermissions:
                [
                    PermissionCatalog.Eligibility.View,
                    PermissionCatalog.Eligibility.Manage,
                    PermissionCatalog.Eligibility.Approve
                ]),

            new(
                Title: "Lớp học phần & Danh sách HV",
                Href: "/hoc-thuat/hoc-phan",
                Icon: "menu_book",
                GroupName: "QUẢN LÝ HỌC THUẬT",
                AnyOfPermissions:
                [
                    PermissionCatalog.Academic.ViewCatalog,
                    PermissionCatalog.Academic.ManageCourseOfferings,
                    PermissionCatalog.Academic.EditCourseRoster
                ]),

            new(
                Title: "Năm học, Học kỳ & Môn học",
                Href: "/hoc-thuat/nam-hoc-va-mon-hoc",
                Icon: "calendar_month",
                GroupName: "QUẢN LÝ HỌC THUẬT",
                AnyOfPermissions:
                [
                    PermissionCatalog.Academic.ViewCatalog,
                    PermissionCatalog.Academic.ManageCatalog
                ]),

            new(
                Title: "Kỳ thi, Lịch thi & Phân phòng",
                Href: "/ky-thi/lich-thi-va-phan-phong",
                Icon: "event_seat",
                GroupName: "TỔ CHỨC KỲ THI & LỊCH THI",
                AnyOfPermissions:
                [
                    PermissionCatalog.Examination.ViewSchedule,
                    PermissionCatalog.Examination.ManageExams,
                    PermissionCatalog.Examination.RecordAttendanceAndIncidents
                ]),

            new(
                Title: "Điểm thành phần (KTTX, TH, GHP)",
                Href: "/diem/diem-thanh-phan",
                Icon: "grading",
                GroupName: "QUẢN LÝ ĐIỂM & PHÚC KHẢO",
                AnyOfPermissions:
                [
                    PermissionCatalog.Grades.ViewGrades,
                    PermissionCatalog.Grades.EnterComponentGrades,
                    PermissionCatalog.Grades.ConfirmComponentGrades,
                    PermissionCatalog.Grades.LockOrUnlockGradeSheet
                ]),

            new(
                Title: "Hồ sơ & Trạng thái Học viên",
                Href: "/nhan-su/hoc-vien",
                Icon: "school",
                GroupName: "NHÂN SỰ & TỔ CHỨC HỌC VIÊN",
                AnyOfPermissions:
                [
                    PermissionCatalog.Personnel.ViewStudents,
                    PermissionCatalog.Personnel.ManageStudents
                ]),

            new(
                Title: "Lớp học, Biên chế & Chủ nhiệm",
                Href: "/nhan-su/lop-va-chu-nhiem",
                Icon: "groups",
                GroupName: "NHÂN SỰ & TỔ CHỨC HỌC VIÊN",
                AnyOfPermissions:
                [
                    PermissionCatalog.Personnel.ViewClasses,
                    PermissionCatalog.Personnel.ManageClasses,
                    PermissionCatalog.Personnel.ManageHomeroom
                ]),

            new(
                Title: "Khoa, Cán bộ & Giảng viên",
                Href: "/nhan-su/khoa-va-giang-vien",
                Icon: "account_balance",
                GroupName: "NHÂN SỰ & TỔ CHỨC HỌC VIÊN",
                AnyOfPermissions:
                [
                    PermissionCatalog.Personnel.ViewFacultiesAndLecturers,
                    PermissionCatalog.Personnel.ManageFaculties,
                    PermissionCatalog.Personnel.ManageFacultyLecturers
                ]),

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
                Title: "Quản lý tài khoản & Phân quyền",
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
                Title: "Giám sát trạng thái hệ thống",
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
