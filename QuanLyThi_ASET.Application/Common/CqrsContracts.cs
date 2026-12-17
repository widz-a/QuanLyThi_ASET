using MediatR;

namespace QuanLyThi_ASET.Application.Common;

public interface ICommand : IRequest;

public interface ICommand<out TResponse> : IRequest<TResponse>;

public interface IQuery<out TResponse> : IRequest<TResponse>;

/// <summary>
/// Marker interface for commands that mutate state across one or multiple bounded DbContexts
/// and must execute atomically inside a shared SQL Server transaction (ADR-009).
/// </summary>
public interface ITransactionalCommand;

/// <summary>
/// Declarative server-side authorization attribute evaluated by AuthorizationBehavior (FR-IAM-004, ADR-010).
/// Multiple attributes on a request require ALL listed permissions unless AnyOf is used.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
public sealed class RequirePermissionAttribute : Attribute
{
    public IReadOnlyList<string> Permissions { get; }
    public bool RequireAll { get; }

    public RequirePermissionAttribute(string permission)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        Permissions = [permission];
        RequireAll = true;
    }

    public RequirePermissionAttribute(bool requireAll, params string[] permissions)
    {
        if (permissions is null || permissions.Length == 0)
        {
            throw new ArgumentException("At least one permission must be specified.", nameof(permissions));
        }

        Permissions = permissions;
        RequireAll = requireAll;
    }
}

/// <summary>
/// Standard server-side paging query parameters (SRS Section 5.3).
/// </summary>
public abstract record PagedQuery<TItem> : IQuery<PagedResult<TItem>>
{
    public int PageIndex { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? SearchTerm { get; init; }
    public string? SortBy { get; init; }
    public bool SortDescending { get; init; }

    public int NormalizedPageIndex => PageIndex < 1 ? 1 : PageIndex;
    public int NormalizedPageSize => Math.Clamp(PageSize, 1, 200);
    public int SkipCount => (NormalizedPageIndex - 1) * NormalizedPageSize;
}

public sealed record PagedResult<TItem>(
    IReadOnlyList<TItem> Items,
    int TotalCount,
    int PageIndex,
    int PageSize)
{
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);
}
