using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Audit;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Audit;

/// <summary>
/// Implements personal activity history queries strictly scoped to CurrentUser.UserId (SRS FR-AUD-003).
/// </summary>
public sealed class AuditQueryService(
    AuditDbContext auditDbContext,
    ICurrentUserService currentUser) : IAuditQueryService
{
    public async Task<PagedResult<AuditActivityItemDto>> GetMyActivityHistoryPagedAsync(
        GetMyActivityHistoryPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            throw new UnauthorizedAppException();
        }

        var selfUserId = currentUser.UserId.Value;

        var dbQuery = auditDbContext.AuditLogs
            .AsNoTracking()
            .Where(x => x.ActorUserId == selfUserId);

        if (!string.IsNullOrWhiteSpace(query.ActionFilter))
        {
            var actionFilter = query.ActionFilter.Trim();
            dbQuery = dbQuery.Where(x => x.Action == actionFilter);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            dbQuery = dbQuery.Where(x =>
                x.Action.Contains(term)
                || x.ObjectType.Contains(term)
                || x.ObjectId.Contains(term)
                || (x.Reason != null && x.Reason.Contains(term)));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var items = await dbQuery
            .OrderByDescending(x => x.OccurredAt)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .Select(x => new AuditActivityItemDto(
                x.Id,
                x.OccurredAt,
                x.ActorIdentifier,
                x.Action,
                x.ObjectType,
                x.ObjectId,
                x.Reason,
                x.IpAddress,
                x.CorrelationId))
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditActivityItemDto>(
            items,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }
}
