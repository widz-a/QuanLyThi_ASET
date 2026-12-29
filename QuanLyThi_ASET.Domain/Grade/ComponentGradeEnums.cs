namespace QuanLyThi_ASET.Domain.Grade;

/// <summary>
/// Lifecycle status of a Course Offering's Component Grade Sheet ([Grade].[GradeSheets])
/// (SRS FR-GR-001..006, FR-GR-022, DEC-ADR-019, DEC-ADR-020).
/// </summary>
public enum ComponentGradeSheetStatus
{
    Draft = 1,
    SubmittedToFaculty = 2,
    FacultyReturned = 3,
    FacultyConfirmed = 4,
    PartiallyReopenedForCorrection = 5
}

/// <summary>
/// Controlled 3-party workflow status for post-confirmation component grade correction requests
/// (Lecturer -> Faculty -> QLĐT -> Lecturer edit -> Faculty re-confirm) (SRS FR-GR-005, DEC-ADR-020 #1).
/// </summary>
public enum GradeCorrectionRequestStatus
{
    PendingFacultyReview = 1,
    RejectedByFaculty = 2,
    PendingQldtReopen = 3,
    RejectedByQldt = 4,
    ReopenedForLecturerEdit = 5,
    ResubmittedToFaculty = 6,
    Completed = 7
}

/// <summary>
/// Identifies which grade column changed in [Grade].[GradeChangeHistories] (SRS FR-GR-006).
/// </summary>
public enum GradeChangeComponentType
{
    RegularKttx = 1,
    PracticeTh = 2,
    MidtermGhp = 3,
    ComponentAverageBp = 4
}

/// <summary>
/// Export formats for Component Grade Sheets (SRS Section 6, FR-REP-002).
/// </summary>
public enum ComponentGradeExportFormat
{
    ExcelXlsx = 1,
    Pdf = 2
}

public static class ComponentGradeEnumLabels
{
    public static string ToVietnamese(this ComponentGradeSheetStatus status) => status switch
    {
        ComponentGradeSheetStatus.Draft => "Bản nháp đang nhập",
        ComponentGradeSheetStatus.SubmittedToFaculty => "Chờ Khoa xác nhận",
        ComponentGradeSheetStatus.FacultyReturned => "Khoa trả lại chỉnh sửa",
        ComponentGradeSheetStatus.FacultyConfirmed => "Khoa đã xác nhận",
        ComponentGradeSheetStatus.PartiallyReopenedForCorrection => "Đang mở sửa điểm theo phiếu",
        _ => status.ToString()
    };

    public static string ToVietnamese(this GradeCorrectionRequestStatus status) => status switch
    {
        GradeCorrectionRequestStatus.PendingFacultyReview => "Chờ Khoa xem xét",
        GradeCorrectionRequestStatus.RejectedByFaculty => "Khoa từ chối yêu cầu",
        GradeCorrectionRequestStatus.PendingQldtReopen => "Khoa đồng ý – Chờ Phòng QLĐT mở khóa",
        GradeCorrectionRequestStatus.RejectedByQldt => "Phòng QLĐT từ chối mở khóa",
        GradeCorrectionRequestStatus.ReopenedForLecturerEdit => "Đã mở khóa – Chờ Giảng viên sửa điểm",
        GradeCorrectionRequestStatus.ResubmittedToFaculty => "Đã sửa điểm – Chờ Khoa xác nhận lại",
        GradeCorrectionRequestStatus.Completed => "Đã hoàn tất xác nhận lại",
        _ => status.ToString()
    };

    public static string ToVietnamese(this GradeChangeComponentType type) => type switch
    {
        GradeChangeComponentType.RegularKttx => "Điểm kiểm tra thường xuyên (KTTX)",
        GradeChangeComponentType.PracticeTh => "Điểm thực hành (TH)",
        GradeChangeComponentType.MidtermGhp => "Điểm giữa học phần (GHP)",
        GradeChangeComponentType.ComponentAverageBp => "Điểm bộ phận (BP)",
        _ => type.ToString()
    };
}
