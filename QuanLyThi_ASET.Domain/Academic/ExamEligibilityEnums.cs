namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// 3-way student exam eligibility classification per Course Offering (SRS FR-ELG-002, FR-ELG-003).
/// Missing or unconfirmed source data MUST be classified as NeedsData, never silently Eligible or Ineligible.
/// </summary>
public enum EligibilityClassification
{
    Eligible = 1,
    Ineligible = 2,
    NeedsData = 3
}

/// <summary>
/// Lifecycle status of an Exam Eligibility Approval Record (SRS FR-ELG-004, FR-ELG-009, FR-ELG-011).
/// Approved records are permanently frozen alongside their immutable ApprovalSnapshot;
/// subsequent re-evaluations create a new VersionNumber (marking the prior Approved record as Superseded).
/// </summary>
public enum EligibilityApprovalStatus
{
    Draft = 1,
    PendingApproval = 2,
    Returned = 3,
    Approved = 4,
    Superseded = 5
}

/// <summary>
/// Immutable workflow trail action types recorded on ExamEligibilityWorkflowHistory (FR-ELG-011).
/// </summary>
public enum EligibilityWorkflowActionType
{
    Created = 1,
    Refreshed = 2,
    ReviewerNoteUpdated = 3,
    SubmittedToHomeroom = 4,
    ReturnedByHomeroom = 5,
    ApprovedByHomeroom = 6,
    ReevaluationVersionCreated = 7,
    SupersededByNewApproval = 8
}

/// <summary>
/// Supported export formats for Exam Eligibility Approval Records &amp; Snapshots (FR-ELG-007).
/// </summary>
public enum EligibilityExportFormat
{
    ExcelXlsx = 1,
    Pdf = 2
}

/// <summary>
/// Standardized reason codes captured on ExamEligibilityAssessment &amp; ApprovalSnapshotStudentItem (FR-ELG-002..008).
/// </summary>
public static class EligibilityReasonCodes
{
    // Disqualifying (Ineligible) reasons
    public const string StudentStatusNotStudying = "STUDENT_STATUS_NOT_STUDYING";
    public const string AbsenceRateOver20Percent = AttendanceEligibilityReasonCodes.AbsenceRateOver20Percent;
    public const string AbsenceRateExceeded = AttendanceEligibilityReasonCodes.AbsenceRateExceeded;
    public const string ComponentGradeBelowMinimum = "BP_BELOW_MINIMUM";
    public const string AdditionalConditionsFailed = "ADDITIONAL_CONDITIONS_FAILED";

    // Pending / incomplete source data (NeedsData) reasons
    public const string MissingOrZeroPlannedPeriods = AttendanceEligibilityReasonCodes.MissingOrZeroPlannedPeriods;
    public const string UnconfirmedClassJournals = "UNCONFIRMED_CLASS_JOURNALS";
    public const string MissingPastScheduleJournals = "MISSING_PAST_SCHEDULE_JOURNALS";
    public const string MissingConfirmedComponentGrade = "MISSING_CONFIRMED_BP";
    public const string AdditionalConditionsPendingData = "ADDITIONAL_CONDITIONS_NEEDS_DATA";
}

public static class ExamEligibilityEnumLabels
{
    public static string ToVietnamese(this EligibilityClassification classification) => classification switch
    {
        EligibilityClassification.Eligible => "Đủ điều kiện dự thi",
        EligibilityClassification.Ineligible => "Chưa đủ điều kiện dự thi",
        EligibilityClassification.NeedsData => "Chờ bổ sung dữ liệu",
        _ => classification.ToString()
    };

    public static string ToVietnamese(this EligibilityApprovalStatus status) => status switch
    {
        EligibilityApprovalStatus.Draft => "Bản nháp",
        EligibilityApprovalStatus.PendingApproval => "Chờ Chủ nhiệm phê duyệt",
        EligibilityApprovalStatus.Returned => "Chủ nhiệm trả lại bổ sung",
        EligibilityApprovalStatus.Approved => "Đã phê duyệt chính thức",
        EligibilityApprovalStatus.Superseded => "Đã thay thế bởi bản xét lại",
        _ => status.ToString()
    };

    public static string ToVietnamese(this EligibilityWorkflowActionType actionType) => actionType switch
    {
        EligibilityWorkflowActionType.Created => "Khởi tạo biên bản xét tư cách",
        EligibilityWorkflowActionType.Refreshed => "Cập nhật tổng hợp lại dữ liệu nguồn",
        EligibilityWorkflowActionType.ReviewerNoteUpdated => "Cập nhật ghi chú đối chiếu",
        EligibilityWorkflowActionType.SubmittedToHomeroom => "Gửi Chủ nhiệm lớp phê duyệt",
        EligibilityWorkflowActionType.ReturnedByHomeroom => "Chủ nhiệm lớp trả lại yêu cầu bổ sung",
        EligibilityWorkflowActionType.ApprovedByHomeroom => "Chủ nhiệm lớp phê duyệt cuối cùng",
        EligibilityWorkflowActionType.ReevaluationVersionCreated => "Khởi tạo phiên bản xét lại mới",
        EligibilityWorkflowActionType.SupersededByNewApproval => "Chuyển trạng thái thay thế khi bản mới được duyệt",
        _ => actionType.ToString()
    };
}
