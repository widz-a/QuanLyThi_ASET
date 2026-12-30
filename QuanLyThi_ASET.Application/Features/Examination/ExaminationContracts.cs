using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Examination;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Examination;

public sealed record ExamOverviewKpiDto(
    bool IsStudentSelfView,
    bool IsInvigilatorPrimaryView,
    int TotalExamsCount,
    int DraftExamsCount,
    int PublishedOrInProgressExamsCount,
    int TotalActiveRoomsCount,
    int TotalScheduledSubjectExamsCount,
    int TotalActiveCandidatesCount,
    int TotalRemovedIneligibleCandidatesCount);

public sealed record ExamRoomItemDto(
    Guid Id,
    string Code,
    string Name,
    string BuildingOrLocation,
    int Capacity,
    bool IsActive,
    string? Notes,
    int ActiveSessionAllocationsCount);

public sealed record EligibleCourseOfferingForExamOptionDto(
    Guid CourseOfferingId,
    string CourseOfferingCode,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    Guid FacultyId,
    string FacultyName,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    Guid ApprovalSnapshotId,
    int ApprovalVersionNumber,
    string ApprovalDocumentCode,
    int EligibleCandidatesCount,
    DateTimeOffset ApprovedAt,
    string ApprovedByFullName,
    string DisplayLabel);

public sealed record StaffInvigilatorOptionDto(
    Guid StaffId,
    string StaffCode,
    string FullName,
    string UnitName,
    string? PositionTitle,
    bool HasLinkedAccount,
    string DisplayLabel);

public sealed record FacultyOralLecturerOptionDto(
    Guid LecturerId,
    Guid StaffId,
    Guid FacultyId,
    string FacultyCode,
    string FacultyName,
    string StaffCode,
    string FullName,
    string DisplayLabel);

public sealed record ExamStaffingLookupsDto(
    IReadOnlyList<StaffInvigilatorOptionDto> ActiveStaffOptions,
    IReadOnlyList<FacultyOralLecturerOptionDto> ActiveLecturerOptions);

public sealed record ExamConflictItemDto(
    string ConflictCategory,
    string ResourceDisplay,
    string Message);

public sealed record ExamScheduleCheckResultDto(
    IReadOnlyList<ExamConflictItemDto> BlockingConflicts,
    IReadOnlyList<string> TimetableAdvisoryWarnings)
{
    public bool HasBlockingConflicts => BlockingConflicts.Count > 0;
}

public sealed record ExamListItemDto(
    Guid Id,
    string Code,
    string Name,
    string AcademicYearCode,
    Guid SemesterId,
    string SemesterCode,
    string SemesterName,
    ExamType ExamType,
    ExamStatus Status,
    bool IsCancelled,
    DateOnly StartDate,
    DateOnly EndDate,
    int SubjectExamsCount,
    int ScheduledSessionsCount,
    int AllocatedRoomsCount,
    int ActiveCandidatesCount,
    int RemovedCandidatesCount,
    DateTimeOffset? PublishedAt,
    string? PublishedByFullName,
    string? Description,
    bool CanCurrentUserManage);

public sealed record OralLecturerAssignedDto(
    Guid LecturerId,
    Guid StaffId,
    string StaffCode,
    string FullName);

public sealed record SessionRoomDetailDto(
    Guid Id,
    Guid ExamRoomId,
    int RoomOrderNumber,
    string RoomCode,
    string RoomName,
    string BuildingOrLocation,
    int RoomCapacity,
    int AssignedCandidateCount,
    Guid ClassId,
    string ClassCode,
    string? FirstSbd,
    string? LastSbd,
    Guid? Invigilator1StaffId,
    string? Invigilator1Display,
    Guid? Invigilator2StaffId,
    string? Invigilator2Display,
    IReadOnlyList<OralLecturerAssignedDto> RequiredOralLecturers,
    bool IsStaffingComplete);

public sealed record ExamCandidateItemDto(
    Guid Id,
    Guid StudentId,
    string StudentCode,
    string StudentFullName,
    string ClassCode,
    int RosterOrderNumber,
    int CandidateOrderNumber,
    string CandidateNumberSbd,
    decimal ComponentGradeBp,
    Guid? SessionRoomId,
    string? AssignedRoomCode,
    string? PreviousRoomCode,
    ExamCandidateStatus EligibilityStatus,
    DateTimeOffset? RemovedAt,
    string? RemovalReason,
    string? RemovalDetectionSource);

public sealed record SubjectExamDetailDto(
    Guid Id,
    Guid ExamId,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    Guid FacultyId,
    string FacultyCode,
    string FacultyName,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    ExamFormat ExamFormat,
    int DurationMinutes,
    bool RequiresPhysicalRoom,
    bool RequiresFacultyLecturerPresence,
    Guid? SourceApprovalSnapshotId,
    int? SourceApprovalVersionNumber,
    string? SourceApprovalDocumentCode,
    int ActiveCandidateCount,
    int RemovedCandidateCount,
    string? Notes,
    Guid? SessionId,
    DateOnly? SessionDate,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string? SessionNotes,
    IReadOnlyList<SessionRoomDetailDto> Rooms,
    IReadOnlyList<ExamCandidateItemDto> Candidates,
    IReadOnlyList<string> TimetableAdvisoryWarnings,
    bool IsReadyForPublish,
    string ReadinessMessage);

public sealed record ExamScheduleHistoryItemDto(
    Guid Id,
    ExamScheduleChangeType ChangeType,
    string? SubjectDisplay,
    string? ClassCode,
    string? StudentCode,
    string Reason,
    string? BeforeSnapshotJson,
    string? AfterSnapshotJson,
    string ActorFullName,
    DateTimeOffset ChangedAt);

public sealed record ExamDetailDto(
    Guid Id,
    string Code,
    string Name,
    Guid AcademicYearId,
    string AcademicYearCode,
    string AcademicYearName,
    Guid SemesterId,
    string SemesterCode,
    string SemesterName,
    ExamType ExamType,
    ExamStatus Status,
    bool IsCancelled,
    string? CancellationReason,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Description,
    DateTimeOffset? PublishedAt,
    string? PublishedByFullName,
    DateTimeOffset? StartedInProgressAt,
    bool CanCurrentUserManage,
    bool CanCurrentUserPublish,
    IReadOnlyList<string> PublishBlockingIssues,
    IReadOnlyList<SubjectExamDetailDto> SubjectExams,
    IReadOnlyList<ExamScheduleHistoryItemDto> ChangeHistories);

public sealed record StudentSelfExamScheduleItemDto(
    Guid ExamId,
    string ExamCode,
    string ExamName,
    ExamType ExamType,
    ExamStatus ExamStatus,
    string SemesterCode,
    string SemesterName,
    string CourseOfferingCode,
    string SubjectCode,
    string SubjectName,
    ExamFormat ExamFormat,
    int DurationMinutes,
    DateOnly? SessionDate,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string RoomDisplay,
    string? BuildingOrLocation,
    string CandidateNumberSbd,
    ExamCandidateStatus EligibilityStatus,
    string? RemovalReason);

public sealed record StaffAssignedExamDutyItemDto(
    Guid ExamId,
    string ExamCode,
    string ExamName,
    ExamStatus ExamStatus,
    Guid SubjectExamId,
    string SubjectCode,
    string SubjectName,
    ExamFormat ExamFormat,
    string ClassCode,
    DateOnly SessionDate,
    TimeOnly StartTime,
    TimeOnly EndTime,
    Guid SessionRoomId,
    string RoomCode,
    string RoomName,
    string BuildingOrLocation,
    int AssignedCandidateCount,
    string DutyRoleLabel);

public sealed record SessionRoomStaffingInputDto(
    Guid SessionRoomId,
    Guid Invigilator1StaffId,
    Guid Invigilator2StaffId,
    IReadOnlyList<Guid>? RequiredOralLecturerIds = null);

public sealed record CandidateEligibilityReconcileResultDto(
    int CheckedCandidatesCount,
    int RemovedCandidatesCount,
    int AddedCandidatesCount,
    string SummaryMessage);

public sealed record ExportedExamFileDto(
    string FileName,
    string ContentType,
    byte[] FileBytes);

/// <summary>
/// Application boundary for Slice 5: Examination Rooms, Exam &amp; SubjectExam Scheduling, Sequential Room Allocation,
/// SBD Generation, Invigilator &amp; Oral Lecturer Staffing (with DEC-ADR-022 COI_THI / SessionRoom scope sync),
/// Date-Locked 4-Dimension Conflict Checks, In-Place Ineligibility Removal, Official Publication, and Excel/PDF Exports.
/// </summary>
public interface IExaminationService
{
    Task<ExamOverviewKpiDto> GetOverviewAsync(
        Guid? semesterIdFilter,
        Guid? facultyIdFilter,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ExamRoomItemDto>> GetExamRoomsAsync(
        bool onlyActive,
        string? searchTerm,
        CancellationToken cancellationToken = default);

    Task<ExamStaffingLookupsDto> GetStaffingLookupsAsync(
        Guid? facultyIdForOralLecturers,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EligibleCourseOfferingForExamOptionDto>> GetApprovedOfferingsForExamAsync(
        Guid semesterId,
        Guid? excludeExamId,
        CancellationToken cancellationToken = default);

    Task<PagedResult<ExamListItemDto>> GetExamsPagedAsync(
        GetExamsPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<ExamDetailDto> GetExamDetailAsync(
        Guid examId,
        CancellationToken cancellationToken = default);

    Task<ExamScheduleCheckResultDto> CheckSessionScheduleAsync(
        CheckExamSessionScheduleQuery query,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StudentSelfExamScheduleItemDto>> GetMyStudentExamScheduleAsync(
        Guid? semesterIdFilter,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffAssignedExamDutyItemDto>> GetMyAssignedExamDutiesAsync(
        Guid? semesterIdFilter,
        CancellationToken cancellationToken = default);

    Task<ExportedExamFileDto> ExportExamScheduleOrRoomRosterAsync(
        ExportExamScheduleOrRoomRosterQuery query,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateExamRoomAsync(
        CreateExamRoomCommand command,
        CancellationToken cancellationToken = default);

    Task UpdateExamRoomAsync(
        UpdateExamRoomCommand command,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateExamAsync(
        CreateExamCommand command,
        CancellationToken cancellationToken = default);

    Task UpdateExamHeaderAsync(
        UpdateExamHeaderCommand command,
        CancellationToken cancellationToken = default);

    Task CancelExamAsync(
        CancelExamCommand command,
        CancellationToken cancellationToken = default);

    Task<Guid> AddSubjectExamAsync(
        AddSubjectExamCommand command,
        CancellationToken cancellationToken = default);

    Task<ExamScheduleCheckResultDto> ScheduleSessionAndAllocateRoomsAsync(
        ScheduleSessionAndAllocateRoomsCommand command,
        CancellationToken cancellationToken = default);

    Task AssignSessionRoomStaffingAsync(
        AssignSessionRoomStaffingCommand command,
        CancellationToken cancellationToken = default);

    Task<CandidateEligibilityReconcileResultDto> ReconcileExamCandidatesEligibilityAsync(
        ReconcileExamCandidatesEligibilityCommand command,
        CancellationToken cancellationToken = default);

    Task PublishExamAsync(
        PublishExamCommand command,
        CancellationToken cancellationToken = default);

    Task StartExamInProgressAsync(
        StartExamInProgressCommand command,
        CancellationToken cancellationToken = default);
}
