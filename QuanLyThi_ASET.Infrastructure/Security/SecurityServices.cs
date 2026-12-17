using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using QuanLyThi_ASET.Application.Abstractions;

namespace QuanLyThi_ASET.Infrastructure.Security;

/// <summary>
/// Scoped correlation context populated from HTTP header X-Correlation-Id or generated per operation.
/// </summary>
public sealed class ScopedCorrelationContext : ICorrelationContext
{
    public string CorrelationId { get; private set; } = Guid.NewGuid().ToString("N");

    public void SetCorrelationId(string? correlationId)
    {
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            CorrelationId = correlationId.Trim();
        }
    }
}

/// <summary>
/// Scoped user & data-scope snapshot hydrated from HTTP/Blazor AuthenticationState for server-side RBAC.
/// </summary>
public sealed class ScopedCurrentUserContext : ICurrentUserService, IDataScopeService
{
    public const string PermissionClaimType = "aset:permission";

    private readonly HashSet<string> _roles = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _permissions = new(StringComparer.OrdinalIgnoreCase);
    private UserDataScopeContext _dataScope = UserDataScopeContext.Empty;

    public bool IsAuthenticated { get; private set; }
    public Guid? UserId { get; private set; }
    public string? UserName { get; private set; }
    public string? IpAddress { get; private set; }
    public IReadOnlySet<string> Roles => _roles;
    public IReadOnlySet<string> Permissions => _permissions;

    public bool HasPermission(string permission) => _permissions.Contains(permission);

    public Task<UserDataScopeContext> GetCurrentUserScopeAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(_dataScope);

    public void HydrateFromPrincipal(ClaimsPrincipal? principal, string? ipAddress = null, UserDataScopeContext? scope = null)
    {
        _roles.Clear();
        _permissions.Clear();
        IpAddress = ipAddress;
        _dataScope = scope ?? UserDataScopeContext.Empty;

        if (principal?.Identity?.IsAuthenticated != true)
        {
            IsAuthenticated = false;
            UserId = null;
            UserName = null;
            return;
        }

        IsAuthenticated = true;
        UserName = principal.Identity.Name
            ?? principal.FindFirst(ClaimTypes.Name)?.Value
            ?? principal.FindFirst(ClaimTypes.Email)?.Value;

        var rawId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        UserId = Guid.TryParse(rawId, out var parsedId) ? parsedId : null;

        foreach (var roleClaim in principal.FindAll(ClaimTypes.Role))
        {
            if (!string.IsNullOrWhiteSpace(roleClaim.Value))
            {
                _roles.Add(roleClaim.Value);
            }
        }

        foreach (var permClaim in principal.FindAll(PermissionClaimType))
        {
            if (!string.IsNullOrWhiteSpace(permClaim.Value))
            {
                _permissions.Add(permClaim.Value);
            }
        }
    }

    public void CopyTo(ScopedCurrentUserContext target)
    {
        target.IsAuthenticated = IsAuthenticated;
        target.UserId = UserId;
        target.UserName = UserName;
        target.IpAddress = IpAddress;
        target._dataScope = _dataScope;
        target._roles.Clear();
        foreach (var role in _roles)
        {
            target._roles.Add(role);
        }

        target._permissions.Clear();
        foreach (var permission in _permissions)
        {
            target._permissions.Add(permission);
        }
    }
}

/// <summary>
/// Custom ASP.NET Core Identity password hasher using BCrypt instead of default PBKDF2
/// to strictly comply with SRS Section 5.2 and ADR-010.
/// </summary>
public sealed class BcryptPasswordHasher<TUser> : IPasswordHasher<TUser>
    where TUser : class
{
    private const int WorkFactor = 12;

    public string HashPassword(TUser user, string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);
        return BCrypt.Net.BCrypt.EnhancedHashPassword(password, WorkFactor);
    }

    public PasswordVerificationResult VerifyHashedPassword(TUser user, string hashedPassword, string providedPassword)
    {
        if (string.IsNullOrWhiteSpace(hashedPassword) || string.IsNullOrEmpty(providedPassword))
        {
            return PasswordVerificationResult.Failed;
        }

        var verified = BCrypt.Net.BCrypt.EnhancedVerify(providedPassword, hashedPassword);
        return verified ? PasswordVerificationResult.Success : PasswordVerificationResult.Failed;
    }
}
