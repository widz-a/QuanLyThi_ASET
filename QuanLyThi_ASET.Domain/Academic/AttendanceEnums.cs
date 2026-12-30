namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Categorizes the attendance risk / warning level of a student in a Course Offering (SRS FR-ATT-005, FR-ATT-007, DEC-ADR-017).
/// </summary>
public enum AttendanceWarningLevel
{
    /// <summary>
    /// TotalPlannedPeriods &gt; 0 and absence rate is safely below the approaching warning band (&lt; 75% of MaxAllowedAbsenceRate, i.e. &lt; 15% when max is 20%).
    /// </summary>
    Normal = 1,

    /// <summary>
    /// TotalPlannedPeriods &gt; 0 and absence rate is approaching or right at the limit (between 75% and 100% of MaxAllowedAbsenceRate, e.g. 15%..20% inclusive).
    /// Student is still eligible by attendance (including exact 20%), but flagged for proactive monitoring.
    /// </summary>
    ApproachingThreshold = 2,

    /// <summary>
    /// TotalPlannedPeriods &gt; 0 and absence rate exceeds MaxAllowedAbsenceRate (&gt; 20%) -> Ineligible for exam by attendance.
    /// </summary>
    ExceededIneligible = 3,

    /// <summary>
    /// TotalPlannedPeriods is missing or &lt;= 0 -> Cannot determine eligibility until planned periods are configured.
    /// </summary>
    MissingPlannedPeriods = 4
}

/// <summary>
/// Monitoring alert categories surfaced in Slice 3C Attendance Monitoring (SRS FR-ATT-005, FR-ATT-007).
/// </summary>
public enum AttendanceAlertKind
{
    /// <summary>
    /// Student's absence rate exceeds 20% of TotalPlannedPeriods -> Ineligible for exam.
    /// </summary>
    ExceededLimitIneligible = 1,

    /// <summary>
    /// Student's absence rate has reached 75%..100% of the allowed limit (e.g. 15%..20% inclusive).
    /// </summary>
    ApproachingLimitWarning = 2,

    /// <summary>
    /// Student has one or more confirmed unexcused absent periods.
    /// </summary>
    UnexcusedAbsenceDetected = 3,

    /// <summary>
    /// Course Offering has active students or sessions but TotalPlannedPeriods is 0 / missing.
    /// </summary>
    MissingPlannedPeriodsForOffering = 4
}

/// <summary>
/// Aggregation dimensions for institutional / faculty / class attendance statistics (SRS FR-ATT-004).
/// </summary>
public enum AttendanceStatisticsGroupBy
{
    ByCourseOffering = 1,
    ByClassOrPlatoon = 2,
    ByFaculty = 3
}

/// <summary>
/// Export formats supported for Attendance Summary &amp; Statistics reports.
/// </summary>
public enum AttendanceReportExportFormat
{
    ExcelXlsx = 1,
    Pdf = 2
}

public static class AttendanceEnumExtensions
{
    public static string ToVietnamese(this AttendanceEligibilityOutcome outcome) => outcome switch
    {
        AttendanceEligibilityOutcome.Eligible => "Đạt ĐK chuyên cần (<= 20%)",
        AttendanceEligibilityOutcome.Ineligible => "Không đủ ĐK (> 20%)",
        AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods => "Chờ bổ sung tiết KH",
        _ => outcome.ToString()
    };

    public static string ToVietnamese(this AttendanceWarningLevel level) => level switch
    {
        AttendanceWarningLevel.Normal => "Bình thường",
        AttendanceWarningLevel.ApproachingThreshold => "Cận ngưỡng (15%–20%)",
        AttendanceWarningLevel.ExceededIneligible => "Vượt ngưỡng (> 20%)",
        AttendanceWarningLevel.MissingPlannedPeriods => "Thiếu tiết kế hoạch",
        _ => level.ToString()
    };

    public static string ToVietnamese(this AttendanceAlertKind kind) => kind switch
    {
        AttendanceAlertKind.ExceededLimitIneligible => "Vượt ngưỡng vắng > 20% (Cấm thi)",
        AttendanceAlertKind.ApproachingLimitWarning => "Tiệm cận ngưỡng vắng (15%–20%)",
        AttendanceAlertKind.UnexcusedAbsenceDetected => "Có tiết vắng không lý do",
        AttendanceAlertKind.MissingPlannedPeriodsForOffering => "Chưa xác lập tổng tiết kế hoạch",
        _ => kind.ToString()
    };

    public static string ToVietnamese(this AttendanceStatisticsGroupBy groupBy) => groupBy switch
    {
        AttendanceStatisticsGroupBy.ByCourseOffering => "Theo Học phần",
        AttendanceStatisticsGroupBy.ByClassOrPlatoon => "Theo Lớp / Trung đội",
        AttendanceStatisticsGroupBy.ByFaculty => "Theo Khoa chuyên môn",
        _ => groupBy.ToString()
    };
}
