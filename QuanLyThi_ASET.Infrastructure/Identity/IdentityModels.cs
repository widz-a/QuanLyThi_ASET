using Microsoft.AspNetCore.Identity;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Infrastructure.Identity;

/// <summary>
/// ASP.NET Core Identity User persisted in [Identity].[Users] (ADR-004).
/// Organizational metadata (OrganizationCode, UnitOrClassName, PositionTitle) is read-only to the user (FR-IAM-007).
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public AccountCategory Category { get; set; } = AccountCategory.Staff;
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public string? OrganizationCode { get; set; }
    public string? UnitOrClassCode { get; set; }
    public string? UnitOrClassName { get; set; }
    public string? PositionTitle { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>
/// ASP.NET Core Identity Role persisted in [Identity].[Roles].
/// </summary>
public sealed class ApplicationRole : IdentityRole<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public string DefaultScopeSummary { get; set; } = string.Empty;
    public bool IsSystemRole { get; set; } = true;
}
