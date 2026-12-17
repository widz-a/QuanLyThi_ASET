using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Personnel;

public sealed record FacultyItemDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    int ActiveLecturersCount);

public sealed record StaffLookupItemDto(
    Guid Id,
    string StaffCode,
    string FullName,
    string UnitName,
    string? PositionTitle,
    Guid? FacultyId,
    Guid? UserId,
    bool IsActive);

public sealed record LecturerItemDto(
    Guid LecturerId,
    Guid StaffId,
    string StaffCode,
    string FullName,
    Gender Gender,
    DateOnly? DateOfBirth,
    string? Email,
    string? PhoneNumber,
    Guid FacultyId,
    string FacultyCode,
    string FacultyName,
    string? PositionTitle,
    string? AcademicTitle,
    string? Specialization,
    Guid? UserId,
    bool IsActive);

public sealed record SchoolClassListItemDto(
    Guid Id,
    string Code,
    string Name,
    ClassType Type,
    string? CohortName,
    string? Description,
    bool IsActive,
    int ActiveStudentsCount,
    Guid? ActiveHomeroomStaffId,
    string? ActiveHomeroomStaffCode,
    string? ActiveHomeroomStaffName,
    DateTimeOffset? HomeroomAssignedAt);

public sealed record ClassMemberHistoryItemDto(
    Guid MembershipId,
    Guid StudentId,
    string StudentCode,
    string StudentFullName,
    StudentStatus StudentStatus,
    Guid ClassId,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    DateTimeOffset StartDate,
    DateTimeOffset? EndDate,
    string CreatedBy,
    string? EndedBy,
    string? Reason,
    string? EndReason);

public sealed record HomeroomHistoryItemDto(
    Guid AssignmentId,
    Guid ClassId,
    Guid StaffId,
    string StaffCode,
    string StaffFullName,
    DateTimeOffset StartAt,
    DateTimeOffset? EndAt,
    string AssignedBy,
    string? EndedBy,
    string? Reason,
    string? EndReason);

public sealed record SchoolClassDetailDto(
    SchoolClassListItemDto ClassInfo,
    IReadOnlyList<ClassMemberHistoryItemDto> ActiveMembers,
    IReadOnlyList<ClassMemberHistoryItemDto> MembershipHistory,
    IReadOnlyList<HomeroomHistoryItemDto> HomeroomHistory);

public sealed record StudentListItemDto(
    Guid Id,
    string StudentCode,
    string FullName,
    DateOnly DateOfBirth,
    Gender Gender,
    string Hometown,
    string? PhoneNumber,
    string? Email,
    Guid CurrentPlatoonClassId,
    string CurrentPlatoonCode,
    string CurrentPlatoonName,
    IReadOnlyList<string> ActiveCustomClassCodes,
    StudentStatus Status,
    Guid? UserId);

public sealed record StudentStatusHistoryItemDto(
    Guid Id,
    StudentStatus? PreviousStatus,
    StudentStatus NewStatus,
    DateOnly EffectiveDate,
    string Reason,
    DateTimeOffset ChangedAt,
    string ChangedBy);

public sealed record StudentDetailDto(
    StudentListItemDto Profile,
    IReadOnlyList<StudentStatusHistoryItemDto> StatusHistories,
    IReadOnlyList<ClassMemberHistoryItemDto> ClassMemberships);

public interface IPersonnelService
{
    // Faculties, Staff & Lecturers
    Task<IReadOnlyList<FacultyItemDto>> GetFacultiesAsync(
        string? searchTerm,
        bool includeInactive,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateFacultyAsync(CreateFacultyCommand command, CancellationToken cancellationToken = default);
    Task UpdateFacultyAsync(UpdateFacultyCommand command, CancellationToken cancellationToken = default);
    Task DeleteFacultyAsync(Guid facultyId, string reason, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffLookupItemDto>> GetStaffListAsync(
        string? searchTerm,
        bool activeOnly,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateStaffProfileAsync(CreateStaffProfileCommand command, CancellationToken cancellationToken = default);

    Task<PagedResult<LecturerItemDto>> GetLecturersPagedAsync(
        GetLecturersPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateLecturerAsync(CreateLecturerCommand command, CancellationToken cancellationToken = default);
    Task UpdateLecturerAsync(UpdateLecturerCommand command, CancellationToken cancellationToken = default);

    // Classes, Memberships & Homeroom Assignments
    Task<PagedResult<SchoolClassListItemDto>> GetClassesPagedAsync(
        GetClassesPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<SchoolClassDetailDto> GetClassDetailAsync(
        Guid classId,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateClassAsync(CreateClassCommand command, CancellationToken cancellationToken = default);
    Task UpdateClassAsync(UpdateClassCommand command, CancellationToken cancellationToken = default);
    Task DeleteClassAsync(Guid classId, string reason, CancellationToken cancellationToken = default);

    Task<Guid> AddStudentToCustomClassAsync(
        AddStudentToCustomClassCommand command,
        CancellationToken cancellationToken = default);

    Task EndCustomClassMembershipAsync(
        EndCustomClassMembershipCommand command,
        CancellationToken cancellationToken = default);

    Task<Guid> AssignHomeroomTeacherAsync(
        AssignHomeroomTeacherCommand command,
        CancellationToken cancellationToken = default);

    Task EndHomeroomAssignmentAsync(
        EndHomeroomAssignmentCommand command,
        CancellationToken cancellationToken = default);

    // Students & Status History
    Task<PagedResult<StudentListItemDto>> GetStudentsPagedAsync(
        GetStudentsPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<StudentDetailDto> GetStudentDetailAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    Task<Guid> CreateStudentAsync(CreateStudentCommand command, CancellationToken cancellationToken = default);
    Task UpdateStudentProfileAsync(UpdateStudentProfileCommand command, CancellationToken cancellationToken = default);
    Task ChangeStudentStatusAsync(ChangeStudentStatusCommand command, CancellationToken cancellationToken = default);
    Task TransferStudentPlatoonAsync(TransferStudentPlatoonCommand command, CancellationToken cancellationToken = default);
}
