using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Features.System;
using QuanLyThi_ASET.Domain.Notification;
using QuanLyThi_ASET.Infrastructure.Email;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;
using QuanLyThi_ASET.Infrastructure.Persistence.Examination;
using QuanLyThi_ASET.Infrastructure.Persistence.Grade;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence;

/// <summary>
/// Queries live SQL Server schema migrations, durable Outbox/BackgroundJob counts, SMTP readiness, and worker heartbeat.
/// </summary>
public sealed class SystemHealthQueryService(
    IdentityDbContext identityDb,
    PersonnelDbContext personnelDb,
    AcademicDbContext academicDb,
    ExaminationDbContext examinationDb,
    GradeDbContext gradeDb,
    NotificationDbContext notificationDb,
    AuditDbContext auditDb,
    IBusinessClock clock,
    IHostEnvironment environment,
    IOptions<SmtpOptions> smtpOptions,
    IBackgroundWorkerHeartbeat workerHeartbeat) : ISystemHealthQueryService
{
    private static readonly TimeSpan MaxWorkerSilence = TimeSpan.FromMinutes(2);

    public async Task<SystemStatusReportDto> GetSystemStatusAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.BusinessNow;
        var contexts = new IBoundedDbContext[]
        {
            identityDb,
            personnelDb,
            academicDb,
            examinationDb,
            gradeDb,
            notificationDb,
            auditDb
        };

        bool sqlConnected = false;
        string? sqlError = null;
        var schemaStatuses = new List<SchemaMigrationStatusDto>(contexts.Length);
        int pendingOutbox = 0;
        int failedOutbox = 0;
        int pendingJobs = 0;
        int failedJobs = 0;

        try
        {
            sqlConnected = await auditDb.Database.CanConnectAsync(cancellationToken);
            if (sqlConnected)
            {
                foreach (var ctx in contexts)
                {
                    var db = ctx.AsDbContext.Database;
                    var allMigrations = db.GetMigrations().ToList();
                    int appliedCount = 0;
                    int pendingCount = 0;

                    if (allMigrations.Count > 0)
                    {
                        var applied = await db.GetAppliedMigrationsAsync(cancellationToken);
                        appliedCount = applied.Count();
                        pendingCount = Math.Max(0, allMigrations.Count - appliedCount);
                    }

                    schemaStatuses.Add(new SchemaMigrationStatusDto(
                        ctx.SchemaName,
                        ctx.GetType().Name,
                        appliedCount,
                        pendingCount,
                        pendingCount == 0));
                }

                var notificationReady = schemaStatuses
                    .FirstOrDefault(s => s.SchemaName == notificationDb.SchemaName);

                if (notificationReady is { AppliedMigrationsCount: > 0, PendingMigrationsCount: 0 })
                {
                    pendingOutbox = await notificationDb.OutboxMessages
                        .CountAsync(x => x.Status == DurableWorkStatus.Pending, cancellationToken);
                    failedOutbox = await notificationDb.OutboxMessages
                        .CountAsync(x => x.Status == DurableWorkStatus.Failed, cancellationToken);
                    pendingJobs = await notificationDb.BackgroundJobs
                        .CountAsync(x => x.Status == DurableWorkStatus.Pending, cancellationToken);
                    failedJobs = await notificationDb.BackgroundJobs
                        .CountAsync(x => x.Status == DurableWorkStatus.Failed, cancellationToken);
                }
            }
            else
            {
                sqlError = "Không thể mở kết nối tới máy chủ SQL Server.";
            }
        }
        catch (Exception ex)
        {
            sqlConnected = false;
            sqlError = $"Lỗi kiểm tra kết nối SQL Server: {ex.Message}";
        }

        if (schemaStatuses.Count == 0)
        {
            foreach (var ctx in contexts)
            {
                schemaStatuses.Add(new SchemaMigrationStatusDto(
                    ctx.SchemaName,
                    ctx.GetType().Name,
                    0,
                    ctx.AsDbContext.Database.GetMigrations().Count(),
                    false));
            }
        }

        var smtp = smtpOptions.Value;
        var smtpConfigured = smtp.Enabled && !string.IsNullOrWhiteSpace(smtp.Host);
        var smtpSummary = smtpConfigured
            ? $"{smtp.Host}:{smtp.Port} (SSL: {(smtp.UseSsl ? "Bật" : "Tắt")})"
            : "Chế độ mô phỏng nội bộ (Chưa bật máy chủ SMTP gửi thư ngoài)";

        var lastHeartbeat = workerHeartbeat.LastHeartbeatAt.HasValue
            ? TimeZoneInfo.ConvertTime(workerHeartbeat.LastHeartbeatAt.Value, clock.BusinessTimeZone)
            : (DateTimeOffset?)null;

        return new SystemStatusReportDto(
            ProjectName: "QuanLyThi_ASET",
            DisplayName: "Phần mềm quản lý điểm và quản lý thi",
            InstitutionName: "Học viện Kỹ thuật và Công nghệ An ninh",
            EnvironmentName: environment.EnvironmentName,
            BusinessTimeZoneId: "Asia/Ho_Chi_Minh (UTC+07:00)",
            CurrentBusinessTime: now,
            IsSqlServerConnected: sqlConnected,
            SqlServerError: sqlError,
            Schemas: schemaStatuses,
            IsSmtpConfigured: smtpConfigured,
            SmtpHostSummary: smtpSummary,
            IsBackgroundWorkerHealthy: workerHeartbeat.IsHealthy(clock.UtcNow, MaxWorkerSilence),
            LastWorkerHeartbeatBusinessTime: lastHeartbeat,
            PendingOutboxCount: pendingOutbox,
            FailedOutboxCount: failedOutbox,
            PendingBackgroundJobsCount: pendingJobs,
            FailedBackgroundJobsCount: failedJobs);
    }
}
