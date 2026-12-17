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
