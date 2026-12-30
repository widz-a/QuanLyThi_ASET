namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Lifecycle status of a Course Offering's Teaching Schedule header (SRS FR-TT-001..005).
/// </summary>
public enum TeachingScheduleStatus
{
    Draft = 1,
    Published = 2,
    Archived = 3
}

/// <summary>
/// Distinguishes regular planned lessons from make-up, substitute, and rescheduled lessons (SRS FR-TT-004).
/// </summary>
public enum ScheduledLessonKind
{
    Regular = 1,
    MakeUp = 2,
    Substitute = 3,
    Rescheduled = 4
}

/// <summary>
/// Operational status of a single ScheduledLesson slot (SRS FR-TT-004..006).
/// Cancelled and RescheduledOut slots remain in history and no longer occupy room/lecturer/class capacity.
/// </summary>
public enum ScheduledLessonStatus
{
    Draft = 1,
    Scheduled = 2,
    RescheduledOut = 3,
    Cancelled = 4
}

/// <summary>
/// Classification of every immutable ScheduleChangeHistory event (SRS FR-TT-008).
/// </summary>
public enum ScheduleChangeType
{
    ScheduleCreated = 1,
    SchedulePublished = 2,
    LessonCreated = 3,
    TimeAdjusted = 4,
    RoomChanged = 5,
    LecturerChanged = 6,
    SubstituteScheduled = 7,
    LessonCancelled = 8,
    MakeUpScheduled = 9
}

/// <summary>
/// Dimension of a detected timetable conflict (SRS FR-TT-005).
/// </summary>
public enum ScheduleConflictKind
{
    LecturerConflict = 1,
    ClassConflict = 2,
    CrossClassStudentRosterConflict = 3,
    RoomConflict = 4
}

/// <summary>
/// Calendar viewing granularity for the Teaching Schedule UI (SRS FR-TT-001).
/// </summary>
public enum ScheduleCalendarViewMode
{
    Week = 1,
    Month = 2,
    Semester = 3
}

public static class TeachingScheduleEnumLabels
{
    public static string ToVietnamese(this TeachingScheduleStatus status) => status switch
    {
        TeachingScheduleStatus.Draft => "Bản nháp",
        TeachingScheduleStatus.Published => "Đã công bố",
        TeachingScheduleStatus.Archived => "Đã lưu trữ",
        _ => status.ToString()
    };

    public static string ToVietnamese(this ScheduledLessonKind kind) => kind switch
    {
        ScheduledLessonKind.Regular => "Lịch thường",
        ScheduledLessonKind.MakeUp => "Học bù",
        ScheduledLessonKind.Substitute => "Dạy thay",
        ScheduledLessonKind.Rescheduled => "Dời lịch",
        _ => kind.ToString()
    };

    public static string ToVietnamese(this ScheduledLessonStatus status) => status switch
    {
        ScheduledLessonStatus.Draft => "Dự thảo",
        ScheduledLessonStatus.Scheduled => "Đã xếp lịch",
        ScheduledLessonStatus.RescheduledOut => "Đã chuyển sang buổi khác",
        ScheduledLessonStatus.Cancelled => "Nghỉ / Đã hủy buổi",
        _ => status.ToString()
    };

    public static string ToVietnamese(this ScheduleChangeType type) => type switch
    {
        ScheduleChangeType.ScheduleCreated => "Khởi tạo kế hoạch lịch",
        ScheduleChangeType.SchedulePublished => "Công bố thời khóa biểu",
        ScheduleChangeType.LessonCreated => "Thêm buổi học dự kiến",
        ScheduleChangeType.TimeAdjusted => "Điều chỉnh ngày/tiết học",
        ScheduleChangeType.RoomChanged => "Đổi phòng/địa điểm học",
        ScheduleChangeType.LecturerChanged => "Đổi giảng viên buổi học",
        ScheduleChangeType.SubstituteScheduled => "Phân công dạy thay",
        ScheduleChangeType.LessonCancelled => "Báo nghỉ / Hủy buổi học",
        ScheduleChangeType.MakeUpScheduled => "Xếp lịch học bù",
        _ => type.ToString()
    };

    public static string ToVietnamese(this ScheduleConflictKind kind) => kind switch
    {
        ScheduleConflictKind.LecturerConflict => "Trùng lịch Giảng viên",
        ScheduleConflictKind.ClassConflict => "Trùng lịch Lớp học",
        ScheduleConflictKind.CrossClassStudentRosterConflict => "Trùng lịch Học viên liên lớp (PLATOON/CUSTOM)",
        ScheduleConflictKind.RoomConflict => "Trùng Phòng / Địa điểm học",
        _ => kind.ToString()
    };
}
