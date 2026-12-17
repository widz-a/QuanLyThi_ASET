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
}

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
        public const string ManageStaffAccounts = "Identity.StaffAccounts.Manage";
        public const string CreateStudentAccounts = "Identity.StudentAccounts.Create";
        public const string ManageRolesAndPermissions = "Identity.Roles.Manage";
    }

    public static class Personnel
    {
        public const string ViewStudents = "Personnel.Students.View";
        public const string ManageStudents = "Personnel.Students.Manage";
        public const string ManageClasses = "Personnel.Classes.Manage";
        public const string ManageHomeroom = "Personnel.Homeroom.Manage";
        public const string ManageFacultyLecturers = "Personnel.Lecturers.Manage";
    }

    public static class Academic
    {
        public const string ViewCatalog = "Academic.Catalog.View";
        public const string ManageCatalog = "Academic.Catalog.Manage";
        public const string ManageCourseOfferings = "Academic.CourseOfferings.Manage";
        public const string EditCourseRoster = "Academic.CourseOfferings.EditRoster";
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
}
