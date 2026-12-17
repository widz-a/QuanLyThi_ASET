using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Notification;

public enum DurableWorkStatus
{
    Pending = 1,
    Processing = 2,
    Completed = 3,
    Failed = 4
}

/// <summary>
/// SQL-backed Transactional Outbox message persisted atomically alongside business changes (ADR-008).
/// Prevents silent loss of inter-module events or notifications across application restarts.
/// </summary>
public sealed class OutboxMessage : EntityBase
{
    public string EventType { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = string.Empty;
    public string? IdempotencyKey { get; private set; }
    public string? CorrelationId { get; private set; }
    public DurableWorkStatus Status { get; private set; } = DurableWorkStatus.Pending;
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; } = 5;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? NextRetryAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }
    public string? LastError { get; private set; }

    private OutboxMessage()
    {
    }

    public static OutboxMessage Create(
        string eventType,
        string payloadJson,
        DateTimeOffset createdAt,
        string? idempotencyKey = null,
        string? correlationId = null,
        int maxAttempts = 5)
    {
        Guard.Ensure(maxAttempts >= 1, "OUTBOX_INVALID_MAX_ATTEMPTS", "Số lần thử lại tối đa phải lớn hơn hoặc bằng 1.");

        return new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventType = Guard.AgainstNullOrWhiteSpace(eventType, "OUTBOX_TYPE_REQUIRED", "Loại sự kiện Outbox không được để trống."),
            PayloadJson = Guard.AgainstNullOrWhiteSpace(payloadJson, "OUTBOX_PAYLOAD_REQUIRED", "Nội dung sự kiện Outbox không được để trống."),
            IdempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim(),
            CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? null : correlationId.Trim(),
            Status = DurableWorkStatus.Pending,
            AttemptCount = 0,
            MaxAttempts = maxAttempts,
            CreatedAt = createdAt,
            NextRetryAt = createdAt
        };
    }

    public void MarkProcessing()
    {
        Status = DurableWorkStatus.Processing;
    }

    public void MarkCompleted(DateTimeOffset completedAt)
    {
        Status = DurableWorkStatus.Completed;
        ProcessedAt = completedAt;
        LastError = null;
    }

    public void MarkFailedAttempt(string error, DateTimeOffset now, TimeSpan retryDelay)
    {
        AttemptCount++;
        LastError = error.Length > 2000 ? error[..2000] : error;

        if (AttemptCount >= MaxAttempts)
        {
            Status = DurableWorkStatus.Failed;
            NextRetryAt = null;
        }
        else
        {
            Status = DurableWorkStatus.Pending;
            NextRetryAt = now.Add(retryDelay);
        }
    }
}

/// <summary>
/// SQL-backed durable background job record for email delivery, exports, and deadline reminders (ADR-008).
/// Replaces external Redis/Hangfire while ensuring durability across Windows service/IIS restarts.
/// </summary>
public sealed class BackgroundJobRecord : EntityBase
{
    public string JobType { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = string.Empty;
    public string? DeduplicationKey { get; private set; }
    public DurableWorkStatus Status { get; private set; } = DurableWorkStatus.Pending;
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; } = 5;
    public DateTimeOffset ScheduledAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string? LastError { get; private set; }

    private BackgroundJobRecord()
    {
    }

    public static BackgroundJobRecord Enqueue(
        string jobType,
        string payloadJson,
        DateTimeOffset createdAt,
        DateTimeOffset? scheduledAt = null,
        string? deduplicationKey = null,
        int maxAttempts = 5)
    {
        Guard.Ensure(maxAttempts >= 1, "JOB_INVALID_MAX_ATTEMPTS", "Số lần thử lại tối đa của tác vụ nền phải từ 1 trở lên.");

        return new BackgroundJobRecord
        {
            Id = Guid.NewGuid(),
            JobType = Guard.AgainstNullOrWhiteSpace(jobType, "JOB_TYPE_REQUIRED", "Loại tác vụ nền không được để trống."),
            PayloadJson = Guard.AgainstNullOrWhiteSpace(payloadJson, "JOB_PAYLOAD_REQUIRED", "Dữ liệu tác vụ nền không được để trống."),
            DeduplicationKey = string.IsNullOrWhiteSpace(deduplicationKey) ? null : deduplicationKey.Trim(),
            Status = DurableWorkStatus.Pending,
            AttemptCount = 0,
            MaxAttempts = maxAttempts,
            CreatedAt = createdAt,
            ScheduledAt = scheduledAt ?? createdAt
        };
    }

    public void MarkProcessing(DateTimeOffset startedAt)
    {
        Status = DurableWorkStatus.Processing;
        StartedAt = startedAt;
    }

    public void MarkCompleted(DateTimeOffset completedAt)
    {
        Status = DurableWorkStatus.Completed;
        CompletedAt = completedAt;
        LastError = null;
    }

    public void MarkFailedAttempt(string error, DateTimeOffset now, TimeSpan backoff)
    {
        AttemptCount++;
        LastError = error.Length > 2000 ? error[..2000] : error;

        if (AttemptCount >= MaxAttempts)
        {
            Status = DurableWorkStatus.Failed;
        }
        else
        {
            Status = DurableWorkStatus.Pending;
            ScheduledAt = now.Add(backoff);
        }
    }
}
