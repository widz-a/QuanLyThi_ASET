using System.Globalization;

namespace QuanLyThi_ASET.Domain.Common;

/// <summary>
/// Business timezone and Vietnamese formatting rules (SRS Section 5.6, ADR-013).
/// Fixed timezone: Asia/Ho_Chi_Minh (UTC+7).
/// </summary>
public static class BusinessTime
{
    public const string IanaTimeZoneId = "Asia/Ho_Chi_Minh";
    public const string WindowsTimeZoneId = "SE Asia Standard Time";
    public const string DateDisplayFormat = "dd/MM/yyyy";
    public const string TimeDisplayFormat = "HH:mm";
    public const string DateTimeDisplayFormat = "dd/MM/yyyy HH:mm";

    public static readonly CultureInfo VietnameseCulture = CultureInfo.GetCultureInfo("vi-VN");
    public static readonly TimeZoneInfo TimeZone = ResolveVietnamTimeZone();

    public static DateTimeOffset ToBusinessTime(DateTimeOffset timestamp)
        => TimeZoneInfo.ConvertTime(timestamp, TimeZone);

    public static string FormatDate(DateTimeOffset timestamp)
        => ToBusinessTime(timestamp).ToString(DateDisplayFormat, VietnameseCulture);

    public static string FormatTime(DateTimeOffset timestamp)
        => ToBusinessTime(timestamp).ToString(TimeDisplayFormat, VietnameseCulture);

    public static string FormatDateTime(DateTimeOffset timestamp)
        => ToBusinessTime(timestamp).ToString(DateTimeDisplayFormat, VietnameseCulture);

    private static TimeZoneInfo ResolveVietnamTimeZone()
    {
        if (TimeZoneInfo.TryFindSystemTimeZoneById(IanaTimeZoneId, out var ianaZone))
        {
            return ianaZone;
        }

        if (TimeZoneInfo.TryFindSystemTimeZoneById(WindowsTimeZoneId, out var windowsZone))
        {
            return windowsZone;
        }

        return TimeZoneInfo.CreateCustomTimeZone(
            IanaTimeZoneId,
            TimeSpan.FromHours(7),
            "(UTC+07:00) Asia/Ho_Chi_Minh",
            "Giờ Đông Dương");
    }
}
