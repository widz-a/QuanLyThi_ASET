using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Academic;

public sealed record AcademicYearItemDto(
    Guid Id,
    string Code,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent,
    bool IsActive,
    int SemestersCount);

public sealed record SemesterItemDto(
    Guid Id,
    Guid AcademicYearId,
    string AcademicYearCode,
    string AcademicYearName,
    string Code,
    string Name,
    int TermNumber,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent,
    bool IsActive,
    int CourseOfferingsCount);

public sealed record SubjectItemDto(
    Guid Id,
    string Code,
    string Name,
    Guid FacultyId,
    string FacultyCode,
    string FacultyName,
    bool DefaultHasPractice,
    string? Description,
    bool IsActive,
    int CourseOfferingsCount);

public sealed record ClassRosterCandidateDto(
    int OrderNumber,
    Guid StudentId,
    string StudentCode,
    string FullName,
    StudentStatus CurrentStatus,
    bool RecommendedInclude);

public sealed record CourseOfferingListItemDto(
    Guid Id,
    string Code,
    Guid SemesterId,
    string SemesterCode,
    string SemesterName,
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
    bool HasPractice,
    CourseOfferingStatus Status,
    Guid? MainLecturerId,
    string? MainLecturerName,
    int SupportingLecturersCount,
    int ActiveStudentsCount,
    int IncompleteDebtStudentsCount,
    DateTimeOffset? OpenedAt);

public sealed record CourseOfferingLecturerDto(
    Guid AssignmentId,
    Guid LecturerId,
    string StaffCode,
    string FullName,
    string FacultyName,
    string? AcademicTitle,
    LecturerAssignmentRole Role,
    DateTimeOffset AssignedAt,
    string AssignedBy);

public sealed record CourseOfferingRosterItemDto(
    Guid RosterEntryId,
    int RosterOrderNumber,
    Guid StudentId,
    string SnapshotStudentCode,
    string SnapshotStudentFullName,
    Guid SnapshotClassId,
    string SnapshotClassCode,
    string CurrentPlatoonCode,
    bool HasTransferredPlatoonSinceSnapshot,
    StudentStatus CurrentStudentStatus,
    RosterEnrollmentStatus EnrollmentStatus,
    StudentCourseCompletionStatus CompletionStatus,
    DateTimeOffset AddedAt,
    string AddedBy,
    DateTimeOffset? RemovedAt,
    string? RemovedBy,
    string? LastChangeReason);

public sealed record CourseOfferingRosterHistoryItemDto(
    Guid Id,
    Guid? StudentId,
    RosterChangeActionType ActionType,
    string ContentSummary,
    string? Reason,
    DateTimeOffset PerformedAt,
    string PerformedBy);

public sealed record CourseOfferingDetailDto(
    CourseOfferingListItemDto Offering,
    string? Notes,
    IReadOnlyList<CourseOfferingLecturerDto> ActiveLecturers,
    IReadOnlyList<CourseOfferingRosterItemDto> RosterEntries,
    IReadOnlyList<CourseOfferingRosterHistoryItemDto> RosterHistories);

public interface IAcademicService
{
    // Academic Years & Semesters
    Task<IReadOnlyList<AcademicYearItemDto>> GetAcademicYearsAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateAcademicYearAsync(CreateAcademicYearCommand command, CancellationToken cancellationToken = default);
    Task UpdateAcademicYearAsync(UpdateAcademicYearCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SemesterItemDto>> GetSemestersAsync(
        Guid? academicYearId,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateSemesterAsync(CreateSemesterCommand command, CancellationToken cancellationToken = default);
    Task UpdateSemesterAsync(UpdateSemesterCommand command, CancellationToken cancellationToken = default);

    // Subjects
    Task<PagedResult<SubjectItemDto>> GetSubjectsPagedAsync(
        GetSubjectsPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateSubjectAsync(CreateSubjectCommand command, CancellationToken cancellationToken = default);
    Task UpdateSubjectAsync(UpdateSubjectCommand command, CancellationToken cancellationToken = default);
    Task DeleteSubjectAsync(Guid subjectId, string reason, CancellationToken cancellationToken = default);

    // Course Offerings, Lecturer Assignments & Roster Snapshots
    Task<IReadOnlyList<ClassRosterCandidateDto>> PreviewClassCurrentRosterAsync(
        Guid classId,
        CancellationToken cancellationToken = default);

    Task<PagedResult<CourseOfferingListItemDto>> GetCourseOfferingsPagedAsync(
        GetCourseOfferingsPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<CourseOfferingDetailDto> GetCourseOfferingDetailAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default);

    Task<Guid> OpenCourseOfferingAsync(
        OpenCourseOfferingCommand command,
        CancellationToken cancellationToken = default);

    Task UpdateCourseOfferingLecturersAsync(
        UpdateCourseOfferingLecturersCommand command,
        CancellationToken cancellationToken = default);

    Task TransitionCourseOfferingStatusAsync(
        TransitionCourseOfferingStatusCommand command,
        CancellationToken cancellationToken = default);

    Task AddStudentToCourseRosterAsync(
        AddStudentToCourseRosterCommand command,
        CancellationToken cancellationToken = default);

    Task RemoveStudentFromCourseRosterAsync(
        RemoveStudentFromCourseRosterCommand command,
        CancellationToken cancellationToken = default);

    Task UpdateStudentCompletionStatusAsync(
        UpdateStudentCourseCompletionStatusCommand command,
        CancellationToken cancellationToken = default);
}
