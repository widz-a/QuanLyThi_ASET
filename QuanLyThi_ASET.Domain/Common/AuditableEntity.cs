namespace QuanLyThi_ASET.Domain.Common;

/// <summary>
/// Base class for business entities that track creation and modification metadata.
/// </summary>
public abstract class AuditableEntity : EntityBase
{
    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public string? UpdatedBy { get; private set; }

    public void MarkCreated(DateTimeOffset timestamp, string? actor)
    {
        CreatedAt = timestamp;
        CreatedBy = actor;
    }

    public void MarkUpdated(DateTimeOffset timestamp, string? actor)
    {
        UpdatedAt = timestamp;
        UpdatedBy = actor;
    }
}

/// <summary>
/// Contract for entities using Soft Delete instead of physical deletion (SRS Section 6, ADR-011).
/// Academic history, exams, grades and audit logs must never be physically deleted.
/// </summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }
    DateTimeOffset? DeletedAt { get; }
    string? DeletedBy { get; }

    void SoftDelete(DateTimeOffset timestamp, string? actor);
    void Restore();
}

/// <summary>
/// Contract for entities protected by optimistic concurrency tokens (SQL Server rowversion).
/// </summary>
public interface IConcurrencyTracked
{
    byte[] RowVersion { get; }
}
