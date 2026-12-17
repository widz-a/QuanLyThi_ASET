using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Infrastructure.Email;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;

namespace QuanLyThi_ASET.Infrastructure.HealthChecks;

public sealed class SqlServerDatabaseHealthCheck(AuditDbContext auditDbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await auditDbContext.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("Kết nối SQL Server ổn định.")
                : HealthCheckResult.Unhealthy("Không thể kết nối tới cơ sở dữ liệu SQL Server.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Lỗi kết nối SQL Server.", ex);
        }
    }
}

public sealed class SmtpConfigurationHealthCheck(IOptions<SmtpOptions> smtpOptions) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var opts = smtpOptions.Value;
        if (!opts.Enabled)
        {
            return Task.FromResult(HealthCheckResult.Healthy("SMTP đang ở chế độ mô phỏng nội bộ (Enabled = false)."));
        }

        return string.IsNullOrWhiteSpace(opts.Host)
            ? Task.FromResult(HealthCheckResult.Degraded("SMTP đã bật nhưng thiếu cấu hình Host."))
            : Task.FromResult(HealthCheckResult.Healthy($"SMTP đã cấu hình ({opts.Host}:{opts.Port})."));
    }
}

public sealed class BackgroundWorkerHealthCheck(
    IBackgroundWorkerHeartbeat heartbeat,
    IBusinessClock clock) : IHealthCheck
{
    private static readonly TimeSpan MaxSilence = TimeSpan.FromMinutes(2);

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (heartbeat.IsHealthy(clock.UtcNow, MaxSilence))
        {
            return Task.FromResult(HealthCheckResult.Healthy(
                $"Background Worker hoạt động bình thường (nhịp cuối: {heartbeat.LastHeartbeatAt:O})."));
        }

        return Task.FromResult(HealthCheckResult.Degraded(
            "Background Worker chưa ghi nhận nhịp hoạt động gần đây."));
    }
}
