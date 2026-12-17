using MediatR;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;

namespace QuanLyThi_ASET.Application.Behaviors;

/// <summary>
/// Wraps any ITransactionalCommand inside a shared SqlConnection/SqlTransaction across bounded DbContexts (ADR-009).
/// </summary>
public sealed class TransactionBehavior<TRequest, TResponse>(
    ITransactionCoordinator transactionCoordinator)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (request is not ITransactionalCommand)
        {
            return await next();
        }

        return await transactionCoordinator.ExecuteInTransactionAsync(
            _ => next(),
            cancellationToken);
    }
}
