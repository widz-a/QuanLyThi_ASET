using MediatR;
using Microsoft.AspNetCore.Components.Authorization;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.Web.Services;

public sealed record DispatchOutcome<TResponse>(
    bool IsSuccess,
    TResponse? Value,
    UserFriendlyError? Error)
{
    public static DispatchOutcome<TResponse> Success(TResponse value) => new(true, value, null);
    public static DispatchOutcome<TResponse> Failure(UserFriendlyError error) => new(false, default, error);
}

/// <summary>
/// Dispatches MediatR requests inside a short-lived isolated DI scope per UI action.
/// Prevents DbContext concurrency and stale ChangeTracker issues in long-lived Blazor Interactive Server circuits,
/// while translating all exceptions into safe Vietnamese messages with CorrelationId.
/// </summary>
public interface IAppDispatcher
{
    Task<DispatchOutcome<TResponse>> SendAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default);
}

public sealed class AppDispatcher(
    IServiceScopeFactory scopeFactory,
    ILogger<AppDispatcher> logger,
    IHttpContextAccessor httpContextAccessor,
    AuthenticationStateProvider? authStateProvider = null) : IAppDispatcher
{
    public async Task<DispatchOutcome<TResponse>> SendAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var sp = scope.ServiceProvider;

        var correlation = sp.GetRequiredService<ScopedCorrelationContext>();
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext?.Request.Headers.TryGetValue("X-Correlation-Id", out var headerCorrelation) == true
            && !string.IsNullOrWhiteSpace(headerCorrelation))
        {
            correlation.SetCorrelationId(headerCorrelation.ToString());
        }

        var currentUserContext = sp.GetRequiredService<ScopedCurrentUserContext>();
        var ipAddress = httpContext?.Connection.RemoteIpAddress?.ToString();

        if (authStateProvider is not null)
        {
            try
            {
                var authState = await authStateProvider.GetAuthenticationStateAsync();
                currentUserContext.HydrateFromPrincipal(authState.User, ipAddress);
            }
            catch
            {
                currentUserContext.HydrateFromPrincipal(httpContext?.User, ipAddress);
            }
        }
        else
        {
            currentUserContext.HydrateFromPrincipal(httpContext?.User, ipAddress);
        }

        var mediator = sp.GetRequiredService<IMediator>();

        try
        {
            var result = await mediator.Send(request, cancellationToken);
            return DispatchOutcome<TResponse>.Success(result);
        }
        catch (ValidationAppException vex)
        {
            return DispatchOutcome<TResponse>.Failure(
                new UserFriendlyError(vex.ErrorCode, vex.Message, correlation.CorrelationId, vex.Errors));
        }
        catch (DomainException dex)
        {
            return DispatchOutcome<TResponse>.Failure(
                new UserFriendlyError(dex.ErrorCode, dex.Message, correlation.CorrelationId));
        }
        catch (AppException aex)
        {
            return DispatchOutcome<TResponse>.Failure(
                new UserFriendlyError(aex.ErrorCode, aex.Message, correlation.CorrelationId));
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "Unhandled exception executing {RequestName} (CorrelationId: {CorrelationId})",
                request.GetType().Name,
                correlation.CorrelationId);

            return DispatchOutcome<TResponse>.Failure(new UserFriendlyError(
                ErrorCodes.Unexpected,
                "Hệ thống gặp lỗi kỹ thuật ngoài dự kiến khi xử lý yêu cầu. Vui lòng thử lại hoặc cung cấp mã tham chiếu cho bộ phận quản trị.",
                correlation.CorrelationId));
        }
    }
}
