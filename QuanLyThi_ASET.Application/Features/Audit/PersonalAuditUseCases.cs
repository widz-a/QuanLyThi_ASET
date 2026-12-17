using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Audit;

public sealed record AuditActivityItemDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string ActorIdentifier,
    string Action,
    string ObjectType,
    string ObjectId,
    string? Reason,
    string? IpAddress,
    string? CorrelationId);

public interface IAuditQueryService
{
    Task<PagedResult<AuditActivityItemDto>> GetMyActivityHistoryPagedAsync(
        GetMyActivityHistoryPagedQuery query,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Queries ONLY the authenticated user's own activity logs (SRS FR-AUD-003).
/// Server-side handler strictly binds ActorUserId == CurrentUser.UserId.
/// </summary>
[RequirePermission(PermissionCatalog.Audit.ViewOwnHistory)]
public sealed record GetMyActivityHistoryPagedQuery : PagedQuery<AuditActivityItemDto>
{
    public string? ActionFilter { get; init; }
}

public sealed class GetMyActivityHistoryPagedQueryHandler(IAuditQueryService auditQueryService)
    : IRequestHandler<GetMyActivityHistoryPagedQuery, PagedResult<AuditActivityItemDto>>
{
    public Task<PagedResult<AuditActivityItemDto>> Handle(
        GetMyActivityHistoryPagedQuery request,
        CancellationToken cancellationToken)
        => auditQueryService.GetMyActivityHistoryPagedAsync(request, cancellationToken);
}
