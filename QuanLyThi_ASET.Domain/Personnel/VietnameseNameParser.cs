using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Personnel;

/// <summary>
/// Normalizes Vietnamese full names and extracts Given Name (Tên) vs. Family & Middle Name (Họ đệm)
/// so retake SBD generation and class rosters sort deterministically by Vietnamese convention (ADR-013).
/// </summary>
public static class VietnameseNameParser
{
    public static (string NormalizedFullName, string GivenName, string FamilyAndMiddleName) Parse(string? rawFullName)
    {
        var cleaned = Guard.AgainstNullOrWhiteSpace(
            rawFullName,
            "PERSON_NAME_REQUIRED",
            "Họ và tên không được để trống.");

        var tokens = cleaned
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var normalizedFull = string.Join(' ', tokens);
        if (tokens.Length == 1)
        {
            return (normalizedFull, tokens[0], string.Empty);
        }

        var givenName = tokens[^1];
        var familyAndMiddle = string.Join(' ', tokens[..^1]);
        return (normalizedFull, givenName, familyAndMiddle);
    }
}
