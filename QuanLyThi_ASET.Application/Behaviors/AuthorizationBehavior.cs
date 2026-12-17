using System.Reflection;
using MediatR;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;

namespace QuanLyThi_ASET.Application.Behaviors;

/// <summary>
/// Server-side functional RBAC check before entering any handler decorated with [RequirePermission] (FR-IAM-004).
/// Handlers must additionally enforce Data Scope via IDataScopeService.
/// </summary>
public sealed class AuthorizationBehavior<TRequest, TResponse>(
    ICurrentUserService currentUser)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var attributes = typeof(TRequest)
            .GetCustomAttributes<RequirePermissionAttribute>(inherit: true)
            .ToArray();

        if (attributes.Length == 0)
        {
            return await next();
        }

        if (!currentUser.IsAuthenticated)
        {
            throw new UnauthorizedAppException();
        }

        foreach (var requirement in attributes)
        {
            var satisfied = requirement.RequireAll
                ? requirement.Permissions.All(currentUser.HasPermission)
                : requirement.Permissions.Any(currentUser.HasPermission);

            if (!satisfied)
            {
                throw new ForbiddenAccessException();
            }
        }

        return await next();
    }
}
