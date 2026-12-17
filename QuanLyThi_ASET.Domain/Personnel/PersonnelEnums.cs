namespace QuanLyThi_ASET.Domain.Personnel;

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
