using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Persisted per-(CourseOfferingId, StudentId) attendance summary projection entity (SRS FR-ATT-001..007, DEC-ADR-017).
/// Strictly synchronized inside transactions from confirmed ElectronicClassJournals / AttendanceRecords and Slice 3A TeachingSchedule
/// via <see cref="AttendanceEligibilityEvaluator"/>. Exposes ZERO manual period-override mutators so no second attendance data entry source can exist (FR-ATT-002).
/// </summary>
public sealed class StudentCourseAttendanceSummary : AuditableEntity, IConcurrencyTracked
{
    /// <summary>
    /// Ratio of MaxAllowedAbsenceRate at which proactive "ApproachingThreshold" warning activates (0.75 * 20% = 15%).
    /// </summary>
    public const decimal ApproachingThresholdRatio = 0.75m;

    private StudentCourseAttendanceSummary()
    {
    }

    public Guid CourseOfferingId { get; private set; }
    public Guid ClassId { get; private set; }
    public Guid StudentId { get; private set; }

    public int RosterOrderNumber { get; private set; }
    public string SnapshotStudentCode { get; private set; } = string.Empty;
    public string SnapshotStudentFullName { get; private set; } = string.Empty;
    public string SnapshotClassCode { get; private set; } = string.Empty;
    public RosterEnrollmentStatus EnrollmentStatus { get; private set; } = RosterEnrollmentStatus.Active;

    public int TotalPlannedPeriods { get; private set; }
    public int ConfirmedSessionsCount { get; private set; }
    public int UnconfirmedSessionsCount { get; private set; }
    public int TotalConfirmedPeriods { get; private set; }
    public int TotalAttendedPeriods { get; private set; }

    public int ExcusedAbsentSessionsCount { get; private set; }
    public int UnexcusedAbsentSessionsCount { get; private set; }

    public int ExcusedAbsentPeriods { get; private set; }
    public int UnexcusedAbsentPeriods { get; private set; }
    public int TotalAbsentPeriods { get; private set; }
    public int EvaluatedAbsentPeriods { get; private set; }

    /// <summary>
    /// EvaluatedAbsentPeriods / TotalPlannedPeriods rounded to 4 decimals (e.g. 0.2000 = 20.00%).
    /// Null when TotalPlannedPeriods &lt;= 0.
    /// </summary>
    public decimal? AttendanceRate { get; private set; }

    public decimal MaxAllowedAbsenceRate { get; private set; } = AttendanceEligibilityEvaluator.DefaultMaxAllowedAbsenceRate;
    public bool IncludeExcusedAbsencesInRate { get; private set; } = true;

    public AttendanceEligibilityOutcome EligibilityResult { get; private set; } =
        AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods;

    public bool ExceedsAbsenceLimit { get; private set; }
    public AttendanceWarningLevel WarningLevel { get; private set; } = AttendanceWarningLevel.MissingPlannedPeriods;
    public bool HasAbnormalWarning { get; private set; }

    public string? ReasonCode { get; private set; }
    public string ReasonSummary { get; private set; } = string.Empty;
    public DateTimeOffset LastCalculatedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    /// <summary>
    /// Maximum integer absent periods a student can accumulate while remaining &lt;= MaxAllowedAbsenceRate * TotalPlannedPeriods.
    /// Null when TotalPlannedPeriods &lt;= 0.
    /// </summary>
    public int? MaxAllowedAbsentPeriods =>
        TotalPlannedPeriods > 0
            ? (int)decimal.Floor(MaxAllowedAbsenceRate * TotalPlannedPeriods)
            : null;

    /// <summary>
    /// Remaining absent periods before exceeding the threshold (0 if already at or over threshold; null when TotalPlannedPeriods &lt;= 0).
    /// </summary>
    public int? RemainingAllowedAbsentPeriods =>
        MaxAllowedAbsentPeriods.HasValue
            ? Math.Max(0, MaxAllowedAbsentPeriods.Value - EvaluatedAbsentPeriods)
            : null;

    public static StudentCourseAttendanceSummary CreateFromEvaluation(
        Guid courseOfferingId,
        Guid classId,
        CourseOfferingStudent rosterStudent,
        StudentAttendanceEligibilitySnapshot evaluationSnapshot,
        int excusedAbsentSessionsCount,
        int unexcusedAbsentSessionsCount,
        DateTimeOffset now,
        string actor)
    {
        Guard.Ensure(courseOfferingId != Guid.Empty, "ATTENDANCE_SUMMARY_OFFERING_REQUIRED", "Thiếu mã Học phần khi khởi tạo hồ sơ chuyên cần.");
        Guard.Ensure(classId != Guid.Empty, "ATTENDANCE_SUMMARY_CLASS_REQUIRED", "Thiếu mã Lớp khi khởi tạo hồ sơ chuyên cần.");
        ArgumentNullException.ThrowIfNull(rosterStudent);
        ArgumentNullException.ThrowIfNull(evaluationSnapshot);

        var summary = new StudentCourseAttendanceSummary
        {
            CourseOfferingId = courseOfferingId,
            ClassId = classId,
            StudentId = rosterStudent.StudentId
        };

        summary.ApplyEvaluationInternal(
            rosterStudent,
            evaluationSnapshot,
            excusedAbsentSessionsCount,
            unexcusedAbsentSessionsCount);

        summary.MarkCreated(now, string.IsNullOrWhiteSpace(actor) ? "system" : actor.Trim());
        return summary;
    }

    public void ApplyEvaluation(
        Guid classId,
        CourseOfferingStudent rosterStudent,
        StudentAttendanceEligibilitySnapshot evaluationSnapshot,
        int excusedAbsentSessionsCount,
        int unexcusedAbsentSessionsCount,
        DateTimeOffset now,
        string actor)
    {
        Guard.Ensure(classId != Guid.Empty, "ATTENDANCE_SUMMARY_CLASS_REQUIRED", "Thiếu mã Lớp khi đồng bộ hồ sơ chuyên cần.");
        ArgumentNullException.ThrowIfNull(rosterStudent);
        ArgumentNullException.ThrowIfNull(evaluationSnapshot);

        ClassId = classId;
        ApplyEvaluationInternal(
            rosterStudent,
            evaluationSnapshot,
            excusedAbsentSessionsCount,
            unexcusedAbsentSessionsCount);

        MarkUpdated(now, string.IsNullOrWhiteSpace(actor) ? "system" : actor.Trim());
    }

    public static AttendanceWarningLevel DetermineWarningLevel(StudentAttendanceEligibilitySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (snapshot.EligibilityResult == AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods
            || snapshot.TotalPlannedPeriods <= 0)
        {
            return AttendanceWarningLevel.MissingPlannedPeriods;
        }

        if (snapshot.EligibilityResult == AttendanceEligibilityOutcome.Ineligible)
        {
            return AttendanceWarningLevel.ExceededIneligible;
        }

        if (snapshot.MaxAllowedAbsenceRate > 0m)
        {
            // Exact decimal cross-multiplication for approaching band:
            // EvaluatedAbsentPeriods / TotalPlannedPeriods >= 0.75 * MaxAllowedAbsenceRate
            var approachingAbsentDecimal = ApproachingThresholdRatio * snapshot.MaxAllowedAbsenceRate * snapshot.TotalPlannedPeriods;
            if (snapshot.EvaluatedAbsentPeriods > 0 && snapshot.EvaluatedAbsentPeriods >= approachingAbsentDecimal)
            {
                return AttendanceWarningLevel.ApproachingThreshold;
            }
        }

        return AttendanceWarningLevel.Normal;
    }

    private void ApplyEvaluationInternal(
        CourseOfferingStudent rosterStudent,
        StudentAttendanceEligibilitySnapshot snapshot,
        int excusedSessions,
        int unexcusedSessions)
    {
        Guard.Ensure(
            rosterStudent.CourseOfferingId == CourseOfferingId && snapshot.CourseOfferingId == CourseOfferingId,
            "ATTENDANCE_SUMMARY_CROSS_OFFERING_FORBIDDEN",
            "Không thể áp dụng kết quả chuyên cần của một Học phần khác vào hồ sơ chuyên cần hiện tại.");

        Guard.Ensure(
            rosterStudent.StudentId == StudentId && snapshot.StudentId == StudentId,
            "ATTENDANCE_SUMMARY_CROSS_STUDENT_FORBIDDEN",
            "Không thể áp dụng kết quả chuyên cần của Học viên khác vào hồ sơ chuyên cần hiện tại.");

        Guard.Ensure(
            excusedSessions >= 0 && unexcusedSessions >= 0,
            "ATTENDANCE_SUMMARY_NEGATIVE_SESSION_COUNTS",
            "Số buổi vắng không hợp lệ.");

        RosterOrderNumber = rosterStudent.RosterOrderNumber;
        SnapshotStudentCode = rosterStudent.SnapshotStudentCode;
        SnapshotStudentFullName = rosterStudent.SnapshotStudentFullName;
        SnapshotClassCode = rosterStudent.SnapshotClassCode;
        EnrollmentStatus = rosterStudent.EnrollmentStatus;

        TotalPlannedPeriods = snapshot.TotalPlannedPeriods;
        ConfirmedSessionsCount = snapshot.ConfirmedSessionsCount;
        UnconfirmedSessionsCount = snapshot.UnconfirmedSessionsCount;
        TotalConfirmedPeriods = snapshot.TotalConfirmedSessionPeriods;
        TotalAttendedPeriods = snapshot.TotalAttendedPeriods;

        ExcusedAbsentSessionsCount = excusedSessions;
        UnexcusedAbsentSessionsCount = unexcusedSessions;

        ExcusedAbsentPeriods = snapshot.ExcusedAbsentPeriods;
        UnexcusedAbsentPeriods = snapshot.UnexcusedAbsentPeriods;
        TotalAbsentPeriods = snapshot.TotalAbsentPeriods;
        EvaluatedAbsentPeriods = snapshot.EvaluatedAbsentPeriods;

        AttendanceRate = snapshot.AttendanceRate;
        MaxAllowedAbsenceRate = snapshot.MaxAllowedAbsenceRate;
        IncludeExcusedAbsencesInRate = snapshot.IncludeExcusedAbsencesInRate;
        EligibilityResult = snapshot.EligibilityResult;
        ExceedsAbsenceLimit = snapshot.IsIneligibleByAttendance;

        WarningLevel = DetermineWarningLevel(snapshot);
        HasAbnormalWarning = WarningLevel != AttendanceWarningLevel.Normal || snapshot.UnexcusedAbsentPeriods > 0;

        ReasonCode = snapshot.ReasonCode;
        ReasonSummary = Guard.AgainstExceedingLength(
            snapshot.ReasonSummary,
            1000,
            "ATTENDANCE_SUMMARY_REASON_TOO_LONG",
            "Diễn giải chuyên cần vượt quá 1000 ký tự.");
        LastCalculatedAt = snapshot.AssessedAt;
    }
}
