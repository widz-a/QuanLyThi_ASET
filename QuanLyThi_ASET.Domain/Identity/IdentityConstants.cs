using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Identity;

/// <summary>
/// User account lifecycle status (SOURCE_REQUIREMENTS Section 13).
/// </summary>
public enum AccountStatus
{
    Active = 1,
    TemporarilyLocked = 2,
    Disabled = 3
}

/// <summary>
/// Categorizes accounts to enforce delegated creation rules between Staff/Faculty, Student Affairs, and Technical Admin (FR-IAM-005).
/// </summary>
public enum AccountCategory
{
    Staff = 1,
    Student = 2,
    Technical = 3
}

/// <summary>
/// Business data scope dimension enforced alongside functional permissions (SRS FR-IAM-004, ADR-010).
/// </summary>
public enum DataScopeType
{
    Institution = 1,
    Faculty = 2,
    Class = 3,
    CourseOffering = 4,
    SessionRoom = 5,
    Self = 6
}

public sealed record RoleMetadata(string Code, string DisplayName, string DefaultScopeSummary);

/// <summary>
/// The 9 canonical actors/roles defined in SRS Section 2 and 04_RBAC_PERMISSION_MATRIX.md.
/// Technical Admin does NOT automatically inherit business authority (FR-IAM-005, RBAC Section 1).
/// </summary>
public static class SystemRoles
{
    public const string BoardOfDirectors = "BGD";
    public const string AcademicAffairs = "QLDT";
    public const string StudentAffairs = "PQLHV";
    public const string Faculty = "KHOA";
    public const string HomeroomTeacher = "CHU_NHIEM";
    public const string Lecturer = "GIANG_VIEN";
    public const string Invigilator = "COI_THI";
    public const string Student = "HOC_VIEN";
    public const string SystemAdmin = "ADMIN";

    public static readonly IReadOnlyList<string> All =
    [
        BoardOfDirectors,
        AcademicAffairs,
        StudentAffairs,
        Faculty,
        HomeroomTeacher,
        Lecturer,
        Invigilator,
        Student,
        SystemAdmin
    ];

    public static readonly IReadOnlyList<RoleMetadata> Metadata =
    [
        new(BoardOfDirectors, "Ban Giám đốc (BGĐ)", "Toàn trường – Xem Dashboard và dữ liệu tổng hợp"),
        new(AcademicAffairs, "Phòng Quản lý đào tạo (QLĐT)", "Toàn bộ dữ liệu học thuật, kỳ thi, điểm CP và công bố điểm"),
        new(StudentAffairs, "Phòng Quản lý học viên (PQLHV)", "Hồ sơ học viên, lớp/trung đội và chủ nhiệm toàn trường"),
        new(Faculty, "Khoa / Trưởng khoa", "Giảng viên, môn/học phần và xác nhận điểm thành phần thuộc khoa"),
        new(HomeroomTeacher, "Chủ nhiệm lớp/trung đội", "Các lớp quản lý và lớp chuyên đề được phân công"),
        new(Lecturer, "Giảng viên", "Các lớp học phần được phân công giảng dạy"),
        new(Invigilator, "Cán bộ coi thi", "Ca thi và phòng thi được phân công"),
        new(Student, "Học viên", "Dữ liệu cá nhân, lịch thi, điểm, đăng ký thi lại/cải thiện và phúc khảo"),
        new(SystemAdmin, "Quản trị hệ thống (Admin)", "Quản trị tài khoản nhân sự, vai trò hệ thống và cấu hình kỹ thuật")
    ];

    public static string GetDisplayName(string roleCode)
        => Metadata.FirstOrDefault(x => string.Equals(x.Code, roleCode, StringComparison.OrdinalIgnoreCase))?.DisplayName
           ?? roleCode;
}

public static class IdentityEnumLabels
{
    public static string ToVietnamese(this AccountStatus status) => status switch
    {
        AccountStatus.Active => "Đang hoạt động",
        AccountStatus.TemporarilyLocked => "Đang khóa tạm thời",
        AccountStatus.Disabled => "Đã vô hiệu hóa",
        _ => status.ToString()
    };

    public static string ToVietnamese(this AccountCategory category) => category switch
    {
        AccountCategory.Staff => "Cán bộ / Giảng viên",
        AccountCategory.Student => "Học viên",
        AccountCategory.Technical => "Quản trị kỹ thuật",
        _ => category.ToString()
    };

    public static string ToVietnamese(this DataScopeType scopeType) => scopeType switch
    {
        DataScopeType.Institution => "Toàn Học viện",
        DataScopeType.Faculty => "Theo Khoa chuyên môn",
        DataScopeType.Class => "Theo Lớp / Trung đội",
        DataScopeType.CourseOffering => "Theo Lớp học phần",
        DataScopeType.SessionRoom => "Theo Ca / Phòng thi",
        DataScopeType.Self => "Cá nhân",
        _ => scopeType.ToString()
    };
}

public sealed record PermissionDefinition(
    string Code,
    string DisplayName,
    string ModuleGroup,
    string Description);

/// <summary>
/// Centralized strongly-typed permission catalog (04_RBAC_PERMISSION_MATRIX.md Section 5).
/// Never scatter hard-coded role checks across UI components.
/// </summary>
public static class PermissionCatalog
{
    public static class System
    {
        public const string ViewHealth = "System.Health.View";
        public const string ManageBusinessConfig = "System.BusinessConfig.Manage";
    }

    public static class Identity
    {
        public const string ViewAccounts = "Identity.Accounts.View";
        public const string ManageStaffAccounts = "Identity.StaffAccounts.Manage";
        public const string ManageFacultyAccounts = "Identity.FacultyAccounts.Manage";
        public const string CreateStudentAccounts = "Identity.StudentAccounts.Create";
        public const string AssignHomeroomRole = "Identity.HomeroomRole.Assign";
        public const string AssignInvigilatorRole = "Identity.InvigilatorRole.Assign";
        public const string ManageRolesAndPermissions = "Identity.Roles.Manage";
    }

    public static class Personnel
    {
        public const string ViewStudents = "Personnel.Students.View";
        public const string ManageStudents = "Personnel.Students.Manage";
        public const string ViewClasses = "Personnel.Classes.View";
        public const string ManageClasses = "Personnel.Classes.Manage";
        public const string ManageHomeroom = "Personnel.Homeroom.Manage";
        public const string ViewFacultiesAndLecturers = "Personnel.Faculties.View";
        public const string ManageFaculties = "Personnel.Faculties.Manage";
        public const string ManageFacultyLecturers = "Personnel.Lecturers.Manage";
    }

    public static class Academic
    {
        public const string ViewCatalog = "Academic.Catalog.View";
        public const string ManageCatalog = "Academic.Catalog.Manage";
        public const string ManageCourseOfferings = "Academic.CourseOfferings.Manage";
        public const string EditCourseRoster = "Academic.CourseOfferings.EditRoster";
    }

    public static class TeachingSchedule
    {
        public const string View = "Academic.Schedule.View";
        public const string Manage = "Academic.Schedule.Manage";
    }

    public static class ClassJournal
    {
        public const string View = "Academic.Journal.View";
        public const string WriteAndConfirm = "Academic.Journal.WriteConfirm";
        public const string VerifyClass = "Academic.Journal.VerifyClass";
        public const string Reopen = "Academic.Journal.Reopen";
    }

    public static class Attendance
    {
        public const string View = "Academic.Attendance.View";
    }

    public static class Eligibility
    {
        public const string View = "Academic.Eligibility.View";
        public const string Manage = "Academic.Eligibility.Manage";
        public const string Approve = "Academic.Eligibility.Approve";
    }

    public static class Examination
    {
        public const string ViewSchedule = "Examination.Schedule.View";
        public const string ManageExams = "Examination.Exams.Manage";
        public const string ConfirmCandidateList = "Examination.Candidates.Confirm";
        public const string RecordAttendanceAndIncidents = "Examination.Attendance.Record";
        public const string SubmitRetakeOrImprovement = "Examination.Registrations.Submit";
        public const string ApproveRegistrations = "Examination.Registrations.Approve";
    }

    public static class Grades
    {
        public const string ViewGrades = "Grades.View";
        public const string EnterComponentGrades = "Grades.Component.Enter";
        public const string ConfirmComponentGrades = "Grades.Component.Confirm";
        public const string EnterFinalGrades = "Grades.Final.Enter";
        public const string LockOrUnlockGradeSheet = "Grades.Sheet.LockUnlock";
        public const string SubmitAppeal = "Grades.Appeals.Submit";
        public const string ConfirmAppealHomeroom = "Grades.Appeals.ConfirmHomeroom";
        public const string ProcessAppeal = "Grades.Appeals.Process";
    }

    public static class Reporting
    {
        public const string ViewDashboard = "Reporting.Dashboard.View";
        public const string ExportReports = "Reporting.Reports.Export";
    }

    public static class Audit
    {
        public const string ViewOwnHistory = "Audit.Self.View";
        public const string ViewSystemAudit = "Audit.System.View";
    }

    public static readonly IReadOnlyList<PermissionDefinition> AllDefinitions =
    [
        new(System.ViewHealth, "Xem trạng thái kỹ thuật hệ thống", "Hệ thống", "Giám sát SQL Server, SMTP và tiến trình nền"),
        new(System.ManageBusinessConfig, "Quản lý cấu hình nghiệp vụ/hệ thống", "Hệ thống", "Cập nhật tham số cấu hình lưu trong SQL Server"),

        new(Identity.ViewAccounts, "Xem danh sách tài khoản trong phạm vi", "Tài khoản & Phân quyền", "Tra cứu tài khoản thuộc phạm vi đơn vị/lớp được giao"),
        new(Identity.ManageStaffAccounts, "Quản lý tài khoản nhân sự toàn hệ thống", "Tài khoản & Phân quyền", "Tạo, khóa/mở khóa, đặt lại mật khẩu tài khoản cán bộ/nhân sự"),
        new(Identity.ManageFacultyAccounts, "Quản lý tài khoản giảng viên trong Khoa", "Tài khoản & Phân quyền", "Trưởng khoa tạo và gán vai trò giảng viên thuộc khoa mình (FR-IAM-006)"),
        new(Identity.CreateStudentAccounts, "Tạo và quản lý tài khoản học viên", "Tài khoản & Phân quyền", "PQLHV toàn trường hoặc Chủ nhiệm trong phạm vi lớp được giao (FR-IAM-005)"),
        new(Identity.AssignHomeroomRole, "Quản lý vai trò Chủ nhiệm lớp", "Tài khoản & Phân quyền", "PQLHV cấp/thu hồi vai trò và phạm vi lớp cho chủ nhiệm (FR-IAM-006)"),
        new(Identity.AssignInvigilatorRole, "Phân quyền Cán bộ coi thi", "Tài khoản & Phân quyền", "QLĐT cấp quyền cán bộ coi thi trong phạm vi nghiệp vụ (FR-IAM-006)"),
        new(Identity.ManageRolesAndPermissions, "Quản trị ma trận vai trò hệ thống", "Tài khoản & Phân quyền", "Quản trị kỹ thuật danh mục quyền không vi phạm nguyên tắc tách biệt"),

        new(Personnel.ViewStudents, "Xem hồ sơ học viên theo phạm vi", "Nhân sự & Học viên", "Tra cứu thông tin học viên theo Data Scope"),
        new(Personnel.ManageStudents, "Quản lý hồ sơ & trạng thái học viên", "Nhân sự & Học viên", "PQLHV tạo/cập nhật hồ sơ và trạng thái học viên"),
        new(Personnel.ViewClasses, "Xem danh sách lớp & thành viên theo phạm vi", "Nhân sự & Học viên", "Xem danh mục lớp PLATOON/CUSTOM, membership và chủ nhiệm theo Data Scope"),
        new(Personnel.ManageClasses, "Quản lý lớp PLATOON/CUSTOM & membership", "Nhân sự & Học viên", "PQLHV quản lý danh mục lớp và chuyển lớp"),
        new(Personnel.ManageHomeroom, "Phân công chủ nhiệm lớp", "Nhân sự & Học viên", "PQLHV phân công và lưu lịch sử chủ nhiệm"),
        new(Personnel.ViewFacultiesAndLecturers, "Xem thông tin Khoa & Giảng viên", "Nhân sự & Học viên", "Xem danh mục khoa và giảng viên theo phạm vi"),
        new(Personnel.ManageFaculties, "Quản lý danh mục Khoa", "Nhân sự & Học viên", "Tạo và cập nhật danh mục Khoa"),
        new(Personnel.ManageFacultyLecturers, "Quản lý giảng viên thuộc Khoa", "Nhân sự & Học viên", "Khoa quản lý hồ sơ giảng viên của khoa mình"),

        new(Academic.ViewCatalog, "Xem danh mục học thuật & học phần", "Học thuật", "Xem năm học, học kỳ, môn học, học phần theo phạm vi"),
        new(Academic.ManageCatalog, "Quản lý năm học, học kỳ, môn học", "Học thuật", "QLĐT quản lý danh mục học thuật (FR-ACA-001)"),
        new(Academic.ManageCourseOfferings, "Mở và quản lý học phần", "Học thuật", "QLĐT mở Course Offering và phân công giảng viên"),
        new(Academic.EditCourseRoster, "Chỉnh sửa danh sách học viên học phần", "Học thuật", "QLĐT và PQLHV chỉnh sửa snapshot roster có lưu vết (FR-ACA-005)"),

        new(TeachingSchedule.View, "Xem thời khóa biểu & tiến độ tiết học", "Thời khóa biểu & Giảng dạy", "Xem lịch giảng dạy tuần/tháng/học kỳ và thống kê tiến độ số tiết theo phạm vi (FR-TT-001..007)"),
        new(TeachingSchedule.Manage, "Lập và điều chỉnh thời khóa biểu/lịch giảng dạy", "Thời khóa biểu & Giảng dạy", "QLĐT lập lịch dự kiến, lịch bù, học thay, đổi phòng/giảng viên và hủy buổi học (FR-TT-002..008)"),

        new(ClassJournal.View, "Xem sổ đầu bài điện tử & cảnh báo giám sát", "Thời khóa biểu & Giảng dạy", "Xem sổ đầu bài, cảnh báo thiếu sổ/lệch lịch/vượt tiết và xuất báo cáo Excel/PDF theo phạm vi (FR-LOG-001..013)"),
        new(ClassJournal.WriteAndConfirm, "Lập sổ đầu bài, điểm danh và xác nhận buổi dạy", "Thời khóa biểu & Giảng dạy", "Giảng viên lập sổ đầu bài, điểm danh học viên và xác nhận buổi học đã thực hiện (FR-LOG-002..004)"),
        new(ClassJournal.VerifyClass, "Kiểm tra & xác nhận sổ đầu bài cấp quản lý lớp", "Thời khóa biểu & Giảng dạy", "Chủ nhiệm hoặc cán bộ được phân quyền kiểm tra, xác nhận sổ đầu bài theo quy trình (FR-LOG-005)"),
        new(ClassJournal.Reopen, "Mở lại sổ đầu bài đã xác nhận có kiểm soát", "Thời khóa biểu & Giảng dạy", "QLĐT mở lại sổ đầu bài đã xác nhận kèm lý do bắt buộc và bảo toàn phiên bản cũ (FR-LOG-011..012)"),

        new(Attendance.View, "Xem hồ sơ chuyên cần, cảnh báo & thống kê chuyên cần", "Thời khóa biểu & Giảng dạy", "Xem chuyên cần theo học phần, lịch sử điểm danh buổi học, cảnh báo vượt ngưỡng 20% và xuất báo cáo Excel/PDF theo Data Scope (FR-ATT-001..007)"),

        new(Eligibility.View, "Xem biên bản xét tư cách dự thi & bản chốt", "Xét tư cách dự thi", "Xem biên bản xét tư cách dự thi, đối chiếu điều kiện, xem bản chốt bất biến và xuất Excel/PDF theo phạm vi (FR-ELG-001..011)"),
        new(Eligibility.Manage, "Chủ nhiệm lập, tổng hợp và xét lại biên bản tư cách dự thi", "Xét tư cách dự thi", "Chủ nhiệm lớp khởi tạo biên bản, tổng hợp dữ liệu nguồn, ghi chú đối chiếu và lập phiên bản xét lại trong phạm vi lớp được phân công (FR-ELG-001, FR-ELG-009)"),
        new(Eligibility.Approve, "Chủ nhiệm phê duyệt chốt danh sách tư cách dự thi", "Xét tư cách dự thi", "Chủ nhiệm lớp phê duyệt chính thức (1 bước khi đủ dữ liệu) để khóa bản chốt chuyển Phòng QLĐT xếp lịch thi, phòng thi (FR-ELG-004..010)"),

        new(Examination.ViewSchedule, "Xem lịch thi & phòng thi", "Kỳ thi", "Xem lịch thi, SBD, phòng thi theo phạm vi"),
        new(Examination.ManageExams, "Tạo, phân phòng và công bố kỳ thi", "Kỳ thi", "QLĐT điều phối toàn bộ kỳ thi và lịch thi (FR-EX-001)"),
        new(Examination.ConfirmCandidateList, "Xác nhận danh sách dự thi (Ngừng dùng – Đã hợp nhất vào Biên bản tư cách)", "Kỳ thi", "Giữ tương thích ngược Slice 1; nghiệp vụ v1.5 hợp nhất vào Chủ nhiệm phê duyệt biên bản xét tư cách dự thi (FR-EX-015)"),
        new(Examination.RecordAttendanceAndIncidents, "Điểm danh và ghi biên bản ca thi", "Kỳ thi", "Cán bộ coi thi điểm danh, lập biên bản và hoàn thành ca thi (FR-EX-023..024)"),
        new(Examination.SubmitRetakeOrImprovement, "Đăng ký thi lại / thi cải thiện", "Kỳ thi", "Học viên gửi hoặc hủy trước hạn yêu cầu đăng ký thi lại/cải thiện"),
        new(Examination.ApproveRegistrations, "Duyệt đăng ký thi & lập danh sách thi bổ sung", "Kỳ thi", "QLĐT duyệt/từ chối/chuyển đăng ký và lập danh sách thi bổ sung"),

        new(Grades.ViewGrades, "Xem bảng điểm theo phạm vi", "Điểm & Phúc khảo", "Xem điểm thành phần và điểm học phần trong phạm vi được phép"),
        new(Grades.EnterComponentGrades, "Nhập điểm thành phần KTTX/TH/GHP", "Điểm & Phúc khảo", "Giảng viên chính/hỗ trợ nhập và gửi bảng điểm thành phần (FR-GR-002)"),
        new(Grades.ConfirmComponentGrades, "Kiểm tra & xác nhận điểm thành phần", "Điểm & Phúc khảo", "Khoa kiểm tra, xác nhận hoặc trả lại bảng điểm thành phần (FR-GR-004)"),
        new(Grades.EnterFinalGrades, "Nhập điểm CP và các lần thi", "Điểm & Phúc khảo", "QLĐT nhập điểm cuối học phần, thi lại, cải thiện, bổ sung (FR-GR-003)"),
        new(Grades.LockOrUnlockGradeSheet, "Duyệt, khóa/công bố và mở khóa bảng điểm", "Điểm & Phúc khảo", "QLĐT khóa/công bố hoặc mở khóa có lý do (FR-GR-019..020)"),
        new(Grades.SubmitAppeal, "Gửi yêu cầu phúc khảo điểm CP", "Điểm & Phúc khảo", "Học viên gửi đơn phúc khảo điểm cuối học phần (FR-GR-017)"),
        new(Grades.ConfirmAppealHomeroom, "Xác nhận đơn phúc khảo cấp Chủ nhiệm", "Điểm & Phúc khảo", "Chủ nhiệm kiểm tra/xác nhận trước khi chuyển QLĐT (FR-GR-017)"),
        new(Grades.ProcessAppeal, "Tiếp nhận và xử lý kết quả phúc khảo", "Điểm & Phúc khảo", "QLĐT tiếp nhận/từ chối và cập nhật điểm CP phúc khảo (FR-GR-018)"),

        new(Reporting.ViewDashboard, "Xem Dashboard theo vai trò", "Báo cáo & Thống kê", "Truy cập bảng tổng hợp chỉ số KPI theo Data Scope"),
        new(Reporting.ExportReports, "Xem và xuất báo cáo Excel/PDF", "Báo cáo & Thống kê", "Xuất báo cáo trong phạm vi dữ liệu được phân quyền"),

        new(Audit.ViewOwnHistory, "Xem lịch sử hoạt động cá nhân", "Nhật ký & Kiểm toán", "Mọi người dùng xem lịch sử thao tác của chính mình (FR-AUD-003)"),
        new(Audit.ViewSystemAudit, "Tra cứu Audit Log hệ thống theo thẩm quyền", "Nhật ký & Kiểm toán", "Xem nhật ký kiểm toán phục vụ quản trị/tra soát")
    ];

    /// <summary>
    /// Confirmed baseline permissions per role according to 01_SRS.md, 04_RBAC_PERMISSION_MATRIX.md, and DECISIONS.md (OD-001).
    /// </summary>
    public static IReadOnlyList<string> GetDefaultPermissionsForRole(string roleCode) => roleCode switch
    {
        SystemRoles.BoardOfDirectors =>
        [
            Reporting.ViewDashboard,
            Reporting.ExportReports,
            Personnel.ViewStudents,
            Personnel.ViewClasses,
            Personnel.ViewFacultiesAndLecturers,
            Academic.ViewCatalog,
            TeachingSchedule.View,
            ClassJournal.View,
            Attendance.View,
            Eligibility.View,
            Examination.ViewSchedule,
            Grades.ViewGrades,
            Audit.ViewOwnHistory
        ],
        SystemRoles.AcademicAffairs =>
        [
            Reporting.ViewDashboard,
            Reporting.ExportReports,
            System.ViewHealth,
            System.ManageBusinessConfig,
            Identity.ViewAccounts,
            Identity.AssignInvigilatorRole,
            Personnel.ViewStudents,
            Personnel.ViewClasses,
            Personnel.ViewFacultiesAndLecturers,
            Personnel.ManageFaculties,
            Academic.ViewCatalog,
            Academic.ManageCatalog,
            Academic.ManageCourseOfferings,
            Academic.EditCourseRoster,
            TeachingSchedule.View,
            TeachingSchedule.Manage,
            ClassJournal.View,
            ClassJournal.VerifyClass,
            ClassJournal.Reopen,
            Attendance.View,
            Eligibility.View,
            Examination.ViewSchedule,
            Examination.ManageExams,
            Examination.ApproveRegistrations,
            Grades.ViewGrades,
            Grades.EnterFinalGrades,
            Grades.LockOrUnlockGradeSheet,
            Grades.ProcessAppeal,
            Audit.ViewOwnHistory,
            Audit.ViewSystemAudit
        ],
        SystemRoles.StudentAffairs =>
        [
            Reporting.ViewDashboard,
            Reporting.ExportReports,
            Identity.ViewAccounts,
            Identity.CreateStudentAccounts,
            Identity.AssignHomeroomRole,
            Personnel.ViewStudents,
            Personnel.ManageStudents,
            Personnel.ViewClasses,
            Personnel.ManageClasses,
            Personnel.ManageHomeroom,
            Academic.ViewCatalog,
            Academic.EditCourseRoster,
            TeachingSchedule.View,
            ClassJournal.View,
            Attendance.View,
            Eligibility.View,
            Examination.ViewSchedule,
            Grades.ViewGrades,
            Audit.ViewOwnHistory,
            Audit.ViewSystemAudit
        ],
        SystemRoles.Faculty =>
        [
            Reporting.ViewDashboard,
            Reporting.ExportReports,
            Identity.ViewAccounts,
            Identity.ManageFacultyAccounts,
            Personnel.ViewFacultiesAndLecturers,
            Personnel.ManageFacultyLecturers,
            Academic.ViewCatalog,
            TeachingSchedule.View,
            ClassJournal.View,
            Attendance.View,
            Eligibility.View,
            Examination.ViewSchedule,
            Grades.ViewGrades,
            Grades.ConfirmComponentGrades,
            Audit.ViewOwnHistory,
            Audit.ViewSystemAudit
        ],
        SystemRoles.HomeroomTeacher =>
        [
            Reporting.ViewDashboard,
            Reporting.ExportReports,
            Identity.ViewAccounts,
            Identity.CreateStudentAccounts,
            Personnel.ViewStudents,
            Personnel.ViewClasses,
            Academic.ViewCatalog,
            TeachingSchedule.View,
            ClassJournal.View,
            ClassJournal.VerifyClass,
            Attendance.View,
            Eligibility.View,
            Eligibility.Manage,
            Eligibility.Approve,
            Examination.ViewSchedule,
            Examination.ConfirmCandidateList,
            Grades.ViewGrades,
            Grades.ConfirmAppealHomeroom,
            Audit.ViewOwnHistory
        ],
        SystemRoles.Lecturer =>
        [
            Reporting.ViewDashboard,
            Reporting.ExportReports,
            Personnel.ViewStudents,
            Personnel.ViewFacultiesAndLecturers,
            Academic.ViewCatalog,
            TeachingSchedule.View,
            ClassJournal.View,
            ClassJournal.WriteAndConfirm,
            Attendance.View,
            Examination.ViewSchedule,
            Grades.ViewGrades,
            Grades.EnterComponentGrades,
            Audit.ViewOwnHistory
        ],
        SystemRoles.Invigilator =>
        [
            Reporting.ViewDashboard,
            Reporting.ExportReports,
            Personnel.ViewStudents,
            Examination.ViewSchedule,
            Examination.RecordAttendanceAndIncidents,
            Audit.ViewOwnHistory
        ],
        SystemRoles.Student =>
        [
            Reporting.ViewDashboard,
            Reporting.ExportReports,
            Personnel.ViewStudents,
            Academic.ViewCatalog,
            TeachingSchedule.View,
            Attendance.View,
            Examination.ViewSchedule,
            Examination.SubmitRetakeOrImprovement,
            Grades.ViewGrades,
            Grades.SubmitAppeal,
            Audit.ViewOwnHistory
        ],
        SystemRoles.SystemAdmin =>
        [
            System.ViewHealth,
            System.ManageBusinessConfig,
            Identity.ViewAccounts,
            Identity.ManageStaffAccounts,
            Identity.ManageRolesAndPermissions,
            Personnel.ViewFacultiesAndLecturers,
            Personnel.ManageFaculties,
            Audit.ViewOwnHistory,
            Audit.ViewSystemAudit
        ],
        _ => [Audit.ViewOwnHistory]
    };

    /// <summary>
    /// Enforces hard separation-of-duties rules from 04_RBAC_PERMISSION_MATRIX.md Section 4 so sensitive business permissions
    /// can never be granted to forbidden roles even through the Role-Permission admin screen.
    /// </summary>
    public static void ValidateRolePermissionsAssignment(string roleCode, IEnumerable<string> permissionCodes)
    {
        var perms = permissionCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (string.Equals(roleCode, SystemRoles.BoardOfDirectors, StringComparison.OrdinalIgnoreCase))
        {
            Guard.Ensure(
                !perms.Contains(Grades.EnterComponentGrades)
                && !perms.Contains(Grades.EnterFinalGrades)
                && !perms.Contains(Grades.LockOrUnlockGradeSheet)
                && !perms.Contains(Examination.ManageExams)
                && !perms.Contains(TeachingSchedule.Manage)
                && !perms.Contains(ClassJournal.WriteAndConfirm)
                && !perms.Contains(ClassJournal.VerifyClass)
                && !perms.Contains(ClassJournal.Reopen)
                && !perms.Contains(Eligibility.Manage)
                && !perms.Contains(Eligibility.Approve),
                "RBAC_BGD_SEPARATION_OF_DUTIES",
                "Ban Giám đốc (BGĐ) không trực tiếp sửa điểm, duyệt/khóa bảng điểm, điều chỉnh lịch dạy, lập/mở lại sổ đầu bài, lập/phê duyệt biên bản tư cách hoặc quản lý kỳ thi.");
        }

        if (string.Equals(roleCode, SystemRoles.SystemAdmin, StringComparison.OrdinalIgnoreCase))
        {
            Guard.Ensure(
                !perms.Contains(Grades.EnterComponentGrades)
                && !perms.Contains(Grades.EnterFinalGrades)
                && !perms.Contains(Grades.LockOrUnlockGradeSheet)
                && !perms.Contains(Grades.ProcessAppeal)
                && !perms.Contains(Examination.ManageExams)
                && !perms.Contains(TeachingSchedule.Manage)
                && !perms.Contains(ClassJournal.WriteAndConfirm)
                && !perms.Contains(ClassJournal.VerifyClass)
                && !perms.Contains(ClassJournal.Reopen)
                && !perms.Contains(Eligibility.Manage)
                && !perms.Contains(Eligibility.Approve),
                "RBAC_ADMIN_SEPARATION_OF_DUTIES",
                "Admin hệ thống chỉ nắm quyền kỹ thuật, không mặc nhiên được cấp quyền quyết định điểm, lịch dạy, sổ đầu bài, biên bản tư cách dự thi hoặc kỳ thi.");
        }

        if (string.Equals(roleCode, SystemRoles.Invigilator, StringComparison.OrdinalIgnoreCase))
        {
            Guard.Ensure(
                !perms.Contains(Grades.EnterComponentGrades)
                && !perms.Contains(Grades.EnterFinalGrades)
                && !perms.Contains(Grades.LockOrUnlockGradeSheet)
                && !perms.Contains(TeachingSchedule.Manage)
                && !perms.Contains(ClassJournal.WriteAndConfirm)
                && !perms.Contains(ClassJournal.VerifyClass)
                && !perms.Contains(ClassJournal.Reopen)
                && !perms.Contains(Eligibility.Manage)
                && !perms.Contains(Eligibility.Approve),
                "RBAC_INVIGILATOR_NO_GRADE_ENTRY",
                "Cán bộ coi thi chỉ điểm danh và ghi biên bản ca thi, tuyệt đối không có quyền nhập điểm, lập lịch, lập sổ đầu bài hoặc xét duyệt tư cách dự thi.");
        }

        if (string.Equals(roleCode, SystemRoles.Lecturer, StringComparison.OrdinalIgnoreCase))
        {
            Guard.Ensure(
                !perms.Contains(Grades.EnterFinalGrades)
                && !perms.Contains(Grades.LockOrUnlockGradeSheet)
                && !perms.Contains(ClassJournal.Reopen)
                && !perms.Contains(TeachingSchedule.Manage)
                && !perms.Contains(Examination.ManageExams)
                && !perms.Contains(Eligibility.Manage)
                && !perms.Contains(Eligibility.Approve),
                "RBAC_LECTURER_NO_CP_ENTRY",
                "Giảng viên chỉ nhập điểm thành phần và xác nhận buổi dạy, không được nhập điểm CP, khóa bảng điểm, quản lý lịch/kỳ thi, mở lại sổ đầu bài hoặc phê duyệt biên bản tư cách dự thi.");
        }

        if (string.Equals(roleCode, SystemRoles.AcademicAffairs, StringComparison.OrdinalIgnoreCase))
        {
            Guard.Ensure(
                !perms.Contains(Eligibility.Manage)
                && !perms.Contains(Eligibility.Approve),
                "RBAC_QLDT_NO_HOMEROOM_ELIGIBILITY_APPROVAL",
                "Phòng Quản lý đào tạo (QLĐT) chỉ theo dõi biên bản tư cách dự thi và tiếp nhận danh sách đã chốt để tạo phòng thi, ấn định lịch thi; thẩm quyền lập và phê duyệt tư cách dự thi thuộc về Chủ nhiệm lớp được phân công (FR-ELG-004, FR-ELG-006).");
        }

        if (string.Equals(roleCode, SystemRoles.HomeroomTeacher, StringComparison.OrdinalIgnoreCase)
            || string.Equals(roleCode, SystemRoles.StudentAffairs, StringComparison.OrdinalIgnoreCase))
        {
            var isStudentAffairs = string.Equals(roleCode, SystemRoles.StudentAffairs, StringComparison.OrdinalIgnoreCase);
            Guard.Ensure(
                !perms.Contains(Grades.EnterComponentGrades)
                && !perms.Contains(Grades.EnterFinalGrades)
                && !perms.Contains(Grades.LockOrUnlockGradeSheet)
                && !perms.Contains(ClassJournal.WriteAndConfirm)
                && !perms.Contains(ClassJournal.Reopen)
                && !perms.Contains(TeachingSchedule.Manage)
                && !perms.Contains(Examination.ManageExams)
                && (!isStudentAffairs || (!perms.Contains(Eligibility.Manage) && !perms.Contains(Eligibility.Approve))),
                "RBAC_STUDENT_AFFAIRS_NO_GRADE_EDIT",
                "PQLHV và Chủ nhiệm không có quyền trực tiếp nhập/khóa điểm, lập sổ đầu bài giảng viên hoặc quản lý lịch/kỳ thi; riêng PQLHV không lập/duyệt biên bản tư cách thay Chủ nhiệm lớp (FR-EX-015).");
        }

        if (string.Equals(roleCode, SystemRoles.Faculty, StringComparison.OrdinalIgnoreCase))
        {
            Guard.Ensure(
                !perms.Contains(Grades.LockOrUnlockGradeSheet)
                && !perms.Contains(Grades.EnterFinalGrades)
                && !perms.Contains(TeachingSchedule.Manage)
                && !perms.Contains(ClassJournal.WriteAndConfirm)
                && !perms.Contains(ClassJournal.Reopen)
                && !perms.Contains(Examination.ManageExams)
                && !perms.Contains(Eligibility.Manage)
                && !perms.Contains(Eligibility.Approve),
                "RBAC_FACULTY_NO_SHEET_UNLOCK",
                "Khoa chỉ xác nhận điểm thành phần, không tự mở khóa bảng điểm, nhập điểm CP, quản lý lịch/kỳ thi, lập/mở lại sổ đầu bài hoặc lập/duyệt biên bản tư cách dự thi.");
        }

        if (string.Equals(roleCode, SystemRoles.Student, StringComparison.OrdinalIgnoreCase))
        {
            var allowedForStudent = GetDefaultPermissionsForRole(SystemRoles.Student)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            Guard.Ensure(
                perms.All(allowedForStudent.Contains),
                "RBAC_STUDENT_LEAST_PRIVILEGE",
                "Vai trò Học viên không được phép gán các quyền quản trị hoặc tác nghiệp của cán bộ.");
        }
    }
}
