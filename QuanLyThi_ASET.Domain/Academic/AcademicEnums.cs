namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Confirmed Course Offering lifecycle states (SRS FR-ACA-008).
/// </summary>
public enum CourseOfferingStatus
{
    Draft = 1,
    Open = 2,
    Teaching = 3,
    Examination = 4,
    Finalizing = 5,
    Completed = 6,
    Closed = 7
}

/// <summary>
/// Lecturer role within a Course Offering: exactly ONE Main Lecturer and zero or more Supporting Lecturers (SRS FR-ACA-003).
/// </summary>
public enum LecturerAssignmentRole
{
    Main = 1,
    Supporting = 2
}

/// <summary>
/// Student membership state within a Course Offering's snapshot roster (SRS FR-ACA-004..006).
/// Removed students remain in the table with EnrollmentStatus = Removed so history is never physically deleted.
/// </summary>
public enum RosterEnrollmentStatus
{
    Active = 1,
    Removed = 2
}

/// <summary>
/// Per-student completion tracking within a Course Offering (SRS FR-ACA-009).
/// A Course Offering may reach Completed/Published even while individual students remain IncompleteDebt.
/// </summary>
public enum StudentCourseCompletionStatus
{
    InProgress = 1,
    CompletedPassed = 2,
    CompletedFailed = 3,
    IncompleteDebt = 4,
    Withdrawn = 5
}

/// <summary>
/// Action classification for immutable CourseOfferingRosterHistory entries (SRS FR-ACA-005).
/// </summary>
public enum RosterChangeActionType
{
    SnapshotInitialized = 1,
    StudentAdded = 2,
    StudentRemoved = 3,
    StudentReinstated = 4
}

public static class AcademicEnumLabels
{
    public static string ToVietnamese(this CourseOfferingStatus status) => status switch
    {
        CourseOfferingStatus.Draft => "Bản nháp (DRAFT)",
        CourseOfferingStatus.Open => "Đang mở (OPEN)",
        CourseOfferingStatus.Teaching => "Đang giảng dạy (TEACHING)",
        CourseOfferingStatus.Examination => "Đang tổ chức thi (EXAMINATION)",
        CourseOfferingStatus.Finalizing => "Đang hoàn thiện điểm (FINALIZING)",
        CourseOfferingStatus.Completed => "Đã hoàn thành / Công bố (COMPLETED)",
        CourseOfferingStatus.Closed => "Đã đóng (CLOSED)",
        _ => status.ToString()
    };

    public static string ToVietnamese(this LecturerAssignmentRole role) => role switch
    {
        LecturerAssignmentRole.Main => "Giảng viên chính",
        LecturerAssignmentRole.Supporting => "Giảng viên hỗ trợ",
        _ => role.ToString()
    };

    public static string ToVietnamese(this RosterEnrollmentStatus status) => status switch
    {
        RosterEnrollmentStatus.Active => "Trong danh sách",
        RosterEnrollmentStatus.Removed => "Đã rút khỏi học phần",
        _ => status.ToString()
    };

    public static string ToVietnamese(this StudentCourseCompletionStatus status) => status switch
    {
        StudentCourseCompletionStatus.InProgress => "Đang học",
        StudentCourseCompletionStatus.CompletedPassed => "Đã hoàn thành (Đạt)",
        StudentCourseCompletionStatus.CompletedFailed => "Không đạt (Học lại)",
        StudentCourseCompletionStatus.IncompleteDebt => "Còn nợ điểm",
        StudentCourseCompletionStatus.Withdrawn => "Đã rút tên",
        _ => status.ToString()
    };

    public static string ToVietnamese(this RosterChangeActionType action) => action switch
    {
        RosterChangeActionType.SnapshotInitialized => "Chụp danh sách lớp ban đầu",
        RosterChangeActionType.StudentAdded => "Bổ sung học viên vào roster",
        RosterChangeActionType.StudentRemoved => "Rút học viên khỏi roster",
        RosterChangeActionType.StudentReinstated => "Khôi phục học viên vào roster",
        _ => action.ToString()
    };
}
