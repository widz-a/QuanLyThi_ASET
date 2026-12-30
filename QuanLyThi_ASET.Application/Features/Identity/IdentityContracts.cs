using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Identity;

public sealed record AuthenticationOutcomeDto(
    bool IsSucceeded,
    string? ErrorMessage,
    Guid? UserId = null,
    string? UserName = null,
    string? FullName = null,
    string? SessionKey = null,
    string? SecurityStamp = null,
    int SessionTimeoutMinutes = 30,
    IReadOnlyList<string>? Roles = null);

public sealed record ActiveSessionValidationDto(
    bool IsValid,
    Guid UserId,
    string UserName,
    string FullName,
    IReadOnlySet<string> Roles,
    IReadOnlySet<string> Permissions,
    QuanLyThi_ASET.Application.Abstractions.UserDataScopeContext DataScope);

public sealed record UserScopeItemDto(
    Guid Id,
    DataScopeType ScopeType,
    Guid? TargetEntityId,
    string? TargetCode,
    string? TargetDisplayName,
    DateTimeOffset GrantedAt,
    string? GrantedBy);

public sealed record UserSessionItemDto(
    Guid Id,
    string SessionKeyPreview,
    bool IsCurrentSession,
    string? IpAddress,
    string? UserAgent,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset ExpiresAt);

public sealed record MyProfileDto(
    Guid UserId,
    string UserName,
    string FullName,
    string? Email,
    string? PhoneNumber,
    AccountCategory Category,
    AccountStatus Status,
    string? OrganizationCode,
    string? UnitOrClassName,
    string? PositionTitle,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<UserScopeItemDto> DataScopes,
    IReadOnlyList<UserSessionItemDto> ActiveSessions);

public sealed record UserAccountListItemDto(
    Guid Id,
    string UserName,
    string FullName,
    string? Email,
    string? PhoneNumber,
    AccountCategory Category,
    AccountStatus Status,
    string? OrganizationCode,
    string? UnitOrClassCode,
    string? UnitOrClassName,
    string? PositionTitle,
    IReadOnlyList<string> Roles,
    IReadOnlyList<UserScopeItemDto> ActiveScopes,
    DateTimeOffset CreatedAt);

public sealed record RolePermissionSummaryDto(
    Guid RoleId,
    string RoleCode,
    string DisplayName,
    string DefaultScopeSummary,
    int AssignedUsersCount,
    IReadOnlyList<string> PermissionCodes);

public sealed record UnlinkedStudentLookupDto(
    Guid StudentId,
    string StudentCode,
    string FullName,
    DateOnly DateOfBirth,
    string? Email,
    string? PhoneNumber,
    Guid PlatoonClassId,
    string PlatoonClassCode,
    string PlatoonClassName,
    string SuggestedUserName,
    string DisplayLabel);

public sealed record UnlinkedStaffLookupDto(
    Guid StaffId,
    Guid? LecturerId,
    bool IsLecturer,
    string StaffCode,
    string FullName,
    string? Email,
    string? PhoneNumber,
    string UnitName,
    string? PositionTitle,
    Guid? FacultyId,
    string? FacultyCode,
    string? FacultyName,
    string SuggestedUserName,
    string DisplayLabel);

public sealed record ScopeTargetLookupDto(
    Guid Id,
    string Code,
    string Name,
    string DisplayLabel);

public sealed record AccountManagementLookupsDto(
    IReadOnlyList<UnlinkedStudentLookupDto> UnlinkedStudents,
    IReadOnlyList<UnlinkedStaffLookupDto> UnlinkedStaff,
    IReadOnlyList<ScopeTargetLookupDto> Faculties,
    IReadOnlyList<ScopeTargetLookupDto> Classes,
    IReadOnlyList<ScopeTargetLookupDto> CourseOfferings,
    IReadOnlyList<ScopeTargetLookupDto>? SessionRooms = null);

/// <summary>
/// Application boundary for ASP.NET Core Identity + Custom RBAC/Data Scope operations in [Identity] schema.
/// </summary>
public interface IIdentityAccountService
{
    Task<bool> IsInitialAdminSetupRequiredAsync(CancellationToken cancellationToken = default);

    Task<Guid> InitializeFirstAdminAsync(
        string userName,
        string email,
        string fullName,
        string password,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<AuthenticationOutcomeDto> AuthenticateAsync(
        string identifier,
        string password,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default);

    Task<ActiveSessionValidationDto?> ValidateAndHydrateSessionAsync(
        Guid userId,
        string sessionKey,
        string? securityStamp,
        CancellationToken cancellationToken = default);

    Task LogoutSessionAsync(
        Guid? userId,
        string? sessionKey,
        string? ipAddress,
        CancellationToken cancellationToken = default);

    Task<int> RevokeAllSessionsForCurrentUserAsync(
        bool includeCurrentSession,
        CancellationToken cancellationToken = default);

    Task RevokeSingleSessionForCurrentUserAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<MyProfileDto> GetMyProfileAsync(CancellationToken cancellationToken = default);

    Task UpdateMyContactInfoAsync(
        string? email,
        string? phoneNumber,
        CancellationToken cancellationToken = default);

    Task ChangeMyPasswordAsync(
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default);

    Task<PagedResult<UserAccountListItemDto>> GetAccountsPagedAsync(
        GetAccountsPagedQuery query,
        CancellationToken cancellationToken = default);

    Task<AccountManagementLookupsDto> GetAccountManagementLookupsAsync(
        CancellationToken cancellationToken = default);

    Task<Guid> CreateAccountAsync(
        CreateUserAccountCommand command,
        CancellationToken cancellationToken = default);

    Task UpdateRolesAndScopesAsync(
        UpdateUserRolesAndScopesCommand command,
        CancellationToken cancellationToken = default);

    Task ChangeAccountStatusAsync(
        ChangeAccountStatusCommand command,
        CancellationToken cancellationToken = default);

    Task ResetPasswordByAuthorityAsync(
        ResetUserPasswordByAuthorityCommand command,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RolePermissionSummaryDto>> GetRolesWithPermissionsAsync(
        CancellationToken cancellationToken = default);

    Task UpdateRolePermissionsAsync(
        UpdateRolePermissionsCommand command,
        CancellationToken cancellationToken = default);
}
