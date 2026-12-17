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
