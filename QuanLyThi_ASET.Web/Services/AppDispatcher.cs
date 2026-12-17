using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Components.Authorization;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.Web.Services;

public sealed record DispatchOutcome<TResponse>(
    bool IsSuccess,
    TResponse? Value,
    UserFriendlyError? Error)
{
    public bool IsUnauthorized => Error?.ErrorCode == ErrorCodes.Unauthorized;

    public static DispatchOutcome<TResponse> Success(TResponse value) => new(true, value, null);
    public static DispatchOutcome<TResponse> Failure(UserFriendlyError error) => new(false, default, error);
}

/// <summary>
/// Dispatches MediatR requests inside a short-lived isolated DI scope per UI action.
/// Validates the user's active UserSession in [Identity].[UserSessions] and loads live Roles, Permissions,
/// and Data Scopes from SQL Server so revocations and role changes take effect immediately (FR-IAM-004, FR-IAM-009).
/// </summary>
public interface IAppDispatcher
{
    Task<DispatchOutcome<TResponse>> SendAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default);

    Task<DispatchOutcome<bool>> SendAsync(
        IRequest request,
        CancellationToken cancellationToken = default);

    Task<ActiveSessionValidationDto?> GetLiveUserContextAsync(CancellationToken cancellationToken = default);
}

public sealed class AppDispatcher(
    IServiceScopeFactory scopeFactory,
    ILogger<AppDispatcher> logger,
    IHttpContextAccessor httpContextAccessor,
    AuthenticationStateProvider? authStateProvider = null) : IAppDispatcher
{
    public async Task<DispatchOutcome<bool>> SendAsync(
        IRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var (mediator, correlation) = await PrepareScopeAsync(scope.ServiceProvider, cancellationToken);

        try
        {
            await mediator.Send(request, cancellationToken);
            return DispatchOutcome<bool>.Success(true);
        }
        catch (Exception ex)
        {
            return MapException<bool>(ex, request.GetType().Name, correlation.CorrelationId);
        }
    }

    public async Task<DispatchOutcome<TResponse>> SendAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var (mediator, correlation) = await PrepareScopeAsync(scope.ServiceProvider, cancellationToken);

        try
        {
            var result = await mediator.Send(request, cancellationToken);
            return DispatchOutcome<TResponse>.Success(result);
        }
        catch (Exception ex)
        {
            return MapException<TResponse>(ex, request.GetType().Name, correlation.CorrelationId);
        }
    }

    public async Task<ActiveSessionValidationDto?> GetLiveUserContextAsync(CancellationToken cancellationToken = default)
    {
        var principal = await ResolvePrincipalAsync();
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var rawId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var sessionKey = principal.FindFirst(ScopedCurrentUserContext.SessionKeyClaimType)?.Value;
        var securityStamp = principal.FindFirst(ScopedCurrentUserContext.SecurityStampClaimType)?.Value;

        if (!Guid.TryParse(rawId, out var userId) || string.IsNullOrWhiteSpace(sessionKey))
        {
            return null;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityAccountService>();
        return await identityService.ValidateAndHydrateSessionAsync(userId, sessionKey, securityStamp, cancellationToken);
    }

    private async Task<(IMediator Mediator, ScopedCorrelationContext Correlation)> PrepareScopeAsync(
        IServiceProvider sp,
        CancellationToken cancellationToken)
    {
        var correlation = sp.GetRequiredService<ScopedCorrelationContext>();
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext?.Request.Headers.TryGetValue("X-Correlation-Id", out var headerCorrelation) == true
            && !string.IsNullOrWhiteSpace(headerCorrelation))
        {
            correlation.SetCorrelationId(headerCorrelation.ToString());
        }

        var currentUserContext = sp.GetRequiredService<ScopedCurrentUserContext>();
        var ipAddress = httpContext?.Connection.RemoteIpAddress?.ToString();
        var principal = await ResolvePrincipalAsync();

        if (principal?.Identity?.IsAuthenticated == true)
        {
            var rawId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var sessionKey = principal.FindFirst(ScopedCurrentUserContext.SessionKeyClaimType)?.Value;
            var securityStamp = principal.FindFirst(ScopedCurrentUserContext.SecurityStampClaimType)?.Value;

            if (Guid.TryParse(rawId, out var userId) && !string.IsNullOrWhiteSpace(sessionKey))
            {
                var identityService = sp.GetRequiredService<IIdentityAccountService>();
                var validated = await identityService.ValidateAndHydrateSessionAsync(
                    userId,
                    sessionKey,
                    securityStamp,
                    cancellationToken);

                if (validated is { IsValid: true })
                {
                    currentUserContext.HydrateFromValidatedSession(validated, sessionKey, ipAddress);
                }
                else
                {
                    // Session was revoked/expired or account disabled -> clear immediately!
                    currentUserContext.Clear(ipAddress);
                }
            }
            else
            {
                currentUserContext.Clear(ipAddress);
            }
        }
        else
        {
            currentUserContext.Clear(ipAddress);
        }

        return (sp.GetRequiredService<IMediator>(), correlation);
    }

    private async Task<ClaimsPrincipal?> ResolvePrincipalAsync()
    {
        if (authStateProvider is not null)
        {
            try
            {
                var state = await authStateProvider.GetAuthenticationStateAsync();
                if (state.User.Identity?.IsAuthenticated == true)
                {
                    return state.User;
                }
            }
            catch
            {
                // Fallback to HttpContext in Static SSR contexts
            }
        }

        return httpContextAccessor.HttpContext?.User;
    }

    private DispatchOutcome<TResponse> MapException<TResponse>(
        Exception ex,
        string requestName,
        string correlationId)
    {
        return ex switch
        {
            ValidationAppException vex => DispatchOutcome<TResponse>.Failure(
                new UserFriendlyError(vex.ErrorCode, vex.Message, correlationId, vex.Errors)),
            DomainException dex => DispatchOutcome<TResponse>.Failure(
                new UserFriendlyError(dex.ErrorCode, dex.Message, correlationId)),
            AppException aex => DispatchOutcome<TResponse>.Failure(
                new UserFriendlyError(aex.ErrorCode, aex.Message, correlationId)),
            _ => LogAndBuildUnexpected<TResponse>(ex, requestName, correlationId)
        };
    }

    private DispatchOutcome<TResponse> LogAndBuildUnexpected<TResponse>(
        Exception ex,
        string requestName,
        string correlationId)
    {
        logger.LogError(
            ex,
            "Unhandled exception executing {RequestName} (CorrelationId: {CorrelationId})",
            requestName,
            correlationId);

        return DispatchOutcome<TResponse>.Failure(new UserFriendlyError(
            ErrorCodes.Unexpected,
            "Hệ thống gặp lỗi kỹ thuật ngoài dự kiến khi xử lý yêu cầu. Vui lòng thử lại hoặc cung cấp mã tham chiếu cho bộ phận quản trị.",
            correlationId));
    }
}
