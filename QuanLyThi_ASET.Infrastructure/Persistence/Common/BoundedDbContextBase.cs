using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Common;

/// <summary>
/// Populates audit metadata (CreatedAt/By, UpdatedAt/By) and converts physical deletes on ISoftDeletable
/// entities into soft-deletes automatically (SRS Section 6, ADR-011).
/// </summary>
public sealed class AuditableEntitySaveChangesInterceptor(
    IBusinessClock clock,
    ICurrentUserService currentUser) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyAuditAndSoftDeleteRules(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyAuditAndSoftDeleteRules(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyAuditAndSoftDeleteRules(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? currentUser.UserId?.ToString() ?? "system";

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Deleted && entry.Entity is ISoftDeletable softDeletable)
            {
                entry.State = EntityState.Modified;
                softDeletable.SoftDelete(now, actor);
            }

            if (entry.Entity is AuditableEntity auditable)
            {
                if (entry.State == EntityState.Added && auditable.CreatedAt == default)
                {
                    auditable.MarkCreated(now, actor);
                }
                else if (entry.State == EntityState.Modified)
                {
                    auditable.MarkUpdated(now, actor);
                }
            }
        }
    }
}

public interface IBoundedDbContext
{
    string SchemaName { get; }
    DbContext AsDbContext { get; }
}

/// <summary>
/// Base bounded DbContext enforcing module schema ownership, Restricted delete behavior (no accidental cascade deletes),
/// and automatic enrollment into the scope's SharedSqlConnectionHolder.
/// </summary>
public abstract class BoundedDbContextBase : DbContext, IBoundedDbContext
{
    public abstract string SchemaName { get; }
    public DbContext AsDbContext => this;

    protected BoundedDbContextBase(
        DbContextOptions options,
        SharedSqlConnectionHolder? connectionHolder = null)
        : base(options)
    {
        connectionHolder?.RegisterContext(this);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyAppException(innerException: ex);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(SchemaName);

        // Enforce DeleteBehavior.Restrict globally so academic history/grades/exams never cascade-delete (SRS Section 6).
        foreach (var relationship in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            relationship.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
