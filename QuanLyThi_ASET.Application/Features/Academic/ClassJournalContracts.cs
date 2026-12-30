using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Academic;

public enum ClassJournalExportFormat
{
    ExcelXlsx = 1,
    Pdf = 2
}

public sealed record ExportedFileDto(
    string FileName,
    string ContentType,
    byte[] Content);

public sealed record StudentAttendanceInputDto(
    Guid StudentId,
    LessonAttendanceStatus Status,
    int AttendedPeriods,
    int ExcusedAbsentPeriods,
    int UnexcusedAbsentPeriods,
    string? AbsenceReasonOrNote = null);

public sealed record JournalLecturerItemDto(
    Guid LecturerId,
    string StaffCode,
    string FullName,
    LecturerAssignmentRole Role);

public sealed record PendingScheduledLessonSlotDto(
    Guid ScheduledLessonId,
    DateOnly LessonDate,
    int StartPeriod,
    int EndPeriod,
    int PeriodCount,
    ScheduledLessonKind LessonKind,
    Guid MainLecturerId,
    string MainLecturerCode,
    string MainLecturerName,
    IReadOnlyList<JournalLecturerItemDto> AuthorizedSlotLecturers,
    string RoomOrLocationName,
    string PlannedContent,
    bool IsPastDue);

public sealed record JournalRosterStudentLookupDto(
    Guid StudentId,
    int RosterOrderNumber,
    string StudentCode,
    string FullName,
    string SnapshotClassCode);

public sealed record CourseJournalCreationContextDto(
    Guid CourseOfferingId,
    string CourseOfferingCode,
    string SubjectCode,
    string SubjectName,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    CourseOfferingStatus CourseOfferingStatus,
    Guid? CurrentUserLecturerId,
    IReadOnlyList<JournalLecturerItemDto> OfferingAssignedLecturers,
    IReadOnlyList<PendingScheduledLessonSlotDto> PendingScheduledLessons,
    IReadOnlyList<JournalRosterStudentLookupDto> ActiveRosterStudents,
    ClassJournalPeriodVariancePolicy PeriodVariancePolicy);

public sealed record ClassJournalListItemDto(
    Guid ElectronicClassJournalId,
    Guid ActualLessonId,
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
    Guid? ScheduledLessonId,
    ActualLessonOriginType OriginType,
    DateOnly ActualDate,
    int ActualStartPeriod,
    int ActualEndPeriod,
    int ActualPeriodCount,
    int? PlannedPeriodCount,
    Guid TaughtByLecturerId,
    string TaughtByLecturerCode,
    string TaughtByLecturerName,
    bool IsSubstituteTeaching,
    string ActualRoomOrLocationName,
    string LessonContent,
    LessonContentCompletionStatus ContentCompletionStatus,
    int RosterCount,
    int PresentCount,
    int AbsentCount,
    int ExcusedAbsentCount,
    int UnexcusedAbsentCount,
    ClassJournalStatus Status,
    int CurrentVersionNumber,
    bool HasScheduleDiscrepancy,
    string? DiscrepancySummary,
    bool ExceedsPeriodThreshold,
    string? PeriodVarianceExplanation,
    DateTimeOffset? LecturerConfirmedAt,
    string? LecturerConfirmedBy,
    DateTimeOffset? ClassManagerVerifiedAt,
    string? ClassManagerVerifiedBy,
    DateTimeOffset CreatedAt);

public sealed record AttendanceRecordItemDto(
    Guid Id,
    Guid StudentId,
    int RosterOrderNumber,
    string SnapshotStudentCode,
    string SnapshotStudentFullName,
    string SnapshotClassCode,
    LessonAttendanceStatus Status,
    int AttendedPeriods,
    int ExcusedAbsentPeriods,
    int UnexcusedAbsentPeriods,
    int TotalAbsentPeriods,
    string? AbsenceReasonOrNote);

public sealed record ClassJournalVersionSnapshotItemDto(
    Guid Id,
    int VersionNumber,
    ClassJournalSnapshotStage SnapshotStage,
    string SnapshotPayloadJson,
    DateTimeOffset CapturedAt,
    string CapturedBy);

public sealed record ClassJournalConfirmationEventItemDto(
    Guid Id,
    ClassJournalEventType EventType,
    int VersionNumber,
    ClassJournalStatus? FromStatus,
    ClassJournalStatus ToStatus,
    string? ReasonOrNote,
    string? BeforeSummaryJson,
    string? AfterSummaryJson,
    DateTimeOffset OccurredAt,
    string ActorUserName);

public sealed record PlannedScheduleComparisonDto(
    Guid ScheduledLessonId,
    DateOnly PlannedDate,
    int PlannedStartPeriod,
    int PlannedEndPeriod,
    int PlannedPeriodCount,
    ScheduledLessonKind LessonKind,
    Guid PlannedMainLecturerId,
    string PlannedMainLecturerName,
    string PlannedRoomOrLocationName,
    string PlannedContent);

public sealed record ClassJournalDetailDto(
    ClassJournalListItemDto Header,
    Guid? ReplacedLecturerId,
    string? ReplacedLecturerName,
    string? SubstituteOrAdHocReason,
    string? ContentAdjustmentOrIncompleteReason,
    string? LearningAndDisciplineRemarks,
    string? GeneralNotes,
    string? ClassManagerVerificationNote,
    DateTimeOffset? LastReopenedAt,
    string? LastReopenedBy,
    string? LastReopenReason,
    IReadOnlyList<JournalLecturerItemDto> SupportingLecturers,
    IReadOnlyList<JournalLecturerItemDto> AuthorizedLecturersForEdit,
    PlannedScheduleComparisonDto? PlannedComparison,
    IReadOnlyList<AttendanceRecordItemDto> AttendanceRecords,
    IReadOnlyList<ClassJournalVersionSnapshotItemDto> VersionSnapshots,
    IReadOnlyList<ClassJournalConfirmationEventItemDto> ConfirmationEvents,
    ClassJournalPeriodVariancePolicy PeriodVariancePolicy,
    bool CanCurrentUserEdit,
    bool CanCurrentUserConfirmAsLecturer,
    bool CanCurrentUserVerifyAsClassManager,
    bool CanCurrentUserReopen,
    bool CanCurrentUserDeleteDraft);

public sealed record ClassJournalMonitoringAlertItemDto(
    ClassJournalAlertKind AlertKind,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    string SubjectName,
    Guid ClassId,
    string ClassCode,
    ClassType ClassType,
    Guid? ScheduledLessonId,
    Guid? ElectronicClassJournalId,
    DateOnly ReferenceDate,
    int StartPeriod,
    int EndPeriod,
    int PeriodCount,
    string LecturerName,
    string RoomOrLocationName,
    ClassJournalStatus? JournalStatus,
    string AlertDescription,
    string? ExplanationOrNote);

public sealed record ClassJournalMonitoringSummaryDto(
    int MissingJournalPastLessonsCount,
    int UnconfirmedJournalsCount,
    int ScheduleDiscrepancyJournalsCount,
    int ExcessivePeriodVarianceJournalsCount,
    int PendingClassManagerVerificationCount,
    int ConfirmedJournalsTotalCount,
    int ConfirmedPeriodsTotalCount,
    IReadOnlyList<ClassJournalMonitoringAlertItemDto> Alerts);

public interface IClassJournalService
{
    Task<CourseJournalCreationContextDto> GetCourseJournalCreationContextAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default);

    Task<PagedResult<ClassJournalListItemDto>> GetClassJournalsPagedAsync(
        GetClassJournalsPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<ClassJournalDetailDto> GetClassJournalDetailAsync(
        Guid electronicClassJournalId,
        CancellationToken cancellationToken = default);

    Task<ClassJournalMonitoringSummaryDto> GetMonitoringSummaryAsync(
        GetClassJournalMonitoringSummaryQuery query,
        CancellationToken cancellationToken = default);

    Task<ExportedFileDto> ExportClassJournalsReportAsync(
        ExportClassJournalsReportQuery query,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateClassJournalAsync(
        CreateClassJournalCommand command,
        CancellationToken cancellationToken = default);

    Task UpdateClassJournalAsync(
        UpdateClassJournalCommand command,
        CancellationToken cancellationToken = default);

    Task ConfirmClassJournalByLecturerAsync(
        ConfirmClassJournalByLecturerCommand command,
        CancellationToken cancellationToken = default);

    Task VerifyClassJournalByClassManagerAsync(
        VerifyClassJournalByClassManagerCommand command,
        CancellationToken cancellationToken = default);

    Task ReopenClassJournalAsync(
        ReopenClassJournalCommand command,
        CancellationToken cancellationToken = default);

    Task DeleteDraftClassJournalAsync(
        DeleteDraftClassJournalCommand command,
        CancellationToken cancellationToken = default);
}
