namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Confirmed Course Offering lifecycle states (SRS FR-ACA-008).
/// </summary>
public enum CourseOfferingStatus
{
    Draft = 1,
    Open = 2,
    Teaching = 3,
    Examination = 4,
    Finalizing = 5,
    Completed = 6,
    Closed = 7
}
