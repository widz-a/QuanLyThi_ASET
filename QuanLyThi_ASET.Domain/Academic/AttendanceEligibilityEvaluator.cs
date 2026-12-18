using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Attendance eligibility determination outcome for a student within a specific Course Offering (FR-ATT-007, FR-ELG-008, DEC-ADR-017).
/// Zero or missing planned periods NEVER silently default to Eligible.
/// </summary>
public enum AttendanceEligibilityOutcome
{
    /// <summary>
    /// TotalPlannedPeriods &gt; 0 and AttendanceRate &lt;= MaxAllowedAbsenceRate (default 20%, exact 20% boundary included).
    /// </summary>
    Eligible = 1,

    /// <summary>
    /// TotalPlannedPeriods &gt; 0 and AttendanceRate &gt; MaxAllowedAbsenceRate (default 20%).
    /// </summary>
    Ineligible = 2,

    /// <summary>
    /// TotalPlannedPeriods is missing or &lt;= 0. Cannot silently pass; maps to NeedsData in Exam Eligibility review (FR-ELG-003).
    /// </summary>
    UndeterminedMissingPlannedPeriods = 3
}

public static class AttendanceEligibilityReasonCodes
{
    public const string AbsenceRateExceeded = "ABSENCE_RATE_OVER_THRESHOLD";
    public const string AbsenceRateOver20Percent = "ABSENCE_RATE_OVER_20_PERCENT";
    public const string MissingOrZeroPlannedPeriods = "MISSING_OR_ZERO_PLANNED_PERIODS";
}

/// <summary>
/// Configurable attendance eligibility rule parameters (DEC-ADR-017).
/// - DefaultMaxAllowedAbsenceRate = 0.20m (20%).
/// - IncludeExcusedAbsencesInEligibilityRate remains configurable (defaults to true so total absent periods = excused + unexcused until explicitly changed).
/// </summary>
public sealed record AttendanceEligibilityPolicyOptions(
    decimal MaxAllowedAbsenceRate = AttendanceEligibilityEvaluator.DefaultMaxAllowedAbsenceRate,
    bool IncludeExcusedAbsencesInEligibilityRate = true)
{
    public static readonly AttendanceEligibilityPolicyOptions Default = new();

    public void Validate()
    {
        Guard.Ensure(
            MaxAllowedAbsenceRate is >= 0m and <= 1m,
            "ATTENDANCE_POLICY_INVALID_MAX_RATE",
            "Ngưỡng tỷ lệ vắng tối đa cho phép phải nằm trong khoảng từ 0% (0.00) đến 100% (1.00).");
    }
}

/// <summary>
/// Represents a single student attendance entry from an actual teaching session used as input for Course Offering aggregation (FR-ATT-001..003).
/// Carries CourseOfferingId and StudentId so cross-offering or cross-student contamination is rejected at the Domain boundary.
/// </summary>
public sealed record TeachingSessionStudentAttendanceEntry(
    Guid SessionId,
    Guid CourseOfferingId,
    Guid StudentId,
    int SessionActualPeriods,
    int AttendedPeriods,
    int ExcusedAbsentPeriods,
    int UnexcusedAbsentPeriods,
    bool IsSessionConfirmed = true);

/// <summary>
/// Immutable value object capturing the complete attendance assessment and snapshot fields required by FR-ATT-007 &amp; FR-ELG-008:
/// - TotalPlannedPeriods
/// - TotalAbsentPeriods (plus Excused / Unexcused breakdown &amp; EvaluatedAbsentPeriods)
/// - AttendanceRate (stored rounded to 4 decimals, e.g., 0.2000 = 20.00%; null when TotalPlannedPeriods &lt;= 0)
/// - EligibilityResult (Eligible / Ineligible / UndeterminedMissingPlannedPeriods)
/// - AssessedAt (Assessment timestamp)
/// </summary>
public sealed record StudentAttendanceEligibilitySnapshot(
    Guid CourseOfferingId,
    Guid StudentId,
    int TotalPlannedPeriods,
    int ConfirmedSessionsCount,
    int UnconfirmedSessionsCount,
    int TotalConfirmedSessionPeriods,
    int TotalAttendedPeriods,
    int ExcusedAbsentPeriods,
    int UnexcusedAbsentPeriods,
    int TotalAbsentPeriods,
    int EvaluatedAbsentPeriods,
    decimal? AttendanceRate,
    decimal MaxAllowedAbsenceRate,
    bool IncludeExcusedAbsencesInRate,
    AttendanceEligibilityOutcome EligibilityResult,
    string? ReasonCode,
    string ReasonSummary,
    DateTimeOffset AssessedAt)
{
    /// <summary>
    /// True ONLY when TotalPlannedPeriods &gt; 0 and AttendanceRate &lt;= MaxAllowedAbsenceRate (exact 20% boundary included).
    /// Zero or missing planned periods always return false.
    /// </summary>
    public bool IsEligibleByAttendance => EligibilityResult == AttendanceEligibilityOutcome.Eligible;

    /// <summary>
    /// True when TotalPlannedPeriods &gt; 0 and AttendanceRate &gt; MaxAllowedAbsenceRate.
    /// </summary>
    public bool IsIneligibleByAttendance => EligibilityResult == AttendanceEligibilityOutcome.Ineligible;

    /// <summary>
    /// Attendance rate expressed as percentage [0..100] rounded to 2 decimal places for UI/reporting (e.g., 20.00m for 20%).
    /// Null when TotalPlannedPeriods &lt;= 0.
    /// </summary>
    public decimal? AttendanceRatePercentage =>
        AttendanceRate.HasValue
            ? Math.Round(AttendanceRate.Value * 100m, 2, MidpointRounding.AwayFromZero)
            : null;
}

/// <summary>
/// Centralized, pure Domain service for Course Offering attendance aggregation and the 20% planned-periods
/// exam eligibility rule (FR-ATT-001..007, FR-ELG-001..008, DEC-ADR-017).
/// Both Slice 3C (Attendance Summary) and Slice 3D (Exam Eligibility Assessment &amp; ApprovalSnapshot)
/// MUST delegate to this single service so no duplicate attendance calculation logic exists anywhere in the solution.
/// </summary>
public static class AttendanceEligibilityEvaluator
{
    public const string BusinessConfigurationKey = "Eligibility.AttendanceRule";
    public const decimal DefaultMaxAllowedAbsenceRate = 0.20m;

    /// <summary>
    /// Resolves the authoritative TotalPlannedPeriods denominator for a Course Offering from its Slice 3A schedule data
    /// by reusing <see cref="CoursePeriodProgressSummary.Calculate"/> (zero duplication with Slice 3A).
    /// Returns 0 when no TeachingSchedule exists or neither TargetPlannedPeriods nor active ScheduledLessons define positive periods.
    /// </summary>
    public static int ResolvePlannedPeriodsFromSchedule(
        TeachingSchedule? schedule,
        IEnumerable<ScheduledLesson>? scheduledLessons)
    {
        if (schedule is null || schedule.IsDeleted)
        {
            var fallbackScheduled = scheduledLessons?
                .Where(l => l.IsEffectiveSlot)
                .Sum(l => l.PeriodCount) ?? 0;

            return Math.Max(0, fallbackScheduled);
        }

        if (scheduledLessons is not null)
        {
            foreach (var lesson in scheduledLessons)
            {
                Guard.Ensure(
                    lesson.CourseOfferingId == schedule.CourseOfferingId,
                    "ATTENDANCE_SCHEDULE_OFFERING_MISMATCH",
                    "Không thể tính tổng số tiết kế hoạch từ buổi học dự kiến thuộc một Học phần (Course Offering) khác.");
            }
        }

        var activeScheduledPeriods = scheduledLessons?
            .Where(l => l.IsEffectiveSlot)
            .Sum(l => l.PeriodCount) ?? 0;

        var progress = CoursePeriodProgressSummary.Calculate(
            targetPlannedPeriods: schedule.TargetPlannedPeriods,
            scheduledPlannedPeriods: activeScheduledPeriods,
            confirmedActualPeriods: 0);

        return progress.EffectivePlannedPeriods;
    }

    /// <summary>
    /// Aggregates a student's attendance strictly from actual teaching sessions belonging to the target Course Offering
    /// and evaluates eligibility against the percentage threshold (default 20% of TotalPlannedPeriods).
    /// </summary>
    public static StudentAttendanceEligibilitySnapshot EvaluateFromSessions(
        Guid courseOfferingId,
        Guid studentId,
        int? totalPlannedPeriods,
        IEnumerable<TeachingSessionStudentAttendanceEntry> sessionEntries,
        DateTimeOffset assessedAt,
        AttendanceEligibilityPolicyOptions? policyOptions = null)
    {
        Guard.Ensure(
            courseOfferingId != Guid.Empty,
            "ATTENDANCE_OFFERING_REQUIRED",
            "Bắt buộc xác định Học phần (Course Offering) khi xét điều kiện chuyên cần.");

        Guard.Ensure(
            studentId != Guid.Empty,
            "ATTENDANCE_STUDENT_REQUIRED",
            "Bắt buộc xác định Học viên khi xét điều kiện chuyên cần.");

        Guard.Ensure(
            sessionEntries is not null,
            "ATTENDANCE_SESSIONS_REQUIRED",
            "Danh sách bản ghi điểm danh buổi học thực tế không hợp lệ.");

        var policy = policyOptions ?? AttendanceEligibilityPolicyOptions.Default;
        policy.Validate();

        var seenConfirmedSessionIds = new HashSet<Guid>();
        int confirmedSessionsCount = 0;
        int unconfirmedSessionsCount = 0;
        int totalConfirmedSessionPeriods = 0;
        int totalAttendedPeriods = 0;
        int excusedAbsentPeriods = 0;
        int unexcusedAbsentPeriods = 0;

        foreach (var entry in sessionEntries!)
        {
            // Requirement 6: Strictly block cross-Course-Offering or cross-Student attendance evaluation!
            Guard.Ensure(
                entry.CourseOfferingId == courseOfferingId,
                "ATTENDANCE_CROSS_COURSE_OFFERING_FORBIDDEN",
                "Phát hiện dữ liệu điểm danh thuộc một Học phần (Course Offering) khác. Không được phép đánh giá chuyên cần của học viên bằng dữ liệu từ học phần khác.");

            Guard.Ensure(
                entry.StudentId == studentId,
                "ATTENDANCE_CROSS_STUDENT_FORBIDDEN",
                "Phát hiện bản ghi điểm danh của học viên khác trong quá trình tổng hợp chuyên cần.");

            ValidateSessionEntryPeriods(entry);

            if (!entry.IsSessionConfirmed)
            {
                unconfirmedSessionsCount++;
                continue;
            }

            if (entry.SessionId != Guid.Empty)
            {
                Guard.Ensure(
                    seenConfirmedSessionIds.Add(entry.SessionId),
                    "ATTENDANCE_DUPLICATE_SESSION_ENTRY",
                    "Phát hiện bản ghi điểm danh trùng lặp của cùng một buổi học thực tế trong học phần.");
            }

            confirmedSessionsCount++;
            totalConfirmedSessionPeriods += entry.SessionActualPeriods;
            totalAttendedPeriods += entry.AttendedPeriods;
            excusedAbsentPeriods += entry.ExcusedAbsentPeriods;
            unexcusedAbsentPeriods += entry.UnexcusedAbsentPeriods;
        }

        return EvaluateAggregated(
            courseOfferingId: courseOfferingId,
            studentId: studentId,
            totalPlannedPeriods: totalPlannedPeriods,
            confirmedSessionsCount: confirmedSessionsCount,
            unconfirmedSessionsCount: unconfirmedSessionsCount,
            totalConfirmedSessionPeriods: totalConfirmedSessionPeriods,
            totalAttendedPeriods: totalAttendedPeriods,
            excusedAbsentPeriods: excusedAbsentPeriods,
            unexcusedAbsentPeriods: unexcusedAbsentPeriods,
            assessedAt: assessedAt,
            policyOptions: policy);
    }

    /// <summary>
    /// Evaluates attendance eligibility from pre-validated aggregated period totals for a single (CourseOfferingId, StudentId).
    /// Uses exact decimal cross-multiplication so boundary cases (such as 9/45 = 20% or 3/15 = 20%) are exact with zero rounding drift.
    /// </summary>
    public static StudentAttendanceEligibilitySnapshot EvaluateAggregated(
        Guid courseOfferingId,
        Guid studentId,
        int? totalPlannedPeriods,
        int confirmedSessionsCount,
        int unconfirmedSessionsCount,
        int totalConfirmedSessionPeriods,
        int totalAttendedPeriods,
        int excusedAbsentPeriods,
        int unexcusedAbsentPeriods,
        DateTimeOffset assessedAt,
        AttendanceEligibilityPolicyOptions? policyOptions = null)
    {
        Guard.Ensure(
            courseOfferingId != Guid.Empty,
            "ATTENDANCE_OFFERING_REQUIRED",
            "Bắt buộc xác định Học phần (Course Offering) khi xét điều kiện chuyên cần.");

        Guard.Ensure(
            studentId != Guid.Empty,
            "ATTENDANCE_STUDENT_REQUIRED",
            "Bắt buộc xác định Học viên khi xét điều kiện chuyên cần.");

        Guard.Ensure(
            excusedAbsentPeriods >= 0 && unexcusedAbsentPeriods >= 0 && totalAttendedPeriods >= 0,
            "ATTENDANCE_NEGATIVE_PERIODS_INVALID",
            "Số tiết tham gia hoặc số tiết vắng không được nhận giá trị âm.");

        var policy = policyOptions ?? AttendanceEligibilityPolicyOptions.Default;
        policy.Validate();

        var totalAbsentPeriods = excusedAbsentPeriods + unexcusedAbsentPeriods;
        var evaluatedAbsentPeriods = policy.IncludeExcusedAbsencesInEligibilityRate
            ? totalAbsentPeriods
            : unexcusedAbsentPeriods;

        var normalizedPlannedPeriods = totalPlannedPeriods.HasValue && totalPlannedPeriods.Value > 0
            ? totalPlannedPeriods.Value
            : 0;

        // Requirement 7: Zero or missing planned periods must NEVER silently be treated as eligible!
        if (normalizedPlannedPeriods <= 0)
        {
            return new StudentAttendanceEligibilitySnapshot(
                CourseOfferingId: courseOfferingId,
                StudentId: studentId,
                TotalPlannedPeriods: 0,
                ConfirmedSessionsCount: Math.Max(0, confirmedSessionsCount),
                UnconfirmedSessionsCount: Math.Max(0, unconfirmedSessionsCount),
                TotalConfirmedSessionPeriods: Math.Max(0, totalConfirmedSessionPeriods),
                TotalAttendedPeriods: totalAttendedPeriods,
                ExcusedAbsentPeriods: excusedAbsentPeriods,
                UnexcusedAbsentPeriods: unexcusedAbsentPeriods,
                TotalAbsentPeriods: totalAbsentPeriods,
                EvaluatedAbsentPeriods: evaluatedAbsentPeriods,
                AttendanceRate: null,
                MaxAllowedAbsenceRate: policy.MaxAllowedAbsenceRate,
                IncludeExcusedAbsencesInRate: policy.IncludeExcusedAbsencesInEligibilityRate,
                EligibilityResult: AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods,
                ReasonCode: AttendanceEligibilityReasonCodes.MissingOrZeroPlannedPeriods,
                ReasonSummary: "Chưa xác định hoặc tổng số tiết kế hoạch của Học phần bằng 0; chưa thể kết luận đủ điều kiện chuyên cần (chờ bổ sung dữ liệu kế hoạch tiết).",
                AssessedAt: assessedAt);
        }

        // Exact decimal comparison without intermediate rounding error:
        // AttendanceRate = EvaluatedAbsentPeriods / TotalPlannedPeriods
        // AttendanceRate <= MaxAllowedAbsenceRate  <=>  (decimal)EvaluatedAbsentPeriods <= MaxAllowedAbsenceRate * TotalPlannedPeriods
        var maxAllowedAbsentDecimal = policy.MaxAllowedAbsenceRate * normalizedPlannedPeriods;
        var isWithinAllowedLimit = evaluatedAbsentPeriods <= maxAllowedAbsentDecimal;

        var storedAttendanceRate = Math.Round(
            (decimal)evaluatedAbsentPeriods / normalizedPlannedPeriods,
            4,
            MidpointRounding.AwayFromZero);

        var formattedRatePct = (storedAttendanceRate * 100m).ToString("0.##");
        var formattedMaxPct = (policy.MaxAllowedAbsenceRate * 100m).ToString("0.##");

        if (isWithinAllowedLimit)
        {
            return new StudentAttendanceEligibilitySnapshot(
                CourseOfferingId: courseOfferingId,
                StudentId: studentId,
                TotalPlannedPeriods: normalizedPlannedPeriods,
                ConfirmedSessionsCount: Math.Max(0, confirmedSessionsCount),
                UnconfirmedSessionsCount: Math.Max(0, unconfirmedSessionsCount),
                TotalConfirmedSessionPeriods: Math.Max(0, totalConfirmedSessionPeriods),
                TotalAttendedPeriods: totalAttendedPeriods,
                ExcusedAbsentPeriods: excusedAbsentPeriods,
                UnexcusedAbsentPeriods: unexcusedAbsentPeriods,
                TotalAbsentPeriods: totalAbsentPeriods,
                EvaluatedAbsentPeriods: evaluatedAbsentPeriods,
                AttendanceRate: storedAttendanceRate,
                MaxAllowedAbsenceRate: policy.MaxAllowedAbsenceRate,
                IncludeExcusedAbsencesInRate: policy.IncludeExcusedAbsencesInEligibilityRate,
                EligibilityResult: AttendanceEligibilityOutcome.Eligible,
                ReasonCode: null,
                ReasonSummary: $"Đạt điều kiện chuyên cần: vắng {evaluatedAbsentPeriods}/{normalizedPlannedPeriods} tiết kế hoạch ({formattedRatePct}% <= {formattedMaxPct}%).",
                AssessedAt: assessedAt);
        }

        var exceededReasonCode = policy.MaxAllowedAbsenceRate == DefaultMaxAllowedAbsenceRate
            ? AttendanceEligibilityReasonCodes.AbsenceRateOver20Percent
            : AttendanceEligibilityReasonCodes.AbsenceRateExceeded;

        return new StudentAttendanceEligibilitySnapshot(
            CourseOfferingId: courseOfferingId,
            StudentId: studentId,
            TotalPlannedPeriods: normalizedPlannedPeriods,
            ConfirmedSessionsCount: Math.Max(0, confirmedSessionsCount),
            UnconfirmedSessionsCount: Math.Max(0, unconfirmedSessionsCount),
            TotalConfirmedSessionPeriods: Math.Max(0, totalConfirmedSessionPeriods),
            TotalAttendedPeriods: totalAttendedPeriods,
            ExcusedAbsentPeriods: excusedAbsentPeriods,
            UnexcusedAbsentPeriods: unexcusedAbsentPeriods,
            TotalAbsentPeriods: totalAbsentPeriods,
            EvaluatedAbsentPeriods: evaluatedAbsentPeriods,
            AttendanceRate: storedAttendanceRate,
            MaxAllowedAbsenceRate: policy.MaxAllowedAbsenceRate,
            IncludeExcusedAbsencesInRate: policy.IncludeExcusedAbsencesInEligibilityRate,
            EligibilityResult: AttendanceEligibilityOutcome.Ineligible,
            ReasonCode: exceededReasonCode,
            ReasonSummary: $"Không đủ điều kiện dự thi do vượt ngưỡng vắng chuyên cần: vắng {evaluatedAbsentPeriods}/{normalizedPlannedPeriods} tiết kế hoạch ({formattedRatePct}% > {formattedMaxPct}%).",
            AssessedAt: assessedAt);
    }

    private static void ValidateSessionEntryPeriods(TeachingSessionStudentAttendanceEntry entry)
    {
        Guard.Ensure(
            entry.SessionActualPeriods > 0,
            "ATTENDANCE_SESSION_PERIODS_INVALID",
            "Số tiết thực tế của buổi học phải lớn hơn 0.");

        Guard.Ensure(
            entry.AttendedPeriods >= 0
            && entry.ExcusedAbsentPeriods >= 0
            && entry.UnexcusedAbsentPeriods >= 0,
            "ATTENDANCE_NEGATIVE_PERIODS_INVALID",
            "Số tiết có mặt hoặc vắng trong buổi học không được âm.");

        Guard.Ensure(
            entry.AttendedPeriods + entry.ExcusedAbsentPeriods + entry.UnexcusedAbsentPeriods == entry.SessionActualPeriods,
            "ATTENDANCE_SESSION_PERIOD_SUM_MISMATCH",
            $"Tổng số tiết có mặt ({entry.AttendedPeriods}) + vắng có lý do ({entry.ExcusedAbsentPeriods}) + vắng không lý do ({entry.UnexcusedAbsentPeriods}) phải đúng bằng tổng số tiết thực tế của buổi học ({entry.SessionActualPeriods}).");
    }
}
