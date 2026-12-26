namespace QuanLyThi_ASET.Domain.Personnel;

/// <summary>
/// Gender classification for student and staff profiles (SRS FR-DATA-002).
/// </summary>
public enum Gender
{
    Male = 1,
    Female = 2,
    Other = 3
}

/// <summary>
/// Confirmed student academic status values (SRS FR-DATA-003).
/// </summary>
public enum StudentStatus
{
    Studying = 1,
    OnLeave = 2,
    DroppedOut = 3,
    Graduated = 4
}

/// <summary>
/// Confirmed class classification in unified Classes catalog (SRS FR-DATA-005, ADR-009).
/// - Platoon (PLATOON): administrative platoon/class (exactly one active per student).
/// - Custom (CUSTOM): teaching-specific group such as foreign language cohort (multiple active allowed).
/// </summary>
public enum ClassType
{
    Platoon = 1,
    Custom = 2
}

public static class PersonnelEnumLabels
{
    public static string ToVietnamese(this Gender gender) => gender switch
    {
        Gender.Male => "Nam",
        Gender.Female => "Nữ",
        _ => "Khác"
    };

    public static string ToVietnamese(this StudentStatus status) => status switch
    {
        StudentStatus.Studying => "Đang học",
        StudentStatus.OnLeave => "Bảo lưu",
        StudentStatus.DroppedOut => "Thôi học",
        StudentStatus.Graduated => "Đã tốt nghiệp",
        _ => status.ToString()
    };

    public static string ToVietnamese(this ClassType type) => type switch
    {
        ClassType.Platoon => "Lớp quản lý / Trung đội",
        ClassType.Custom => "Lớp chuyên đề / Học phần",
        _ => type.ToString()
    };

    public static string ToShortVietnamese(this ClassType type) => type switch
    {
        ClassType.Platoon => "Trung đội",
        ClassType.Custom => "Lớp chuyên đề",
        _ => type.ToString()
    };
}
