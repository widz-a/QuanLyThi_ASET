using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Academic;

// =============================================================================
// SLICE 3C DTOs – ATTENDANCE SUMMARY, MONITORING, STATISTICS & REPORTING
// (SRS FR-ATT-001..007, DEC-ADR-017, DEC-ADR-018)
// =============================================================================

public sealed record AttendanceOverviewKpiDto(
    int TotalStudentCourseRecords,
    int EligibleRecordsCount,
    int ExceededIneligibleCount,
    int ApproachingThresholdCount,
    int MissingPlannedPeriodsCount,
    int UnexcusedAbsenceRecordsCount,
    decimal CurrentMaxAllowedAbsenceRatePercent,
    bool IncludeExcusedAbsencesInRate,
    bool IsStudentSelfView);

public sealed record StudentCourseAttendanceItemDto(
    Guid SummaryId,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    CourseOfferingStatus CourseOfferingStatus,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    Guid FacultyId,
    string FacultyCode,
    string FacultyName,
    Guid SemesterId,
    string SemesterCode,
    string AcademicYearCode,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    Guid StudentId,
    int RosterOrderNumber,
    string StudentCode,
    string StudentFullName,
    string SnapshotClassCode,
    int TotalPlannedPeriods,
    int ConfirmedSessionsCount,
    int UnconfirmedSessionsCount,
    int TotalConfirmedPeriods,
    int TotalAttendedPeriods,
    int ExcusedAbsentSessionsCount,
    int UnexcusedAbsentSessionsCount,
    int ExcusedAbsentPeriods,
    int UnexcusedAbsentPeriods,
    int TotalAbsentPeriods,
    int EvaluatedAbsentPeriods,
    decimal? AttendanceRate,
    decimal? AttendanceRatePercentage,
    decimal MaxAllowedAbsenceRatePercentage,
    int? MaxAllowedAbsentPeriods,
    int? RemainingAllowedAbsentPeriods,
    bool IncludeExcusedAbsencesInRate,
    AttendanceEligibilityOutcome EligibilityResult,
    AttendanceWarningLevel WarningLevel,
    bool ExceedsAbsenceLimit,
    bool HasAbnormalWarning,
    string? ReasonCode,
    string ReasonSummary,
    DateTimeOffset LastCalculatedAt);

public sealed record StudentSessionAttendanceHistoryItemDto(
    Guid AttendanceRecordId,
    Guid ElectronicClassJournalId,
    Guid ActualLessonId,
    Guid? ScheduledLessonId,
    DateOnly ActualDate,
    int ActualStartPeriod,
    int ActualEndPeriod,
    int ActualPeriodCount,
    ActualLessonOriginType OriginType,
    string RoomOrLocationName,
    string TaughtByLecturerName,
    string LessonContent,
    ClassJournalStatus JournalStatus,
    int JournalVersionNumber,
    bool IsCountedInOfficialSummary,
    LessonAttendanceStatus AttendanceStatus,
    int AttendedPeriods,
    int ExcusedAbsentPeriods,
    int UnexcusedAbsentPeriods,
    int TotalSessionAbsentPeriods,
    string? AbsenceReasonOrNote,
    DateTimeOffset? LecturerConfirmedAt);

public sealed record StudentCourseAttendanceDetailDto(
    StudentCourseAttendanceItemDto Summary,
    IReadOnlyList<StudentSessionAttendanceHistoryItemDto> SessionHistory);

public sealed record AttendanceStatisticsRowDto(
    Guid GroupEntityId,
    AttendanceStatisticsGroupBy GroupBy,
    string GroupCode,
    string GroupName,
    string? SecondaryLabel,
    ClassType? ClassType,
    int DistinctCourseOfferingsCount,
    int TotalStudentCourseRecords,
    int TotalPlannedStudentPeriods,
    int TotalConfirmedAttendedPeriods,
    int TotalExcusedAbsentPeriods,
    int TotalUnexcusedAbsentPeriods,
    int TotalAbsentPeriods,
    decimal? OverallAbsenceRatePercentage,
    int EligibleRecordsCount,
    int ExceededIneligibleCount,
    int ApproachingThresholdCount,
    int MissingPlannedPeriodsCount);

public sealed record AbnormalAttendanceAlertItemDto(
    AttendanceAlertKind AlertKind,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    string SubjectName,
    Guid ClassId,
    string ClassCode,
    ClassType ClassType,
    Guid? StudentId,
    string? StudentCode,
    string? StudentFullName,
    int TotalPlannedPeriods,
    int TotalAbsentPeriods,
    int ExcusedAbsentPeriods,
    int UnexcusedAbsentPeriods,
    decimal? AttendanceRatePercentage,
    AttendanceEligibilityOutcome EligibilityResult,
    string AlertDescription,
    DateTimeOffset AssessedAt);

// =============================================================================
// APPLICATION ABSTRACTIONS FOR SLICE 3C & CROSS-SLICE SYNCHRONIZATION
// =============================================================================

/// <summary>
/// Internal write-side synchronizer invoked inside transactions whenever ElectronicClassJournals,
/// TeachingSchedules/ScheduledLessons, or CourseOfferingStudents change, ensuring [Academic].[StudentCourseAttendanceSummaries]
/// remains 100% derived from confirmed session attendance records with zero manual overrides (FR-ATT-002).
/// </summary>
public interface IAttendanceSummarySynchronizer
{
    Task SynchronizeCourseOfferingSummariesAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default);

    Task SynchronizeAllMissingSummariesAsync(
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Read, monitoring, statistics, and report export service for Slice 3C – Student Course Attendance Management.
/// </summary>
public interface IAttendanceService
{
    Task<AttendanceOverviewKpiDto> GetAttendanceOverviewKpisAsync(
        GetAttendanceOverviewQuery query,
        CancellationToken cancellationToken = default);

    Task<PagedResult<StudentCourseAttendanceItemDto>> GetStudentAttendanceSummariesPagedAsync(
        GetStudentAttendanceSummariesPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<StudentCourseAttendanceDetailDto> GetStudentCourseAttendanceDetailAsync(
        Guid courseOfferingId,
        Guid studentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AttendanceStatisticsRowDto>> GetAttendanceStatisticsAsync(
        GetAttendanceStatisticsQuery query,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AbnormalAttendanceAlertItemDto>> GetAbnormalAttendanceAlertsAsync(
        GetAbnormalAttendanceAlertsQuery query,
        CancellationToken cancellationToken = default);

    Task<ExportedFileDto> ExportAttendanceReportAsync(
        ExportAttendanceReportQuery query,
        CancellationToken cancellationToken = default);
}
