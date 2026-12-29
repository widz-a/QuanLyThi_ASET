using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Academic;

public sealed record EligibilityOverviewKpiDto(
    int TotalApprovalRecordsCount,
    int DraftOrReturnedRecordsCount,
    int PendingHomeroomApprovalCount,
    int ApprovedLatestRecordsCount,
    int OfferingsWithoutReviewCount,
    int TotalApprovedEligibleStudentsCount,
    decimal CurrentMaxAllowedAbsenceRatePercent,
    decimal CurrentMinRequiredBp);

public sealed record EligibilityCourseCandidateOptionDto(
    Guid CourseOfferingId,
    string CourseOfferingCode,
    string SubjectCode,
    string SubjectName,
    string SemesterCode,
    string SemesterName,
    string FacultyName,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    int ActiveStudentsCount,
    Guid? LatestApprovalRecordId,
    int? LatestVersionNumber,
    EligibilityApprovalStatus? LatestStatus,
    string DisplayLabel);

public sealed record EligibilityApprovalListItemDto(
    Guid Id,
    string Code,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    string SubjectCode,
    string SubjectName,
    Guid SemesterId,
    string SemesterCode,
    string SemesterName,
    Guid FacultyId,
    string FacultyCode,
    string FacultyName,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    int VersionNumber,
    bool IsLatestVersionForOffering,
    EligibilityApprovalStatus Status,
    int TotalStudentsCount,
    int EligibleCount,
    int IneligibleCount,
    int NeedsDataCount,
    string PreparedByFullName,
    DateTimeOffset PreparedAt,
    DateTimeOffset LastEvaluatedAt,
    string? ActiveHomeroomTeacherName,
    string? ApprovedByFullName,
    DateTimeOffset? ApprovedAt,
    string? ReturnReason,
    bool CanCurrentUserApproveOrReturn,
    bool HasFrozenSnapshot);

public sealed record EligibilityAssessmentItemDto(
    Guid Id,
    Guid ApprovalRecordId,
    Guid CourseOfferingId,
    Guid StudentId,
    int RosterOrderNumber,
    string StudentCode,
    string StudentFullName,
    Guid SnapshotClassId,
    string SnapshotClassCode,
    EligibilityClassification Classification,
    StudentStatus StudentStatusAtEvaluation,
    bool IsStudentStatusValid,
    int ConfirmedJournalSessionsCount,
    int UnconfirmedJournalSessionsCount,
    int MissingScheduleJournalCount,
    int TotalPlannedPeriods,
    int AttendedPeriods,
    int ExcusedAbsentPeriods,
    int UnexcusedAbsentPeriods,
    int TotalAbsentPeriods,
    int EvaluatedAbsentPeriods,
    decimal? AttendanceRate,
    decimal? AttendanceRatePercentage,
    AttendanceEligibilityOutcome AttendanceEligibilityResult,
    bool? IsAttendanceEligible,
    decimal? ComponentGradeBp,
    bool IsComponentGradeConfirmed,
    bool? IsBpEligible,
    IReadOnlyList<string> ReasonCodes,
    string ReasonDisplaySummary,
    string? ReviewerComparisonNote,
    DateTimeOffset AssessedAt);

public sealed record EligibilityWorkflowHistoryItemDto(
    Guid Id,
    int VersionNumber,
    EligibilityWorkflowActionType ActionType,
    EligibilityApprovalStatus? FromStatus,
    EligibilityApprovalStatus ToStatus,
    string ActorUserName,
    string ActorFullName,
    string? ReasonOrNote,
    DateTimeOffset OccurredAt);

public sealed record EligibilityVersionLinkDto(
    Guid ApprovalRecordId,
    string Code,
    int VersionNumber,
    EligibilityApprovalStatus Status,
    int EligibleCount,
    int IneligibleCount,
    int NeedsDataCount,
    DateTimeOffset PreparedAt,
    DateTimeOffset? ApprovedAt,
    string? ApprovedByFullName);

public sealed record ApprovalSnapshotSummaryDto(
    Guid SnapshotId,
    Guid ApprovalRecordId,
    int VersionNumber,
    string DocumentCode,
    DateTimeOffset ApprovedAt,
    string ApprovedByFullName,
    Guid HomeroomAssignmentId,
    int TotalStudentsCount,
    int EligibleCount,
    int IneligibleCount,
    decimal MaxAllowedAbsenceRatePercent,
    bool IncludeExcusedAbsencesInLimit,
    decimal MinRequiredBp,
    string IntegrityHashSha256,
    bool IsIntegrityVerified);

public sealed record ApprovalSnapshotStudentItemDto(
    Guid Id,
    Guid StudentId,
    int RosterOrderNumber,
    string StudentCode,
    string StudentFullName,
    string SnapshotClassCode,
    EligibilityClassification Classification,
    StudentStatus StudentStatus,
    decimal? ComponentGradeBp,
    bool IsComponentGradeConfirmed,
    int TotalPlannedPeriods,
    int ConfirmedSessionsCount,
    int AttendedPeriods,
    int ExcusedAbsentPeriods,
    int UnexcusedAbsentPeriods,
    int TotalAbsentPeriods,
    int EvaluatedAbsentPeriods,
    decimal? AttendanceRate,
    decimal? AttendanceRatePercentage,
    bool IsAttendanceEligible,
    DateTimeOffset AssessedAt,
    string ReasonSummary,
    string? ReviewerComparisonNote);

public sealed record ApprovalSnapshotDetailDto(
    ApprovalSnapshotSummaryDto Summary,
    string InstitutionName,
    string AcademicYearCode,
    string AcademicYearName,
    string SemesterCode,
    string SemesterName,
    string FacultyCode,
    string FacultyName,
    string SubjectCode,
    string SubjectName,
    string CourseOfferingCode,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    string PreparedByFullName,
    DateTimeOffset PreparedAt,
    string? ApprovalNotes,
    string FullDocumentSnapshotJson,
    IReadOnlyList<ApprovalSnapshotStudentItemDto> StudentItems);

public sealed record EligibilityApprovalDetailDto(
    Guid Id,
    string Code,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    string InstitutionName,
    string AcademicYearCode,
    string AcademicYearName,
    string SemesterCode,
    string SemesterName,
    string FacultyCode,
    string FacultyName,
    string SubjectCode,
    string SubjectName,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    int VersionNumber,
    Guid? PreviousApprovalRecordId,
    string? ReevaluationReason,
    EligibilityApprovalStatus Status,
    int TotalStudentsCount,
    int EligibleCount,
    int IneligibleCount,
    int NeedsDataCount,
    decimal MaxAllowedAbsenceRatePercent,
    bool IncludeExcusedAbsencesInRate,
    decimal MinRequiredBp,
    bool UsesDevelopmentDemoBpSample,
    string PreparedByFullName,
    DateTimeOffset PreparedAt,
    DateTimeOffset LastEvaluatedAt,
    string? SubmittedByFullName,
    DateTimeOffset? SubmittedAt,
    string? SubmissionNote,
    string? ReturnedByFullName,
    DateTimeOffset? ReturnedAt,
    string? ReturnReason,
    string? ActiveHomeroomStaffCode,
    string? ActiveHomeroomStaffName,
    string? ApprovedByFullName,
    DateTimeOffset? ApprovedAt,
    Guid? VerifiedHomeroomAssignmentId,
    string? ApprovalNotes,
    bool CanCurrentUserRefreshOrEditNotes,
    bool CanCurrentUserSubmitToHomeroom,
    bool CanCurrentUserApproveOrReturn,
    bool CanCurrentUserCreateReevaluation,
    ApprovalSnapshotSummaryDto? FrozenSnapshot,
    IReadOnlyList<EligibilityAssessmentItemDto> Assessments,
    IReadOnlyList<EligibilityWorkflowHistoryItemDto> WorkflowHistories,
    IReadOnlyList<EligibilityVersionLinkDto> AllCourseVersions);

public sealed record ExportedEligibilityReportDto(
    string FileName,
    string ContentType,
    byte[] FileBytes);

/// <summary>
/// Application boundary for Slice 3D: Exam Eligibility Assessment, Homeroom Final Approval,
/// Immutable ApprovalSnapshot persistence, Re-evaluation Versioning, and Excel/PDF Export (FR-ELG-001..011, FR-EX-015).
/// </summary>
public interface IExamEligibilityService
{
    Task<EligibilityOverviewKpiDto> GetOverviewKpisAsync(
        GetEligibilityOverviewQuery query,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EligibilityCourseCandidateOptionDto>> GetManageableCourseOfferingsForEligibilityAsync(
        Guid? semesterIdFilter,
        CancellationToken cancellationToken = default);

    Task<PagedResult<EligibilityApprovalListItemDto>> GetEligibilityReviewsPagedAsync(
        GetEligibilityReviewsPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<EligibilityApprovalDetailDto> GetEligibilityReviewDetailAsync(
        Guid approvalRecordId,
        CancellationToken cancellationToken = default);

    Task<ApprovalSnapshotDetailDto> GetApprovalSnapshotDetailAsync(
        Guid approvalRecordId,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateOrRefreshEligibilityReviewAsync(
        CreateOrRefreshEligibilityReviewCommand command,
        CancellationToken cancellationToken = default);

    Task UpdateAssessmentReviewerNoteAsync(
        UpdateAssessmentReviewerNoteCommand command,
        CancellationToken cancellationToken = default);

    Task SubmitEligibilityReviewToHomeroomAsync(
        SubmitEligibilityReviewToHomeroomCommand command,
        CancellationToken cancellationToken = default);

    Task ReturnEligibilityReviewByHomeroomAsync(
        ReturnEligibilityReviewByHomeroomCommand command,
        CancellationToken cancellationToken = default);

    Task<Guid> ApproveEligibilityReviewByHomeroomAsync(
        ApproveEligibilityReviewByHomeroomCommand command,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateReevaluationVersionAsync(
        CreateReevaluationVersionCommand command,
        CancellationToken cancellationToken = default);

    Task<ExportedEligibilityReportDto> ExportEligibilityApprovalRecordAsync(
        ExportEligibilityApprovalRecordQuery query,
        CancellationToken cancellationToken = default);
}
