using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Academic;

public sealed record ScheduleConflictItemDto(
    ScheduleConflictKind Kind,
    Guid ConflictingLessonId,
    Guid ConflictingCourseOfferingId,
    string ConflictingCourseOfferingCode,
    string ConflictingSubjectName,
    string ConflictingClassCode,
    DateOnly LessonDate,
    int StartPeriod,
    int EndPeriod,
    string Description);

public sealed record ScheduledLessonLecturerItemDto(
    Guid LecturerId,
    string StaffCode,
    string FullName,
    LecturerAssignmentRole Role);

public sealed record ScheduledLessonItemDto(
    Guid Id,
    Guid TeachingScheduleId,
    TeachingScheduleStatus ScheduleStatus,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    Guid FacultyId,
    string FacultyName,
    Guid SemesterId,
    string SemesterCode,
    string AcademicYearCode,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    DateOnly LessonDate,
    int StartPeriod,
    int EndPeriod,
    int PeriodCount,
    ScheduledLessonKind LessonKind,
    ScheduledLessonStatus Status,
    Guid? ReferenceScheduledLessonId,
    string? ReferenceLessonSummary,
    Guid MainLecturerId,
    string MainLecturerCode,
    string MainLecturerName,
    IReadOnlyList<ScheduledLessonLecturerItemDto> SupportingLecturers,
    string RoomOrLocationName,
    string? NormalizedLocationKey,
    string PlannedContent,
    bool IsAuthorizedAssignmentOverride,
    string? AssignmentOverrideReason,
    string? CancellationOrChangeReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);

public sealed record TeachingScheduleCalendarResultDto(
    ScheduleCalendarViewMode ViewMode,
    DateOnly RangeStartDate,
    DateOnly RangeEndDate,
    IReadOnlyList<ScheduledLessonItemDto> Lessons,
    int TotalActiveLessons,
    int TotalPlannedPeriodsInRange);

public sealed record CourseTeachingProgressItemDto(
    Guid CourseOfferingId,
    string CourseOfferingCode,
    Guid SemesterId,
    string SemesterCode,
    string AcademicYearCode,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    Guid FacultyId,
    string FacultyName,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    CourseOfferingStatus CourseOfferingStatus,
    Guid? DefaultMainLecturerId,
    string? DefaultMainLecturerName,
    int ActiveStudentsCount,
    Guid? TeachingScheduleId,
    TeachingScheduleStatus? ScheduleStatus,
    int? TargetPlannedPeriods,
    int ScheduledPlannedPeriods,
    int EffectivePlannedPeriods,
    int ActiveLessonsCount,
    int CancelledLessonsCount,
    int MakeUpLessonsCount,
    int ConfirmedActualPeriods,
    int UnconfirmedDraftActualPeriods,
    int RemainingPeriods,
    int UnscheduledPeriods,
    decimal CompletionPercentage,
    DateTimeOffset? PublishedAt,
    string? Notes);

public sealed record AffectedStudentSnapshotItemDto(
    Guid StudentId,
    string StudentCode,
    string FullName);

public sealed record ScheduleChangeHistoryItemDto(
    Guid Id,
    Guid TeachingScheduleId,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    Guid? ScheduledLessonId,
    Guid? RelatedScheduledLessonId,
    ScheduleChangeType ChangeType,
    string? BeforeSnapshotJson,
    string AfterSnapshotJson,
    string Reason,
    Guid AffectedClassId,
    string AffectedClassCode,
    int AffectedStudentCount,
    IReadOnlyList<AffectedStudentSnapshotItemDto> AffectedStudents,
    DateTimeOffset ChangedAt,
    string ChangedBy);

public interface ITeachingScheduleService
{
    Task<TeachingScheduleCalendarResultDto> GetCalendarAsync(
        GetTeachingScheduleCalendarQuery query,
        CancellationToken cancellationToken = default);

    Task<PagedResult<CourseTeachingProgressItemDto>> GetCourseTeachingProgressPagedAsync(
        GetCourseTeachingProgressPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScheduleChangeHistoryItemDto>> GetScheduleChangeHistoriesAsync(
        Guid courseOfferingId,
        Guid? scheduledLessonId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScheduleConflictItemDto>> CheckConflictsAsync(
        CheckScheduledLessonConflictsQuery query,
        CancellationToken cancellationToken = default);

    Task<Guid> UpsertTeachingSchedulePlanAsync(
        UpsertTeachingSchedulePlanCommand command,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> CreateScheduledLessonsAsync(
        CreateScheduledLessonCommand command,
        CancellationToken cancellationToken = default);

    Task UpdateScheduledLessonAsync(
        UpdateScheduledLessonCommand command,
        CancellationToken cancellationToken = default);

    Task CancelScheduledLessonAsync(
        CancelScheduledLessonCommand command,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateMakeUpScheduledLessonAsync(
        CreateMakeUpScheduledLessonCommand command,
        CancellationToken cancellationToken = default);

    Task PublishTeachingScheduleAsync(
        PublishTeachingScheduleCommand command,
        CancellationToken cancellationToken = default);
}
