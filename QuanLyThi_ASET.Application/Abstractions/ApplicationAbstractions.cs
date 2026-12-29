namespace QuanLyThi_ASET.Application.Abstractions;

/// <summary>
/// Business clock fixed to Asia/Ho_Chi_Minh (UTC+7) backed by .NET 8 TimeProvider (ADR-013).
/// </summary>
public interface IBusinessClock
{
    DateTimeOffset UtcNow { get; }
    DateTimeOffset BusinessNow { get; }
    TimeZoneInfo BusinessTimeZone { get; }
}

/// <summary>
/// Per-request / per-operation correlation identifier for troubleshooting without leaking stack traces.
/// </summary>
public interface ICorrelationContext
{
    string CorrelationId { get; }
}

/// <summary>
/// Authenticated actor snapshot for server-side RBAC, Data Scope and Audit Log recording.
/// </summary>
public interface ICurrentUserService
{
    bool IsAuthenticated { get; }
    Guid? UserId { get; }
    string? UserName { get; }
    string? FullName { get; }
    string? SessionKey { get; }
    string? IpAddress { get; }
    IReadOnlySet<string> Roles { get; }
    IReadOnlySet<string> Permissions { get; }

    bool HasPermission(string permission);
}

/// <summary>
/// Aggregated data scope boundaries for a multi-role user (SRS FR-IAM-003, FR-IAM-004, ADR-010).
/// </summary>
public sealed record UserDataScopeContext(
    bool HasInstitutionWideAcademicRead,
    bool HasInstitutionWideAcademicManage,
    bool HasInstitutionWideStudentManage,
    IReadOnlySet<Guid> FacultyIds,
    IReadOnlySet<Guid> HomeroomClassIds,
    IReadOnlySet<Guid> AssignedCourseOfferingIds,
    IReadOnlySet<Guid> InvigilatorSessionRoomIds,
    Guid? SelfStudentId,
    Guid? SelfStaffId,
    Guid? SelfLecturerId)
{
    public static readonly UserDataScopeContext Empty = new(
        false,
        false,
        false,
        new HashSet<Guid>(),
        new HashSet<Guid>(),
        new HashSet<Guid>(),
        new HashSet<Guid>(),
        null,
        null,
        null);
}

public interface IDataScopeService
{
    Task<UserDataScopeContext> GetCurrentUserScopeAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Coordinates a single shared SqlConnection and SqlTransaction across multiple bounded DbContexts (ADR-009).
/// </summary>
public interface ITransactionCoordinator
{
    Task<TResponse> ExecuteInTransactionAsync<TResponse>(
        Func<CancellationToken, Task<TResponse>> action,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Business audit writer into [Audit].[AuditLogs] (FR-AUD-001..004, ADR-014).
/// </summary>
public interface IAuditService
{
    Task RecordAsync(
        string action,
        string objectType,
        string objectId,
        object? beforeState = null,
        object? afterState = null,
        string? reason = null,
        CancellationToken cancellationToken = default);
}

public sealed record EmailMessage(
    string ToAddress,
    string Subject,
    string HtmlBody,
    string? PlainTextBody = null);

public interface IEmailService
{
    bool IsConfigured { get; }
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public interface IBackgroundWorkerHeartbeat
{
    DateTimeOffset? LastHeartbeatAt { get; }
    string WorkerName { get; }
    bool IsHealthy(DateTimeOffset now, TimeSpan maxSilence);
    void RecordHeartbeat(DateTimeOffset timestamp);
}

/// <summary>
/// Read-only snapshot of a student's Component Grade (BP) within a Course Offering (DEC-ADR-016 PROP-1.3).
/// Decouples Slice 3D (Exam Eligibility) from Slice 4 (Component Grades in [Grade] schema).
/// </summary>
public sealed record StudentComponentGradeSnapshotDto(
    Guid StudentId,
    decimal? RoundedBp,
    bool IsFacultyConfirmed,
    bool IsDevelopmentDemoSample = false);

/// <summary>
/// Cross-module read contract supplying Faculty-confirmed Component Grades (BP) to Exam Eligibility Assessment (FR-ELG-001, FR-ELG-003).
/// Before Slice 4 is populated (or when a Course Offering has no confirmed grade sheet), returns empty / IsFacultyConfirmed = false
/// so students are safely classified as NeedsData rather than falsely Eligible or Ineligible.
/// </summary>
public interface IComponentGradeReadProvider
{
    Task<IReadOnlyDictionary<Guid, StudentComponentGradeSnapshotDto>> GetComponentGradesForCourseOfferingAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Frozen eligible candidate item exposed to Slice 5 (Examination Management) from an approved <c>ApprovalSnapshot</c> (FR-ELG-010, FR-EX-015).
/// </summary>
public sealed record ApprovedExamCandidateItemDto(
    Guid StudentId,
    int RosterOrderNumber,
    string StudentCode,
    string StudentFullName,
    Guid SnapshotClassId,
    string SnapshotClassCode,
    decimal ComponentGradeBp,
    int TotalPlannedPeriods,
    int TotalAbsentPeriods,
    decimal AttendanceRate,
    DateTimeOffset AssessedAt);

/// <summary>
/// Official frozen candidate package from the latest Homeroom-approved <c>ApprovalSnapshot</c> of a Course Offering (FR-ELG-010, FR-EX-015).
/// </summary>
public sealed record ApprovedCourseEligibilityCandidatesDto(
    Guid ApprovalSnapshotId,
    Guid ApprovalRecordId,
    Guid CourseOfferingId,
    string CourseOfferingCode,
    Guid ClassId,
    string ClassCode,
    int VersionNumber,
    string DocumentCode,
    DateTimeOffset ApprovedAt,
    string ApprovedByFullName,
    Guid HomeroomAssignmentId,
    string IntegrityHashSha256,
    IReadOnlyList<ApprovedExamCandidateItemDto> EligibleCandidates);

/// <summary>
/// Cross-module read contract allowing Slice 5 (Examination) to retrieve the official list of Eligible candidates
/// strictly from the latest Homeroom-approved <c>ApprovalSnapshot</c>, eliminating any duplicate roster confirmation step (FR-ELG-010, FR-EX-015).
/// </summary>
public interface IEligibilityApprovedCandidateProvider
{
    Task<ApprovedCourseEligibilityCandidatesDto?> GetLatestApprovedCandidatesForCourseOfferingAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default);
}
