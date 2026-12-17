using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Infrastructure.Time;

/// <summary>
/// .NET 8 TimeProvider-backed business clock pinned to Asia/Ho_Chi_Minh (UTC+7) (ADR-013).
/// </summary>
public sealed class VietnamBusinessClock(TimeProvider timeProvider) : IBusinessClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();

    public DateTimeOffset BusinessNow => BusinessTime.ToBusinessTime(timeProvider.GetUtcNow());

    public TimeZoneInfo BusinessTimeZone => BusinessTime.TimeZone;
}
