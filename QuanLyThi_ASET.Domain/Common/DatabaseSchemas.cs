namespace QuanLyThi_ASET.Domain.Common;

/// <summary>
/// Canonical SQL Server schema names for the 7 bounded modules (ADR-002, ADR-009).
/// </summary>
public static class DatabaseSchemas
{
    public const string Identity = "Identity";
    public const string Personnel = "Personnel";
    public const string Academic = "Academic";
    public const string Examination = "Examination";
    public const string Grade = "Grade";
    public const string Notification = "Notification";
    public const string Audit = "Audit";

    public static readonly IReadOnlyList<string> All =
    [
        Identity,
        Personnel,
        Academic,
        Examination,
        Grade,
        Notification,
        Audit
    ];
}
