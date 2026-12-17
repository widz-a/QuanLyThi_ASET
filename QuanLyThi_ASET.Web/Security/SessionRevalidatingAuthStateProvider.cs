using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.Web.Security;

/// <summary>
/// Periodically revalidates Blazor Interactive Server SignalR circuits against [Identity].[UserSessions]
/// and user AccountStatus/SecurityStamp so disabled accounts or "logout all devices" terminate active circuits (FR-IAM-009).
/// </summary>
public sealed class SessionRevalidatingAuthStateProvider(
    ILoggerFactory loggerFactory,
    IServiceScopeFactory scopeFactory)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromSeconds(30);

    protected override async Task<bool> ValidateAuthenticationStateAsync(
        AuthenticationState authenticationState,
        CancellationToken cancellationToken)
    {
        var principal = authenticationState.User;
        if (principal.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var rawId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var sessionKey = principal.FindFirst(ScopedCurrentUserContext.SessionKeyClaimType)?.Value;
        var securityStamp = principal.FindFirst(ScopedCurrentUserContext.SecurityStampClaimType)?.Value;

        if (!Guid.TryParse(rawId, out var userId) || string.IsNullOrWhiteSpace(sessionKey))
        {
            return false;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityAccountService>();
        var validated = await identityService.ValidateAndHydrateSessionAsync(
            userId,
            sessionKey,
            securityStamp,
            cancellationToken);

        return validated is { IsValid: true };
    }
}
