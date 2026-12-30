using System.Text.Json;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Grade;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Configurable additional eligibility condition configured by QLĐT (SRS FR-EX-016, FR-ELG-001).
/// </summary>
public sealed record AdditionalEligibilityConditionRule(
    string Code,
    string DisplayName,
    bool IsActive = true);

/// <summary>
/// Policy parameters governing Exam Eligibility Assessment (FR-ELG-001..008, FR-EX-016, DEC-ADR-016, DEC-ADR-017).
/// </summary>
public sealed record ExamEligibilityPolicyOptions(
    decimal MinRequiredBp = GradeCalculator.PassThreshold,
    AttendanceEligibilityPolicyOptions? AttendancePolicy = null,
    bool RequireNoDraftOrReopenedJournals = true,
    bool RequireAllPastScheduledLessonsHaveJournals = true,
    IReadOnlyList<AdditionalEligibilityConditionRule>? AdditionalConditions = null)
{
    public const string BusinessConfigurationKey = "Eligibility.DefaultRules";

    public static readonly ExamEligibilityPolicyOptions Default = new();

    public AttendanceEligibilityPolicyOptions EffectiveAttendancePolicy =>
        AttendancePolicy ?? AttendanceEligibilityPolicyOptions.Default;

    public IReadOnlyList<AdditionalEligibilityConditionRule> ActiveAdditionalConditions =>
        AdditionalConditions?.Where(c => c.IsActive && !string.IsNullOrWhiteSpace(c.Code)).ToList()
        ?? [];

    public void Validate()
    {
        Guard.Ensure(
            MinRequiredBp is >= GradeCalculator.MinScore and <= GradeCalculator.MaxScore,
            "ELIGIBILITY_POLICY_INVALID_MIN_BP",
            "Ngưỡng điểm bộ phận (BP) tối thiểu phải nằm trong thang điểm từ 0,0 đến 10,0.");

        EffectiveAttendancePolicy.Validate();
    }
}

/// <summary>
/// Pure input model for evaluating a single student's exam eligibility within a specific Course Offering (FR-ELG-001..003).
/// Attendance figures MUST originate from <see cref="AttendanceEligibilityEvaluator"/> for the exact same (CourseOfferingId, StudentId).
/// </summary>
public sealed record StudentEligibilityEvaluationInput(
    Guid CourseOfferingId,
    Guid StudentId,
    int RosterOrderNumber,
    string SnapshotStudentCode,
    string SnapshotStudentFullName,
    Guid SnapshotClassId,
    string SnapshotClassCode,
    StudentStatus CurrentStudentStatus,
    StudentAttendanceEligibilitySnapshot AttendanceSnapshot,
    int MissingPastScheduleJournalCount,
    decimal? ComponentGradeBp,
    bool IsComponentGradeConfirmed,
    IReadOnlyDictionary<string, bool?>? AdditionalConditionOutcomes = null);

/// <summary>
/// Pure deterministic output of <see cref="ExamEligibilityEvaluator"/>.
/// No manual bypass or hard-rule override is permitted (FR-EX-016).
/// </summary>
public sealed record StudentEligibilityEvaluationResult(
    EligibilityClassification Classification,
    bool IsStudentStatusValid,
    bool? IsAttendanceEligible,
    bool? IsBpEligible,
    bool? AreAdditionalConditionsMet,
    IReadOnlyList<string> ReasonCodes,
    string ReasonCodesJson,
    string ReasonDisplaySummary,
    string? AdditionalConditionsEvaluatedJson);

/// <summary>
/// Centralized pure Domain Service implementing the 3-way Exam Eligibility classification rules
/// (Eligible / Ineligible / NeedsData) without duplicating <see cref="AttendanceEligibilityEvaluator"/> (FR-ELG-001..008, FR-EX-016).
/// </summary>
public static class ExamEligibilityEvaluator
{
    public static StudentEligibilityEvaluationResult EvaluateStudent(
        StudentEligibilityEvaluationInput input,
        ExamEligibilityPolicyOptions? policyOptions = null)
    {
        Guard.Ensure(input is not null, "ELIGIBILITY_INPUT_REQUIRED", "Dữ liệu đầu vào xét tư cách dự thi không hợp lệ.");
        Guard.Ensure(input!.CourseOfferingId != Guid.Empty, "ELIGIBILITY_OFFERING_REQUIRED", "Bắt buộc xác định Lớp học phần khi xét tư cách dự thi.");
        Guard.Ensure(input.StudentId != Guid.Empty, "ELIGIBILITY_STUDENT_REQUIRED", "Bắt buộc xác định Học viên khi xét tư cách dự thi.");
        Guard.Ensure(input.AttendanceSnapshot is not null, "ELIGIBILITY_ATTENDANCE_REQUIRED", "Thiếu kết quả tổng hợp chuyên cần của học viên.");

        // Prevent cross-Course-Offering or cross-Student data contamination!
        Guard.Ensure(
            input.AttendanceSnapshot!.CourseOfferingId == input.CourseOfferingId
            && input.AttendanceSnapshot.StudentId == input.StudentId,
            "ELIGIBILITY_ATTENDANCE_IDENTITY_MISMATCH",
            "Dữ liệu chuyên cần không khớp với Học viên hoặc Lớp học phần đang xét tư cách dự thi.");

        Guard.Ensure(
            input.MissingPastScheduleJournalCount >= 0,
            "ELIGIBILITY_NEGATIVE_MISSING_JOURNALS",
            "Số buổi lịch học đã qua chưa lập sổ đầu bài không được âm.");

        if (input.ComponentGradeBp.HasValue)
        {
            GradeCalculator.ValidateRange(input.ComponentGradeBp.Value, "Điểm bộ phận (BP)");
        }

        var policy = policyOptions ?? ExamEligibilityPolicyOptions.Default;
        policy.Validate();

        var reasonCodes = new List<string>();
        var ineligibleMessages = new List<string>();
        var needsDataMessages = new List<string>();

        // 1. Student Academic Status Check (Studying = valid; OnLeave/DroppedOut/Graduated = Ineligible per FR-EX-016)
        bool isStudentStatusValid = input.CurrentStudentStatus == StudentStatus.Studying;
        if (!isStudentStatusValid)
        {
            reasonCodes.Add(EligibilityReasonCodes.StudentStatusNotStudying);
            ineligibleMessages.Add($"Trạng thái học tập hiện tại là '{input.CurrentStudentStatus.ToVietnamese()}' (yêu cầu Đang học).");
        }

        // 2. Attendance & Class Journal Completeness Check (delegated strictly to AttendanceSnapshot + journal completeness)
        var att = input.AttendanceSnapshot;
        bool hasUnconfirmedJournals = policy.RequireNoDraftOrReopenedJournals && att.UnconfirmedSessionsCount > 0;
        bool hasMissingPastJournals = policy.RequireAllPastScheduledLessonsHaveJournals && input.MissingPastScheduleJournalCount > 0;

        bool? isAttendanceEligible;
        if (att.EligibilityResult == AttendanceEligibilityOutcome.Ineligible)
        {
            isAttendanceEligible = false;
            var attCode = att.ReasonCode ?? EligibilityReasonCodes.AbsenceRateOver20Percent;
            reasonCodes.Add(attCode);
            var ratePct = att.AttendanceRatePercentage?.ToString("0.##") ?? "0";
            var maxPct = (att.MaxAllowedAbsenceRate * 100m).ToString("0.##");
            ineligibleMessages.Add(
                $"Vắng {att.EvaluatedAbsentPeriods}/{att.TotalPlannedPeriods} tiết kế hoạch ({ratePct}% > {maxPct}%).");
        }
        else if (att.EligibilityResult == AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods)
        {
            isAttendanceEligible = null;
            reasonCodes.Add(EligibilityReasonCodes.MissingOrZeroPlannedPeriods);
            needsDataMessages.Add("Chưa có tổng số tiết kế hoạch hợp lệ (> 0) của học phần.");
        }
        else if (hasUnconfirmedJournals || hasMissingPastJournals)
        {
            isAttendanceEligible = null;
        }
        else
        {
            isAttendanceEligible = true;
        }

        if (hasUnconfirmedJournals)
        {
            reasonCodes.Add(EligibilityReasonCodes.UnconfirmedClassJournals);
            needsDataMessages.Add($"Còn {att.UnconfirmedSessionsCount} buổi Sổ đầu bài bản nháp/mở lại chưa được Giảng viên xác nhận.");
        }

        if (hasMissingPastJournals)
        {
            reasonCodes.Add(EligibilityReasonCodes.MissingPastScheduleJournals);
            needsDataMessages.Add($"Còn {input.MissingPastScheduleJournalCount} buổi lịch học đã qua ngày dạy nhưng chưa lập Sổ đầu bài.");
        }

        // 3. Component Grade (BP >= MinRequiredBp, Faculty-confirmed per FR-EX-016 & FR-ELG-003)
        bool? isBpEligible;
        if (!input.IsComponentGradeConfirmed || !input.ComponentGradeBp.HasValue)
        {
            isBpEligible = null;
            reasonCodes.Add(EligibilityReasonCodes.MissingConfirmedComponentGrade);
            needsDataMessages.Add(input.ComponentGradeBp.HasValue
                ? $"Điểm bộ phận (BP = {input.ComponentGradeBp.Value:0.#}) chưa được Khoa xác nhận."
                : "Chưa có điểm bộ phận (BP) được Khoa xác nhận.");
        }
        else if (input.ComponentGradeBp.Value < policy.MinRequiredBp)
        {
            isBpEligible = false;
            reasonCodes.Add(EligibilityReasonCodes.ComponentGradeBelowMinimum);
            ineligibleMessages.Add(
                $"Điểm bộ phận BP = {input.ComponentGradeBp.Value:0.#} chưa đạt mức tối thiểu {policy.MinRequiredBp:0.#}.");
        }
        else
        {
            isBpEligible = true;
        }

        // 4. Optional Additional Conditions Configured by QLĐT (FR-EX-016, FR-ELG-001)
        bool? areAdditionalConditionsMet = true;
        string? additionalConditionsJson = null;
        var activeExtraRules = policy.ActiveAdditionalConditions;
        if (activeExtraRules.Count > 0)
        {
            var evaluatedItems = new List<object>(activeExtraRules.Count);
            bool anyFailed = false;
            bool anyPending = false;

            foreach (var rule in activeExtraRules)
            {
                bool? outcome = null;
                if (input.AdditionalConditionOutcomes is not null
                    && input.AdditionalConditionOutcomes.TryGetValue(rule.Code, out var val))
                {
                    outcome = val;
                }

                evaluatedItems.Add(new { rule.Code, rule.DisplayName, Outcome = outcome });

                if (outcome == false)
                {
                    anyFailed = true;
                    ineligibleMessages.Add($"Chưa đạt điều kiện bổ sung: {rule.DisplayName}.");
                }
                else if (outcome is null)
                {
                    anyPending = true;
                    needsDataMessages.Add($"Chưa xác nhận điều kiện bổ sung: {rule.DisplayName}.");
                }
            }

            additionalConditionsJson = JsonSerializer.Serialize(evaluatedItems);

            if (anyFailed)
            {
                areAdditionalConditionsMet = false;
                reasonCodes.Add(EligibilityReasonCodes.AdditionalConditionsFailed);
            }
            else if (anyPending)
            {
                areAdditionalConditionsMet = null;
                reasonCodes.Add(EligibilityReasonCodes.AdditionalConditionsPendingData);
            }
        }

        // 5. Final 3-Way Classification Decision (Ineligible > NeedsData > Eligible)
        EligibilityClassification classification;
        string summary;

        if (!isStudentStatusValid
            || isAttendanceEligible == false
            || isBpEligible == false
            || areAdditionalConditionsMet == false)
        {
            classification = EligibilityClassification.Ineligible;
            summary = string.Join(" ", ineligibleMessages);
            if (needsDataMessages.Count > 0)
            {
                summary = $"{summary} (Ghi nhận thêm dữ liệu chưa hoàn tất: {string.Join(" ", needsDataMessages)})";
            }
        }
        else if (isAttendanceEligible is null
                 || isBpEligible is null
                 || areAdditionalConditionsMet is null
                 || needsDataMessages.Count > 0)
        {
            classification = EligibilityClassification.NeedsData;
            summary = string.Join(" ", needsDataMessages);
        }
        else
        {
            classification = EligibilityClassification.Eligible;
            var ratePct = att.AttendanceRatePercentage?.ToString("0.##") ?? "0";
            summary =
                $"Đủ điều kiện dự thi: Đang học; chuyên cần vắng {att.EvaluatedAbsentPeriods}/{att.TotalPlannedPeriods} tiết ({ratePct}% <= {(att.MaxAllowedAbsenceRate * 100m):0.##}%); điểm BP = {input.ComponentGradeBp!.Value:0.#} >= {policy.MinRequiredBp:0.#}.";
        }

        var distinctCodes = reasonCodes.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        return new StudentEligibilityEvaluationResult(
            Classification: classification,
            IsStudentStatusValid: isStudentStatusValid,
            IsAttendanceEligible: isAttendanceEligible,
            IsBpEligible: isBpEligible,
            AreAdditionalConditionsMet: areAdditionalConditionsMet,
            ReasonCodes: distinctCodes,
            ReasonCodesJson: JsonSerializer.Serialize(distinctCodes),
            ReasonDisplaySummary: summary,
            AdditionalConditionsEvaluatedJson: additionalConditionsJson);
    }
}
