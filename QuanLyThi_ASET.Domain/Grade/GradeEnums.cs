namespace QuanLyThi_ASET.Domain.Grade;

/// <summary>
/// Confirmed CP Grade Appeal workflow states (02_BUSINESS_WORKFLOWS.md Section 9).
/// </summary>
public enum GradeAppealStatus
{
    PendingHomeroom = 1,
    PendingReview = 2,
    Accepted = 3,
    Rejected = 4,
    Processing = 5,
    Completed = 6
}
