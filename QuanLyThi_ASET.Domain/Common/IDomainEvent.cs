namespace QuanLyThi_ASET.Domain.Common;

/// <summary>
/// Marker contract for pure domain events raised by aggregates.
/// </summary>
public interface IDomainEvent
{
    Guid EventId { get; }
    DateTimeOffset OccurredAt { get; }
}
