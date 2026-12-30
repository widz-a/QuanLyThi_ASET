namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Origin classification of an ActualLesson, distinguishing scheduled timetable execution
/// from unscheduled make-up or authorized ad-hoc sessions without generating fake ScheduledLessons (SRS FR-TT-009, FR-TT-010).
/// </summary>
public enum ActualLessonOriginType
{
    ScheduledSlot = 1,
    UnscheduledMakeUp = 2,
    AuthorizedAdHoc = 3
}

/// <summary>
/// Degree of lesson content completion recorded in the Electronic Class Journal (SRS FR-LOG-003).
/// </summary>
public enum LessonContentCompletionStatus
{
    Completed = 1,
    PartiallyCompleted = 2,
    DeferredOrAdjusted = 3
}

/// <summary>
/// Confirmation and controlled-reopen lifecycle states of an ElectronicClassJournal (SRS FR-LOG-004, FR-LOG-005, FR-LOG-011, FR-LOG-012).
/// </summary>
public enum ClassJournalStatus
{
    Draft = 1,
    LecturerConfirmed = 2,
    ClassManagerVerified = 3,
    Reopened = 4
}

/// <summary>
/// Milestone at which an immutable ClassJournalVersionSnapshot was captured (SRS FR-LOG-012).
/// </summary>
public enum ClassJournalSnapshotStage
{
    LecturerConfirmed = 1,
    ClassManagerVerified = 2
}

/// <summary>
/// Append-only workflow event classification for ElectronicClassJournal audit history (SRS FR-LOG-012).
/// </summary>
public enum ClassJournalEventType
{
    Created = 1,
    DraftUpdated = 2,
    LecturerConfirmed = 3,
    ClassManagerVerified = 4,
    Reopened = 5,
    UpdatedAfterReopen = 6,
    DraftDeleted = 7
}

/// <summary>
/// Per-student attendance status within an actual teaching session's ElectronicClassJournal (SRS FR-LOG-002, FR-ATT-002, FR-ATT-003).
/// Kept distinct from Examination.AttendanceStatus to preserve clean module boundaries.
/// </summary>
public enum LessonAttendanceStatus
{
    Present = 1,
    ExcusedAbsence = 2,
    UnexcusedAbsence = 3
}

/// <summary>
/// Monitoring alert categories surfaced to QLĐT and authorized supervisors (SRS FR-LOG-006..010).
/// </summary>
public enum ClassJournalAlertKind
{
    MissingJournalForPastSchedule = 1,
    UnconfirmedJournal = 2,
    ScheduleDiscrepancy = 3,
    ExcessivePeriodVariance = 4
}

public static class ClassJournalEnumLabels
{
    public static string ToVietnamese(this ActualLessonOriginType origin) => origin switch
    {
        ActualLessonOriginType.ScheduledSlot => "Theo lịch dự kiến",
        ActualLessonOriginType.UnscheduledMakeUp => "Học bù phát sinh ngoài TKB",
        ActualLessonOriginType.AuthorizedAdHoc => "Buổi học phát sinh theo quy trình",
        _ => origin.ToString()
    };

    public static string ToVietnamese(this LessonContentCompletionStatus status) => status switch
    {
        LessonContentCompletionStatus.Completed => "Hoàn thành đầy đủ",
        LessonContentCompletionStatus.PartiallyCompleted => "Hoàn thành một phần",
        LessonContentCompletionStatus.DeferredOrAdjusted => "Điều chỉnh / Chuyển buổi sau",
        _ => status.ToString()
    };

    public static string ToVietnamese(this ClassJournalStatus status) => status switch
    {
        ClassJournalStatus.Draft => "Bản nháp (Chưa xác nhận)",
        ClassJournalStatus.LecturerConfirmed => "Giảng viên đã xác nhận",
        ClassJournalStatus.ClassManagerVerified => "Quản lý lớp đã kiểm tra",
        ClassJournalStatus.Reopened => "Đã mở lại chờ sửa",
        _ => status.ToString()
    };

    public static string ToVietnamese(this ClassJournalSnapshotStage stage) => stage switch
    {
        ClassJournalSnapshotStage.LecturerConfirmed => "Giảng viên xác nhận",
        ClassJournalSnapshotStage.ClassManagerVerified => "Quản lý lớp kiểm tra",
        _ => stage.ToString()
    };

    public static string ToVietnamese(this ClassJournalEventType type) => type switch
    {
        ClassJournalEventType.Created => "Khởi tạo sổ đầu bài",
        ClassJournalEventType.DraftUpdated => "Cập nhật bản nháp",
        ClassJournalEventType.LecturerConfirmed => "Giảng viên xác nhận buổi dạy",
        ClassJournalEventType.ClassManagerVerified => "Quản lý lớp xác nhận kiểm tra",
        ClassJournalEventType.Reopened => "QLĐT mở lại sổ đầu bài",
        ClassJournalEventType.UpdatedAfterReopen => "Chỉnh sửa sau khi mở lại",
        ClassJournalEventType.DraftDeleted => "Xóa bản nháp chưa xác nhận",
        _ => type.ToString()
    };

    public static string ToVietnamese(this LessonAttendanceStatus status) => status switch
    {
        LessonAttendanceStatus.Present => "Có mặt",
        LessonAttendanceStatus.ExcusedAbsence => "Vắng có lý do",
        LessonAttendanceStatus.UnexcusedAbsence => "Vắng không lý do",
        _ => status.ToString()
    };

    public static string ToVietnamese(this ClassJournalAlertKind kind) => kind switch
    {
        ClassJournalAlertKind.MissingJournalForPastSchedule => "Thiếu sổ đầu bài (Quá ngày lịch dự kiến)",
        ClassJournalAlertKind.UnconfirmedJournal => "Chưa xác nhận Giảng viên",
        ClassJournalAlertKind.ScheduleDiscrepancy => "Khác biệt so với lịch dự kiến",
        ClassJournalAlertKind.ExcessivePeriodVariance => "Vượt giới hạn số tiết hợp lý",
        _ => kind.ToString()
    };
}
