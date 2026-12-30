using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Grade;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Grade;

public sealed record ComponentGradeOverviewKpiDto(
    bool IsStudentSelfView,
    int TotalSheetsOrOfferingsCount,
    int DraftOrReturnedSheetsCount,
    int PendingFacultyConfirmCount,
    int FacultyConfirmedSheetsCount,
    int OpenCorrectionRequestsCount,
    int PendingQldtReopenRequestsCount,
    int ConfirmedEligibleBpStudentsCount,
    int ConfirmedIneligibleBpStudentsCount);

public sealed record GradeCourseCandidateOptionDto(
    Guid CourseOfferingId,
    string CourseOfferingCode,
    string SubjectCode,
    string SubjectName,
    string SemesterCode,
    string SemesterName,
    string FacultyName,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    bool HasPractice,
    LecturerAssignmentRole MyAssignmentRole,
    int ActiveStudentsCount,
    Guid? ExistingGradeSheetId,
    ComponentGradeSheetStatus? CurrentStatus,
    string DisplayLabel);

public sealed record ComponentGradeSheetListItemDto(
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
    bool HasPractice,
    string AssignedLecturersSummary,
    ComponentGradeSheetStatus ComponentStatus,
    int ConfirmationVersion,
    int TotalStudentsCount,
    int CompletedBpCount,
    int EligibleBpCount,
    int IneligibleBpCount,
    bool HasOpenCorrectionRequest,
    GradeCorrectionRequestStatus? OpenCorrectionStatus,
    DateTimeOffset? LastSubmittedAt,
    string? LastSubmittedByFullName,
    DateTimeOffset? FacultyConfirmedAt,
    string? FacultyConfirmedByFullName,
    bool CanCurrentUserEdit,
    bool CanCurrentUserConfirmFaculty);

public sealed record ComponentGradeEntryDto(
    Guid Id,
    Guid GradeSheetId,
    Guid StudentId,
    int RosterOrderNumber,
    string StudentCode,
    string StudentFullName,
    string SnapshotClassCode,
    bool IsActiveInRoster,
    decimal? RegularScore,
    decimal? PracticeScore,
    decimal? MidtermScore,
    decimal? RoundedBp,
    bool? IsBpEligible,
    string? EntryNote,
    bool IsFacultyConfirmed,
    DateTimeOffset? FacultyConfirmedAt,
    bool IsUnlockedForCorrection,
    Guid? ActiveCorrectionRequestId,
    string? LastEnteredByFullName,
    DateTimeOffset? LastEnteredAt,
    bool CanCurrentUserEditRow);

public sealed record GradeCorrectionRequestItemDto(
    Guid Id,
    Guid GradeEntryId,
    Guid StudentId,
    string StudentCode,
    string StudentFullName,
    decimal? CurrentRegularScore,
    decimal? CurrentPracticeScore,
    decimal? CurrentMidtermScore,
    decimal? CurrentRoundedBp,
    decimal? ProposedRegularScore,
    decimal? ProposedPracticeScore,
    decimal? ProposedMidtermScore,
    string? ItemReason);

public sealed record GradeCorrectionRequestDto(
    Guid Id,
    string Code,
    Guid GradeSheetId,
    string GradeSheetCode,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    string SubjectCode,
    string SubjectName,
    string ClassCode,
    string FacultyName,
    bool HasPractice,
    GradeCorrectionRequestStatus Status,
    string RequestedByFullName,
    string RequestReason,
    DateTimeOffset RequestedAt,
    string? FacultyReviewedByFullName,
    string? FacultyReviewNote,
    DateTimeOffset? FacultyReviewedAt,
    string? QldtProcessedByFullName,
    string? QldtDecisionNote,
    DateTimeOffset? QldtProcessedAt,
    string? ResubmittedByFullName,
    string? ResubmissionNote,
    DateTimeOffset? ResubmittedAt,
    string? CompletedByFullName,
    DateTimeOffset? CompletedAt,
    bool CanCurrentUserReviewByFaculty,
    bool CanCurrentUserProcessByQldt,
    IReadOnlyList<GradeCorrectionRequestItemDto> Items);

public sealed record GradeChangeHistoryItemDto(
    Guid Id,
    Guid GradeEntryId,
    Guid StudentId,
    string StudentCode,
    string StudentFullName,
    GradeChangeComponentType ComponentType,
    decimal? OldScore,
    decimal? NewScore,
    Guid? GradeCorrectionRequestId,
    string ChangedByUserName,
    string ChangedByFullName,
    string? Reason,
    DateTimeOffset ChangedAt);

public sealed record ComponentGradeSheetDetailDto(
    Guid Id,
    string Code,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    string AcademicYearCode,
    string AcademicYearName,
    string SemesterCode,
    string SemesterName,
    Guid FacultyId,
    string FacultyCode,
    string FacultyName,
    string SubjectCode,
    string SubjectName,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    bool HasPractice,
    string MainLecturerName,
    IReadOnlyList<string> SupportingLecturerNames,
    ComponentGradeSheetStatus ComponentStatus,
    int ConfirmationVersion,
    int TotalStudentsCount,
    int CompletedBpCount,
    int EligibleBpCount,
    int IneligibleBpCount,
    string? LastSubmittedByFullName,
    DateTimeOffset? LastSubmittedAt,
    string? SubmissionNote,
    string? LastReturnedByFullName,
    DateTimeOffset? LastReturnedAt,
    string? ReturnReason,
    string? FacultyConfirmedByFullName,
    DateTimeOffset? FacultyConfirmedAt,
    string? FacultyConfirmationNote,
    bool CanCurrentUserEditScores,
    bool CanCurrentUserSubmitToFaculty,
    bool CanCurrentUserConfirmOrReturnFaculty,
    bool CanCurrentUserRequestCorrection,
    IReadOnlyList<ComponentGradeEntryDto> Entries,
    IReadOnlyList<GradeCorrectionRequestDto> CorrectionRequests,
    IReadOnlyList<GradeChangeHistoryItemDto> ChangeHistories);

public sealed record StudentSelfComponentGradeItemDto(
    Guid CourseOfferingId,
    string CourseOfferingCode,
    string SemesterCode,
    string SemesterName,
    string SubjectCode,
    string SubjectName,
    string FacultyName,
    string ClassCode,
    bool HasPractice,
    decimal? RegularScore,
    decimal? PracticeScore,
    decimal? MidtermScore,
    decimal? RoundedBp,
    bool? IsBpEligible,
    string? EntryNote,
    DateTimeOffset? FacultyConfirmedAt);

public sealed record ComponentGradeRowInputDto(
    Guid GradeEntryId,
    decimal? RegularScore,
    decimal? PracticeScore,
    decimal? MidtermScore,
    string? EntryNote = null);

public sealed record GradeCorrectionRequestItemInputDto(
    Guid GradeEntryId,
    decimal? ProposedRegularScore,
    decimal? ProposedPracticeScore,
    decimal? ProposedMidtermScore,
    string? ItemReason = null);

public sealed record ComponentGradeExcelImportResultDto(
    int TotalRowsProcessed,
    int UpdatedStudentsCount,
    int UnchangedStudentsCount,
    string SummaryMessage);

public sealed record ExportedGradeFileDto(
    string FileName,
    string ContentType,
    byte[] FileBytes);

/// <summary>
/// Application boundary for Slice 4: Component Grades (KTTX, TH, GHP -> Rounded BP), Excel Template/Import/Export,
/// Faculty Confirmation, Controlled 3-Party Post-Confirmation Correction Workflow, and Student Self-View (FR-GR-001..012, FR-GR-022).
/// </summary>
public interface IComponentGradeService
{
    Task<ComponentGradeOverviewKpiDto> GetOverviewAsync(
        Guid? semesterIdFilter,
        Guid? facultyIdFilter,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GradeCourseCandidateOptionDto>> GetLecturerAssignedOfferingsAsync(
        Guid? semesterIdFilter,
        CancellationToken cancellationToken = default);

    Task<PagedResult<ComponentGradeSheetListItemDto>> GetGradeSheetsPagedAsync(
        GetComponentGradeSheetsPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<ComponentGradeSheetDetailDto> GetGradeSheetDetailAsync(
        Guid gradeSheetId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StudentSelfComponentGradeItemDto>> GetMyStudentConfirmedComponentGradesAsync(
        Guid? semesterIdFilter,
        CancellationToken cancellationToken = default);

    Task<PagedResult<GradeCorrectionRequestDto>> GetCorrectionRequestsPagedAsync(
        GetGradeCorrectionRequestsPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<ExportedGradeFileDto> BuildExcelImportTemplateAsync(
        Guid gradeSheetId,
        CancellationToken cancellationToken = default);

    Task<ExportedGradeFileDto> ExportComponentGradeSheetAsync(
        Guid gradeSheetId,
        ComponentGradeExportFormat format,
        CancellationToken cancellationToken = default);

    Task<Guid> EnsureOrOpenComponentGradeSheetAsync(
        EnsureOrOpenComponentGradeSheetCommand command,
        CancellationToken cancellationToken = default);

    Task SaveComponentGradeEntriesAsync(
        SaveComponentGradeEntriesCommand command,
        CancellationToken cancellationToken = default);

    Task<ComponentGradeExcelImportResultDto> ImportComponentGradesFromExcelAsync(
        ImportComponentGradesFromExcelCommand command,
        CancellationToken cancellationToken = default);

    Task SubmitComponentGradeSheetToFacultyAsync(
        SubmitComponentGradeSheetToFacultyCommand command,
        CancellationToken cancellationToken = default);

    Task ConfirmComponentGradeSheetByFacultyAsync(
        ConfirmComponentGradeSheetByFacultyCommand command,
        CancellationToken cancellationToken = default);

    Task ReturnComponentGradeSheetByFacultyAsync(
        ReturnComponentGradeSheetByFacultyCommand command,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateGradeCorrectionRequestAsync(
        CreateGradeCorrectionRequestCommand command,
        CancellationToken cancellationToken = default);

    Task ReviewGradeCorrectionRequestByFacultyAsync(
        ReviewGradeCorrectionRequestByFacultyCommand command,
        CancellationToken cancellationToken = default);

    Task ProcessGradeCorrectionRequestByQldtAsync(
        ProcessGradeCorrectionRequestByQldtCommand command,
        CancellationToken cancellationToken = default);
}
