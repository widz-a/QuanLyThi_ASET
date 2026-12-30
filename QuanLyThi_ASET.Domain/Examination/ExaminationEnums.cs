namespace QuanLyThi_ASET.Domain.Examination;

/// <summary>
/// Confirmed examination types (SRS FR-EX-003; graduation exams are strictly out of scope).
/// </summary>
public enum ExamType
{
    EndOfCourse = 1,
    Improvement = 2,
    Retake = 3,
    Supplementary = 4
}

/// <summary>
/// Confirmed examination formats (SRS FR-EX-004, FR-EX-005).
/// </summary>
public enum ExamFormat
{
    Written = 1,
    Practical = 2,
    Oral = 3,
    Essay = 4,
    MajorProject = 5,
    Combined = 6
}

public static class ExamFormatExtensions
{
    /// <summary>
    /// Per FR-EX-005: Essay (Tiểu luận) does not require a physical room; MajorProject (BTL) and others do.
    /// </summary>
    public static bool RequiresPhysicalRoom(this ExamFormat format) => format != ExamFormat.Essay;

    /// <summary>
    /// Per FR-EX-013: Oral exams require at least one lecturer from the teaching faculty present in each room.
    /// </summary>
    public static bool RequiresFacultyLecturerPresence(this ExamFormat format) => format == ExamFormat.Oral;
}

/// <summary>
/// Confirmed exam lifecycle states (SOURCE_REQUIREMENTS Section 5.11).
/// </summary>
public enum ExamStatus
{
    Draft = 1,
    Published = 2,
    InProgress = 3,
    Completed = 4,
    Locked = 5
}

/// <summary>
/// Confirmed attendance statuses recorded by invigilators (SRS FR-EX-023, FR-EX-025).
/// Unexcused absence NEVER automatically assigns CP = 0.
/// </summary>
public enum AttendanceStatus
{
    Present = 1,
    ExcusedAbsence = 2,
    UnexcusedAbsence = 3
}

/// <summary>
/// Candidate participation state within a SubjectExam (SRS FR-EX-015..020, DEC-ADR-020 #3).
/// When a student loses eligibility before or after exam start, they are removed in-place without shifting remaining SBDs.
/// </summary>
public enum ExamCandidateStatus
{
    EligibleActive = 1,
    RemovedIneligible = 2
}

/// <summary>
/// Official upstream source from which an <see cref="ExamCandidate"/> was populated (FR-ELG-010, FR-EX-015, FR-REG-001..006).
/// </summary>
public enum ExamCandidateSourceType
{
    HomeroomApprovalSnapshot = 1,
    ApprovedRetakeOrImprovementRegistration = 2,
    SupplementaryExcusedAbsenceList = 3
}

/// <summary>
/// Categories of immutable schedule &amp; candidate lifecycle changes recorded in [Examination].[ExamScheduleChangeHistories]
/// (SRS FR-EX-019..022).
/// </summary>
public enum ExamScheduleChangeType
{
    ExamCreated = 1,
    SubjectExamAdded = 2,
    SessionAndRoomsAllocated = 3,
    InvigilatorsUpdated = 4,
    RequiredLecturersUpdated = 5,
    ExamPublished = 6,
    PostPublishScheduleAdjusted = 7,
    ExamStartedInProgress = 8,
    CandidateRemovedIneligible = 9,
    CandidateSynchronizedAdded = 10,
    ExamCancelled = 11
}

/// <summary>
/// In-memory export formats for Examination schedules and room candidate rosters (SRS FR-REP-002, DEC-ADR-015).
/// </summary>
public enum ExamExportFormat
{
    ExcelXlsx = 1,
    Pdf = 2
}

public static class ExaminationEnumLabels
{
    public static string ToVietnamese(this ExamType type) => type switch
    {
        ExamType.EndOfCourse => "Thi kết thúc học phần",
        ExamType.Improvement => "Thi cải thiện điểm",
        ExamType.Retake => "Thi lại kết thúc học phần",
        ExamType.Supplementary => "Thi bổ sung (vắng có lý do)",
        _ => type.ToString()
    };

    public static string ToVietnamese(this ExamFormat format) => format switch
    {
        ExamFormat.Written => "Tự luận",
        ExamFormat.Practical => "Thực hành",
        ExamFormat.Oral => "Vấn đáp",
        ExamFormat.Essay => "Tiểu luận (không dùng phòng thi)",
        ExamFormat.MajorProject => "Bài tập lớn",
        ExamFormat.Combined => "Kết hợp (dùng chung phòng thi)",
        _ => format.ToString()
    };

    public static string ToVietnamese(this ExamStatus status) => status switch
    {
        ExamStatus.Draft => "Bản nháp đang lập lịch",
        ExamStatus.Published => "Đã công bố lịch thi",
        ExamStatus.InProgress => "Đang tổ chức thi",
        ExamStatus.Completed => "Đã hoàn thành ca thi",
        ExamStatus.Locked => "Đã khóa kỳ thi",
        _ => status.ToString()
    };

    public static string ToVietnamese(this AttendanceStatus status) => status switch
    {
        AttendanceStatus.Present => "Có mặt dự thi",
        AttendanceStatus.ExcusedAbsence => "Vắng có lý do",
        AttendanceStatus.UnexcusedAbsence => "Vắng không lý do",
        _ => status.ToString()
    };

    public static string ToVietnamese(this ExamCandidateStatus status) => status switch
    {
        ExamCandidateStatus.EligibleActive => "Đủ điều kiện dự thi",
        ExamCandidateStatus.RemovedIneligible => "Đã rút do mất điều kiện dự thi",
        _ => status.ToString()
    };

    public static string ToVietnamese(this ExamCandidateSourceType source) => source switch
    {
        ExamCandidateSourceType.HomeroomApprovalSnapshot => "Biên bản tư cách dự thi Chủ nhiệm đã duyệt",
        ExamCandidateSourceType.ApprovedRetakeOrImprovementRegistration => "Đăng ký thi lại / cải thiện đã duyệt",
        ExamCandidateSourceType.SupplementaryExcusedAbsenceList => "Danh sách thi bổ sung (vắng có lý do)",
        _ => source.ToString()
    };

    public static string ToVietnamese(this ExamScheduleChangeType type) => type switch
    {
        ExamScheduleChangeType.ExamCreated => "Khởi tạo kỳ thi",
        ExamScheduleChangeType.SubjectExamAdded => "Đưa môn học phần vào kỳ thi & cấp SBD",
        ExamScheduleChangeType.SessionAndRoomsAllocated => "Xếp ca thi & phân phòng tự động",
        ExamScheduleChangeType.InvigilatorsUpdated => "Phân công cán bộ coi thi",
        ExamScheduleChangeType.RequiredLecturersUpdated => "Phân công giảng viên dự thi vấn đáp",
        ExamScheduleChangeType.ExamPublished => "Công bố chính thức lịch thi",
        ExamScheduleChangeType.PostPublishScheduleAdjusted => "Điều chỉnh lịch / phòng / cán bộ coi thi sau công bố",
        ExamScheduleChangeType.ExamStartedInProgress => "Chuyển kỳ thi sang trạng thái Đang diễn ra",
        ExamScheduleChangeType.CandidateRemovedIneligible => "Tự động loại tại chỗ thí sinh mất điều kiện",
        ExamScheduleChangeType.CandidateSynchronizedAdded => "Đồng bộ bổ sung thí sinh đủ điều kiện mới",
        ExamScheduleChangeType.ExamCancelled => "Hủy kỳ thi",
        _ => type.ToString()
    };
}
