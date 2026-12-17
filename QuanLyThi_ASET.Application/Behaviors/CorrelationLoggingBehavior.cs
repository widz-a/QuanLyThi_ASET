using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;
using QuanLyThi_ASET.Application.Abstractions;

namespace QuanLyThi_ASET.Application.Behaviors;

/// <summary>
/// Structured logging and slow-operation tracking pipeline with CorrelationId (SRS Section 5.3, 5.2).
/// Never logs request payloads directly to prevent leaking passwords or personal data.
/// </summary>
public sealed class CorrelationLoggingBehavior<TRequest, TResponse>(
    ILogger<CorrelationLoggingBehavior<TRequest, TResponse>> logger,
    ICorrelationContext correlationContext,
    ICurrentUserService currentUser)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private const long SlowRequestThresholdMs = 1500;

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var correlationId = correlationContext.CorrelationId;
        var actor = currentUser.IsAuthenticated
            ? currentUser.UserName ?? currentUser.UserId?.ToString() ?? "authenticated"
            : "anonymous";

        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["CorrelationId"] = correlationId,
            ["RequestName"] = requestName,
            ["Actor"] = actor
        });

        var sw = Stopwatch.StartNew();
        try
        {
            var response = await next();
            sw.Stop();

            if (sw.ElapsedMilliseconds >= SlowRequestThresholdMs)
            {
                logger.LogWarning(
                    "Slow application request {RequestName} completed in {ElapsedMs} ms (CorrelationId: {CorrelationId})",
                    requestName,
                    sw.ElapsedMilliseconds,
                    correlationId);
            }
            else
            {
                logger.LogDebug(
                    "Application request {RequestName} completed in {ElapsedMs} ms (CorrelationId: {CorrelationId})",
                    requestName,
                    sw.ElapsedMilliseconds,
                    correlationId);
            }

            return response;
        }
        catch (Exception ex)
        {
            sw.Stop();
            logger.LogError(
                ex,
                "Application request {RequestName} failed after {ElapsedMs} ms (CorrelationId: {CorrelationId})",
                requestName,
                sw.ElapsedMilliseconds,
                correlationId);
            throw;
        }
    }
}
