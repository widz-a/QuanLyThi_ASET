using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Domain.Notification;
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;

namespace QuanLyThi_ASET.Infrastructure.BackgroundJobs;

public sealed class BackgroundWorkerHeartbeat : IBackgroundWorkerHeartbeat
{
    private long _lastTicks;

    public string WorkerName => "DurableOutboxAndJobWorker";

    public DateTimeOffset? LastHeartbeatAt
    {
        get
        {
            var ticks = Interlocked.Read(ref _lastTicks);
            return ticks == 0 ? null : new DateTimeOffset(ticks, TimeSpan.Zero);
        }
    }

    public bool IsHealthy(DateTimeOffset now, TimeSpan maxSilence)
    {
        var last = LastHeartbeatAt;
        return last.HasValue && (now.ToUniversalTime() - last.Value) <= maxSilence;
    }

    public void RecordHeartbeat(DateTimeOffset timestamp)
    {
        Interlocked.Exchange(ref _lastTicks, timestamp.ToUniversalTime().Ticks);
    }
}

/// <summary>
/// SQL-backed durable background worker processing OutboxMessages and BackgroundJobs with bounded retry (ADR-008).
/// Uses UPDLOCK + READPAST semantics via SQL Server to remain safe across restarts without Redis or Hangfire.
/// </summary>
public sealed class DurableWorkHostedService(
    IServiceScopeFactory scopeFactory,
    IBackgroundWorkerHeartbeat heartbeat,
    IBusinessClock clock,
    ILogger<DurableWorkHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(15);
    private const int BatchSize = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        heartbeat.RecordHeartbeat(clock.UtcNow);
        logger.LogInformation("Durable SQL background worker started.");

        using var timer = new PeriodicTimer(PollInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            heartbeat.RecordHeartbeat(clock.UtcNow);

            try
            {
                await ProcessPendingWorkBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Durable background worker encountered a transient error during polling cycle.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task ProcessPendingWorkBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var notificationDb = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();

        if (!await notificationDb.Database.CanConnectAsync(cancellationToken))
        {
            return;
        }

        var appliedMigrations = await notificationDb.Database.GetAppliedMigrationsAsync(cancellationToken);
        if (!appliedMigrations.Any())
        {
            return;
        }

        var now = clock.BusinessNow;

        // Claim ready OutboxMessages using UPDLOCK, READPAST, ROWLOCK for concurrency safety
        var pendingOutbox = await notificationDb.OutboxMessages
            .FromSqlInterpolated($"""
                SELECT TOP ({BatchSize}) *
                FROM [Notification].[OutboxMessages] WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE [Status] = 'Pending' AND ([NextRetryAt] IS NULL OR [NextRetryAt] <= {now})
                ORDER BY [CreatedAt] ASC
                """)
            .ToListAsync(cancellationToken);

        foreach (var msg in pendingOutbox)
        {
            try
            {
                msg.MarkProcessing();
                msg.MarkCompleted(clock.BusinessNow);
            }
            catch (Exception ex)
            {
                var backoff = TimeSpan.FromSeconds(Math.Pow(2, msg.AttemptCount + 1) * 15);
                msg.MarkFailedAttempt(ex.Message, clock.BusinessNow, backoff);
                logger.LogError(ex, "Failed processing OutboxMessage {OutboxId} ({EventType})", msg.Id, msg.EventType);
            }
        }

        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();
        var pendingJobs = await notificationDb.BackgroundJobs
            .FromSqlInterpolated($"""
                SELECT TOP ({BatchSize}) *
                FROM [Notification].[BackgroundJobs] WITH (UPDLOCK, READPAST, ROWLOCK)
                WHERE [Status] = 'Pending' AND [ScheduledAt] <= {now}
                ORDER BY [ScheduledAt] ASC
                """)
            .ToListAsync(cancellationToken);

        foreach (var job in pendingJobs)
        {
            try
            {
                job.MarkProcessing(clock.BusinessNow);
                if (string.Equals(job.JobType, "SendEmail", StringComparison.OrdinalIgnoreCase))
                {
                    var emailPayload = JsonSerializer.Deserialize<EmailMessage>(job.PayloadJson);
                    if (emailPayload is not null)
                    {
                        await emailService.SendAsync(emailPayload, cancellationToken);
                    }
                }

                job.MarkCompleted(clock.BusinessNow);
            }
            catch (Exception ex)
            {
                var backoff = TimeSpan.FromSeconds(Math.Pow(2, job.AttemptCount + 1) * 30);
                job.MarkFailedAttempt(ex.Message, clock.BusinessNow, backoff);
                logger.LogError(ex, "Failed processing BackgroundJob {JobId} ({JobType})", job.Id, job.JobType);
            }
        }

        if (pendingOutbox.Count > 0 || pendingJobs.Count > 0)
        {
            await notificationDb.SaveChangesAsync(cancellationToken);
        }
    }
}
