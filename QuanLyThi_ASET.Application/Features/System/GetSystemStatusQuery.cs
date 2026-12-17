using MediatR;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.System;

public sealed record SchemaMigrationStatusDto(
    string SchemaName,
    string ContextName,
    int AppliedMigrationsCount,
    int PendingMigrationsCount,
    bool IsReady);

public sealed record SystemStatusReportDto(
    string ProjectName,
    string DisplayName,
    string InstitutionName,
    string EnvironmentName,
    string BusinessTimeZoneId,
    DateTimeOffset CurrentBusinessTime,
    bool IsSqlServerConnected,
    string? SqlServerError,
    IReadOnlyList<SchemaMigrationStatusDto> Schemas,
    bool IsSmtpConfigured,
    string SmtpHostSummary,
    bool IsBackgroundWorkerHealthy,
    DateTimeOffset? LastWorkerHeartbeatBusinessTime,
    int PendingOutboxCount,
    int FailedOutboxCount,
    int PendingBackgroundJobsCount,
    int FailedBackgroundJobsCount);

public interface ISystemHealthQueryService
{
    Task<SystemStatusReportDto> GetSystemStatusAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Queries operational readiness across SQL Server (7 bounded schemas), SMTP, and durable Background Jobs.
/// </summary>
[RequirePermission(PermissionCatalog.System.ViewHealth)]
public sealed record GetSystemStatusQuery : IQuery<SystemStatusReportDto>;

public sealed class GetSystemStatusQueryHandler(
    ISystemHealthQueryService systemHealthQueryService)
    : IRequestHandler<GetSystemStatusQuery, SystemStatusReportDto>
{
    public Task<SystemStatusReportDto> Handle(GetSystemStatusQuery request, CancellationToken cancellationToken)
        => systemHealthQueryService.GetSystemStatusAsync(cancellationToken);
}
