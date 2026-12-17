using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.Web.Security;

/// <summary>
/// Attaches Correlation ID, hydrates HTTP actor context from live validated session, and enforces security headers.
/// Runs AFTER UseAuthentication() so HttpContext.User is available.
/// </summary>
public sealed class CorrelationAndSecurityHeadersMiddleware(RequestDelegate next)
{
    public const string CorrelationHeaderName = "X-Correlation-Id";
    public const string ValidatedSessionItemKey = "aset:validated_session";

    public async Task InvokeAsync(
        HttpContext context,
        ScopedCorrelationContext correlationContext,
        ScopedCurrentUserContext currentUserContext)
    {
        if (context.Request.Headers.TryGetValue(CorrelationHeaderName, out var incoming)
            && !string.IsNullOrWhiteSpace(incoming))
        {
            correlationContext.SetCorrelationId(incoming.ToString());
        }

        var ipAddress = context.Connection.RemoteIpAddress?.ToString();

        if (context.Items.TryGetValue(ValidatedSessionItemKey, out var cachedObj)
            && cachedObj is ActiveSessionValidationDto validatedSession)
        {
            var sessionKey = context.User.FindFirst(ScopedCurrentUserContext.SessionKeyClaimType)?.Value ?? string.Empty;
            currentUserContext.HydrateFromValidatedSession(validatedSession, sessionKey, ipAddress);
        }
        else
        {
            currentUserContext.HydrateFromPrincipal(context.User, ipAddress);
        }

        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers[CorrelationHeaderName] = correlationContext.CorrelationId;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            return Task.CompletedTask;
        });

        await next(context);
    }
}

/// <summary>
/// Global HTTP exception handler ensuring stack traces are never exposed to clients (05_TECHNICAL_ARCHITECTURE.md Section 6).
/// </summary>
public sealed class GlobalHttpExceptionHandler(ILogger<GlobalHttpExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var correlation = httpContext.RequestServices.GetService<ScopedCorrelationContext>()?.CorrelationId
                          ?? httpContext.TraceIdentifier;

        var (statusCode, errorCode, message) = exception switch
        {
            ValidationAppException vex => (StatusCodes.Status400BadRequest, vex.ErrorCode, vex.Message),
            UnauthorizedAppException uex => (StatusCodes.Status401Unauthorized, uex.ErrorCode, uex.Message),
            ForbiddenAccessException fex => (StatusCodes.Status403Forbidden, fex.ErrorCode, fex.Message),
            NotFoundAppException nex => (StatusCodes.Status404NotFound, nex.ErrorCode, nex.Message),
            ConcurrencyAppException cex => (StatusCodes.Status409Conflict, cex.ErrorCode, cex.Message),
            DomainException dex => (StatusCodes.Status422UnprocessableEntity, dex.ErrorCode, dex.Message),
            AppException aex => (StatusCodes.Status400BadRequest, aex.ErrorCode, aex.Message),
            _ => (
                StatusCodes.Status500InternalServerError,
                ErrorCodes.Unexpected,
                "Hệ thống gặp sự cố kỹ thuật khi xử lý yêu cầu. Vui lòng cung cấp mã tham chiếu để được hỗ trợ.")
        };

        if (statusCode >= 500)
        {
            logger.LogError(exception, "Unhandled HTTP exception (CorrelationId: {CorrelationId})", correlation);
        }

        if (httpContext.Request.Path.StartsWithSegments("/api")
            || httpContext.Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase))
        {
            httpContext.Response.StatusCode = statusCode;
            httpContext.Response.ContentType = "application/json; charset=utf-8";
            await JsonSerializer.SerializeAsync(
                httpContext.Response.Body,
                new UserFriendlyError(errorCode, message, correlation),
                cancellationToken: cancellationToken);
            return true;
        }

        return false;
    }
}
