using System.Security.Cryptography;
using System.Text;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Aggregate Root representing a versioned Exam Eligibility Approval Record for a Course Offering
/// ([Academic].[ExamEligibilityApprovalRecords]) (SRS FR-ELG-001..011, FR-EX-015, DEC-ADR-016, DEC-ADR-017).
/// </summary>
public sealed class ExamEligibilityApprovalRecord : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string Code { get; private set; } = string.Empty;
    public Guid CourseOfferingId { get; private set; }
    public Guid AcademicYearId { get; private set; }
    public Guid SemesterId { get; private set; }
    public Guid SubjectId { get; private set; }
    public Guid FacultyId { get; private set; }
    public Guid ClassId { get; private set; }

    public int VersionNumber { get; private set; }
    public Guid? PreviousApprovalRecordId { get; private set; }
    public string? ReevaluationReason { get; private set; }

    public EligibilityApprovalStatus Status { get; private set; } = EligibilityApprovalStatus.Draft;

    public int TotalStudentsCount { get; private set; }
    public int EligibleCount { get; private set; }
    public int IneligibleCount { get; private set; }
    public int NeedsDataCount { get; private set; }

    public decimal MaxAllowedAbsenceRate { get; private set; }
    public bool IncludeExcusedAbsencesInRate { get; private set; }
    public decimal MinRequiredBp { get; private set; }

    public DateTimeOffset PreparedAt { get; private set; }
    public Guid PreparedByUserId { get; private set; }
    public string PreparedByFullName { get; private set; } = string.Empty;
    public DateTimeOffset LastEvaluatedAt { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }
    public Guid? SubmittedByUserId { get; private set; }
    public string? SubmittedByFullName { get; private set; }
    public string? SubmissionNote { get; private set; }

    public DateTimeOffset? ReturnedAt { get; private set; }
    public Guid? ReturnedByUserId { get; private set; }
    public string? ReturnedByFullName { get; private set; }
    public string? ReturnReason { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }
    public Guid? ApprovedByUserId { get; private set; }
    public Guid? ApprovedByStaffId { get; private set; }
    public string? ApprovedByFullName { get; private set; }
    public Guid? VerifiedHomeroomAssignmentId { get; private set; }
    public string? ApprovalNotes { get; private set; }

    public DateTimeOffset? SupersededAt { get; private set; }
    public Guid? SupersededByApprovalRecordId { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public bool IsEditableDraftOrReturned =>
        Status is EligibilityApprovalStatus.Draft
            or EligibilityApprovalStatus.Returned
            or EligibilityApprovalStatus.PendingApproval;

    public bool IsImmutableApprovedOrSuperseded =>
        Status is EligibilityApprovalStatus.Approved or EligibilityApprovalStatus.Superseded;

    private ExamEligibilityApprovalRecord()
    {
    }

    public static string BuildDocumentCode(string courseOfferingCode, int versionNumber)
    {
        var cleanOfferingCode = Guard.AgainstNullOrWhiteSpace(
            courseOfferingCode,
            "ELIGIBILITY_OFFERING_CODE_REQUIRED",
            "Mã lớp học phần không được để trống.").ToUpperInvariant();

        var raw = $"BBTC-{cleanOfferingCode}-V{versionNumber}";
        return raw.Length <= 100 ? raw : raw[..100];
    }

    public static ExamEligibilityApprovalRecord CreateInitialDraft(
        string courseOfferingCode,
        Guid courseOfferingId,
        Guid academicYearId,
        Guid semesterId,
        Guid subjectId,
        Guid facultyId,
        Guid classId,
        ExamEligibilityPolicyOptions policy,
        Guid preparedByUserId,
        string preparedByFullName,
        string? actorUserName,
        DateTimeOffset now,
        Guid? explicitId = null)
    {
        ValidateCoreIdentifiers(courseOfferingId, academicYearId, semesterId, subjectId, facultyId, classId, preparedByUserId);
        policy.Validate();

        var record = new ExamEligibilityApprovalRecord
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            Code = BuildDocumentCode(courseOfferingCode, 1),
            CourseOfferingId = courseOfferingId,
            AcademicYearId = academicYearId,
            SemesterId = semesterId,
            SubjectId = subjectId,
            FacultyId = facultyId,
            ClassId = classId,
            VersionNumber = 1,
            PreviousApprovalRecordId = null,
            ReevaluationReason = null,
            Status = EligibilityApprovalStatus.Draft,
            MaxAllowedAbsenceRate = policy.EffectiveAttendancePolicy.MaxAllowedAbsenceRate,
            IncludeExcusedAbsencesInRate = policy.EffectiveAttendancePolicy.IncludeExcusedAbsencesInEligibilityRate,
            MinRequiredBp = policy.MinRequiredBp,
            PreparedAt = now,
            PreparedByUserId = preparedByUserId,
            PreparedByFullName = Guard.AgainstExceedingLength(
                Guard.AgainstNullOrWhiteSpace(preparedByFullName, "ELIGIBILITY_PREPARER_NAME_REQUIRED", "Thiếu họ tên người lập biên bản."),
                200,
                "ELIGIBILITY_PREPARER_NAME_TOO_LONG",
                "Họ tên người lập biên bản không vượt quá 200 ký tự."),
            LastEvaluatedAt = now
        };

        record.MarkCreated(now, actorUserName);
        return record;
    }

    public static ExamEligibilityApprovalRecord CreateReevaluationDraft(
        ExamEligibilityApprovalRecord previousApprovedRecord,
        string courseOfferingCode,
        string reevaluationReason,
        ExamEligibilityPolicyOptions policy,
        Guid preparedByUserId,
        string preparedByFullName,
        string? actorUserName,
        DateTimeOffset now)
    {
        Guard.Ensure(
            previousApprovedRecord is not null,
            "ELIGIBILITY_PREVIOUS_RECORD_REQUIRED",
            "Bắt buộc xác định biên bản phiên bản trước khi khởi tạo đợt xét lại (FR-ELG-009).");

        Guard.Ensure(
            previousApprovedRecord!.Status is EligibilityApprovalStatus.Approved or EligibilityApprovalStatus.Superseded,
            "ELIGIBILITY_PREVIOUS_MUST_BE_APPROVED",
            "Chỉ khởi tạo phiên bản xét lại mới khi biên bản trước đã được Chủ nhiệm lớp phê duyệt. Nếu biên bản đang ở Bản nháp hoặc Đã trả lại, vui lòng cập nhật trực tiếp trên biên bản hiện hành.");

        var cleanReason = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(
                reevaluationReason,
                "ELIGIBILITY_REEVALUATION_REASON_REQUIRED",
                "Bắt buộc nhập lý do khi khởi tạo phiên bản biên bản xét tư cách dự thi mới (FR-ELG-009)."),
            500,
            "ELIGIBILITY_REEVALUATION_REASON_TOO_LONG",
            "Lý do xét lại không vượt quá 500 ký tự.");

        policy.Validate();
        int nextVersion = previousApprovedRecord.VersionNumber + 1;

        var record = new ExamEligibilityApprovalRecord
        {
            Id = Guid.NewGuid(),
            Code = BuildDocumentCode(courseOfferingCode, nextVersion),
            CourseOfferingId = previousApprovedRecord.CourseOfferingId,
            AcademicYearId = previousApprovedRecord.AcademicYearId,
            SemesterId = previousApprovedRecord.SemesterId,
            SubjectId = previousApprovedRecord.SubjectId,
            FacultyId = previousApprovedRecord.FacultyId,
            ClassId = previousApprovedRecord.ClassId,
            VersionNumber = nextVersion,
            PreviousApprovalRecordId = previousApprovedRecord.Id,
            ReevaluationReason = cleanReason,
            Status = EligibilityApprovalStatus.Draft,
            MaxAllowedAbsenceRate = policy.EffectiveAttendancePolicy.MaxAllowedAbsenceRate,
            IncludeExcusedAbsencesInRate = policy.EffectiveAttendancePolicy.IncludeExcusedAbsencesInEligibilityRate,
            MinRequiredBp = policy.MinRequiredBp,
            PreparedAt = now,
            PreparedByUserId = preparedByUserId,
            PreparedByFullName = Guard.AgainstExceedingLength(
                Guard.AgainstNullOrWhiteSpace(preparedByFullName, "ELIGIBILITY_PREPARER_NAME_REQUIRED", "Thiếu họ tên người lập biên bản xét lại."),
                200,
                "ELIGIBILITY_PREPARER_NAME_TOO_LONG",
                "Họ tên người lập không vượt quá 200 ký tự."),
            LastEvaluatedAt = now
        };

        record.MarkCreated(now, actorUserName);
        return record;
    }

    public void ApplyEvaluationSummary(
        IReadOnlyCollection<ExamEligibilityAssessment> assessments,
        ExamEligibilityPolicyOptions policy,
        DateTimeOffset evaluatedAt,
        string? actorUserName)
    {
        Guard.Ensure(
            IsEditableDraftOrReturned,
            "ELIGIBILITY_RECORD_LOCKED_FOR_REFRESH",
            $"Biên bản đang ở trạng thái '{Status.ToVietnamese()}', không được phép tổng hợp lại hoặc sửa đổi dữ liệu (FR-ELG-008, FR-ELG-009).");

        Guard.Ensure(
            assessments is not null && assessments.Count > 0,
            "ELIGIBILITY_EMPTY_ROSTER",
            "Lớp học phần chưa có học viên đang theo học trong danh sách để lập biên bản xét tư cách dự thi.");

        policy.Validate();

        foreach (var item in assessments!)
        {
            Guard.Ensure(
                item.ApprovalRecordId == Id && item.CourseOfferingId == CourseOfferingId,
                "ELIGIBILITY_ASSESSMENT_MISMATCH",
                "Dòng đánh giá học viên không khớp với biên bản hoặc lớp học phần đang xét.");
        }

        TotalStudentsCount = assessments.Count;
        EligibleCount = assessments.Count(x => x.Classification == EligibilityClassification.Eligible);
        IneligibleCount = assessments.Count(x => x.Classification == EligibilityClassification.Ineligible);
        NeedsDataCount = assessments.Count(x => x.Classification == EligibilityClassification.NeedsData);

        MaxAllowedAbsenceRate = policy.EffectiveAttendancePolicy.MaxAllowedAbsenceRate;
        IncludeExcusedAbsencesInRate = policy.EffectiveAttendancePolicy.IncludeExcusedAbsencesInEligibilityRate;
        MinRequiredBp = policy.MinRequiredBp;
        LastEvaluatedAt = evaluatedAt;

        MarkUpdated(evaluatedAt, actorUserName);
    }

    public ExamEligibilityWorkflowHistory SubmitToHomeroom(
        Guid actorUserId,
        string actorUserName,
        string actorFullName,
        string? submissionNote,
        DateTimeOffset now)
    {
        Guard.Ensure(
            IsEditableDraftOrReturned,
            "ELIGIBILITY_INVALID_SUBMIT_STATE",
            $"Chỉ có thể gửi Chủ nhiệm lớp phê duyệt khi biên bản đang ở trạng thái Bản nháp hoặc Đã trả lại (hiện tại: '{Status.ToVietnamese()}').");

        Guard.Ensure(
            TotalStudentsCount > 0,
            "ELIGIBILITY_SUBMIT_EMPTY_ROSTER",
            "Không thể gửi duyệt biên bản chưa có dữ liệu đánh giá học viên.");

        var previousStatus = Status;
        Status = EligibilityApprovalStatus.PendingApproval;
        SubmittedAt = now;
        SubmittedByUserId = actorUserId;
        SubmittedByFullName = Guard.AgainstNullOrWhiteSpace(actorFullName, "ELIGIBILITY_ACTOR_REQUIRED", "Thiếu thông tin người gửi duyệt.");
        SubmissionNote = string.IsNullOrWhiteSpace(submissionNote) ? null : submissionNote.Trim();
        MarkUpdated(now, actorUserName);

        return ExamEligibilityWorkflowHistory.Record(
            Id,
            CourseOfferingId,
            VersionNumber,
            EligibilityWorkflowActionType.SubmittedToHomeroom,
            previousStatus,
            Status,
            actorUserId,
            actorUserName,
            SubmittedByFullName,
            SubmissionNote,
            now);
    }

    public ExamEligibilityWorkflowHistory ReturnByHomeroom(
        Guid actorUserId,
        string actorUserName,
        string actorFullName,
        string returnReason,
        DateTimeOffset now)
    {
        Guard.Ensure(
            !IsImmutableApprovedOrSuperseded,
            "ELIGIBILITY_INVALID_RETURN_STATE",
            $"Không thể ghi nhận yêu cầu bổ sung cho biên bản đã phê duyệt chốt (hiện tại: '{Status.ToVietnamese()}').");

        var cleanReason = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(
                returnReason,
                "ELIGIBILITY_RETURN_REASON_REQUIRED",
                "Bắt buộc nhập nội dung lý do khi Chủ nhiệm lớp ghi nhận yêu cầu bổ sung dữ liệu nguồn (FR-ELG-004)."),
            500,
            "ELIGIBILITY_RETURN_REASON_TOO_LONG",
            "Lý do yêu cầu bổ sung không vượt quá 500 ký tự.");

        var previousStatus = Status;
        Status = EligibilityApprovalStatus.Returned;
        ReturnedAt = now;
        ReturnedByUserId = actorUserId;
        ReturnedByFullName = Guard.AgainstNullOrWhiteSpace(actorFullName, "ELIGIBILITY_ACTOR_REQUIRED", "Thiếu họ tên Chủ nhiệm lớp.");
        ReturnReason = cleanReason;
        MarkUpdated(now, actorUserName);

        return ExamEligibilityWorkflowHistory.Record(
            Id,
            CourseOfferingId,
            VersionNumber,
            EligibilityWorkflowActionType.ReturnedByHomeroom,
            previousStatus,
            Status,
            actorUserId,
            actorUserName,
            ReturnedByFullName,
            cleanReason,
            now);
    }

    public ExamEligibilityWorkflowHistory ApproveByHomeroom(
        Guid approvedByUserId,
        Guid approvedByStaffId,
        string actorUserName,
        string approvedByFullName,
        Guid verifiedHomeroomAssignmentId,
        string? approvalNotes,
        DateTimeOffset now)
    {
        Guard.Ensure(
            !IsImmutableApprovedOrSuperseded,
            "ELIGIBILITY_INVALID_APPROVE_STATE",
            $"Biên bản này đã được phê duyệt chốt từ trước (trạng thái hiện tại: '{Status.ToVietnamese()}'). Nếu cần xét lại, vui lòng khởi tạo phiên bản xét lại mới.");

        // Confirmed business decision OQ-05 (2.5): All NeedsData students must be resolved before final Homeroom approval!
        Guard.Ensure(
            NeedsDataCount == 0,
            "ELIGIBILITY_APPROVAL_BLOCKED_NEEDS_DATA",
            $"Biên bản còn {NeedsDataCount} học viên ở trạng thái 'Chờ bổ sung dữ liệu'. Vui lòng chờ hoàn tất dữ liệu nguồn (điểm BP xác nhận, Sổ đầu bài, tiết kế hoạch) và tổng hợp lại trước khi phê duyệt chốt biên bản.");

        Guard.Ensure(
            TotalStudentsCount > 0 && (EligibleCount + IneligibleCount == TotalStudentsCount),
            "ELIGIBILITY_COUNTS_INCONSISTENT",
            "Tổng số học viên đủ điều kiện và chưa đủ điều kiện không khớp với tổng quân số biên bản.");

        Guard.Ensure(
            approvedByUserId != Guid.Empty
            && approvedByStaffId != Guid.Empty
            && verifiedHomeroomAssignmentId != Guid.Empty,
            "ELIGIBILITY_HOMEROOM_ASSIGNMENT_REQUIRED",
            "Phê duyệt biên bản bắt buộc gắn với phân công Chủ nhiệm lớp đang còn hiệu lực tại thời điểm duyệt (FR-ELG-006).");

        var previousStatus = Status;
        Status = EligibilityApprovalStatus.Approved;
        ApprovedAt = now;
        ApprovedByUserId = approvedByUserId;
        ApprovedByStaffId = approvedByStaffId;
        ApprovedByFullName = Guard.AgainstNullOrWhiteSpace(approvedByFullName, "ELIGIBILITY_APPROVER_NAME_REQUIRED", "Thiếu họ tên Chủ nhiệm phê duyệt.");
        VerifiedHomeroomAssignmentId = verifiedHomeroomAssignmentId;
        ApprovalNotes = string.IsNullOrWhiteSpace(approvalNotes) ? null : approvalNotes.Trim();
        MarkUpdated(now, actorUserName);

        return ExamEligibilityWorkflowHistory.Record(
            Id,
            CourseOfferingId,
            VersionNumber,
            EligibilityWorkflowActionType.ApprovedByHomeroom,
            previousStatus,
            Status,
            approvedByUserId,
            actorUserName,
            ApprovedByFullName,
            ApprovalNotes ?? "Chủ nhiệm lớp phê duyệt chính thức biên bản xét tư cách dự thi.",
            now);
    }

    public ExamEligibilityWorkflowHistory MarkSuperseded(
        Guid newApprovedRecordId,
        Guid actorUserId,
        string actorUserName,
        string actorFullName,
        DateTimeOffset now)
    {
        Guard.Ensure(
            Status == EligibilityApprovalStatus.Approved,
            "ELIGIBILITY_SUPERSEDE_REQUIRES_APPROVED",
            "Chỉ biên bản đã phê duyệt mới chuyển sang trạng thái đã thay thế khi phiên bản xét lại mới được duyệt.");

        Guard.Ensure(
            newApprovedRecordId != Guid.Empty && newApprovedRecordId != Id,
            "ELIGIBILITY_INVALID_SUPERSEDING_RECORD",
            "Mã biên bản phiên bản mới thay thế không hợp lệ.");

        var previousStatus = Status;
        Status = EligibilityApprovalStatus.Superseded;
        SupersededAt = now;
        SupersededByApprovalRecordId = newApprovedRecordId;
        MarkUpdated(now, actorUserName);

        return ExamEligibilityWorkflowHistory.Record(
            Id,
            CourseOfferingId,
            VersionNumber,
            EligibilityWorkflowActionType.SupersededByNewApproval,
            previousStatus,
            Status,
            actorUserId,
            actorUserName,
            actorFullName,
            $"Được thay thế bởi biên bản phiên bản mới đã phê duyệt ({newApprovedRecordId}), giữ nguyên toàn bộ Snapshot cũ để đối chiếu lịch sử.",
            now);
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
        Guard.Ensure(
            !IsImmutableApprovedOrSuperseded,
            "ELIGIBILITY_APPROVED_CANNOT_DELETE",
            "Biên bản xét tư cách dự thi đã được Chủ nhiệm phê duyệt là hồ sơ pháp lý bất biến, tuyệt đối không được phép xóa.");

        IsDeleted = true;
        DeletedAt = timestamp;
        DeletedBy = actor;
    }

    public void Restore()
    {
        IsDeleted = false;
        DeletedAt = null;
        DeletedBy = null;
    }

    private static void ValidateCoreIdentifiers(
        Guid courseOfferingId,
        Guid academicYearId,
        Guid semesterId,
        Guid subjectId,
        Guid facultyId,
        Guid classId,
        Guid preparedByUserId)
    {
        Guard.Ensure(courseOfferingId != Guid.Empty, "ELIGIBILITY_OFFERING_REQUIRED", "Mã lớp học phần không hợp lệ.");
        Guard.Ensure(academicYearId != Guid.Empty, "ELIGIBILITY_YEAR_REQUIRED", "Mã năm học không hợp lệ.");
        Guard.Ensure(semesterId != Guid.Empty, "ELIGIBILITY_SEMESTER_REQUIRED", "Mã học kỳ không hợp lệ.");
        Guard.Ensure(subjectId != Guid.Empty, "ELIGIBILITY_SUBJECT_REQUIRED", "Mã môn học không hợp lệ.");
        Guard.Ensure(facultyId != Guid.Empty, "ELIGIBILITY_FACULTY_REQUIRED", "Mã khoa chuyên môn không hợp lệ.");
        Guard.Ensure(classId != Guid.Empty, "ELIGIBILITY_CLASS_REQUIRED", "Mã lớp không hợp lệ.");
        Guard.Ensure(preparedByUserId != Guid.Empty, "ELIGIBILITY_PREPARER_REQUIRED", "Thiếu định danh người lập biên bản.");
    }
}

/// <summary>
/// Per-student evaluation item belonging to an <see cref="ExamEligibilityApprovalRecord"/>
/// ([Academic].[ExamEligibilityAssessments]) (SRS FR-ELG-001..008, DEC-ADR-017).
/// Preserves TotalPlannedPeriods, TotalAbsentPeriods, AttendanceRate, Classification, BP, StudentStatus, and AssessedAt.
/// </summary>
public sealed class ExamEligibilityAssessment : EntityBase
{
    public Guid ApprovalRecordId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid StudentId { get; private set; }

    public int RosterOrderNumber { get; private set; }
    public string SnapshotStudentCode { get; private set; } = string.Empty;
    public string SnapshotStudentFullName { get; private set; } = string.Empty;
    public Guid SnapshotClassId { get; private set; }
    public string SnapshotClassCode { get; private set; } = string.Empty;

    public EligibilityClassification Classification { get; private set; }

    public StudentStatus StudentStatusAtEvaluation { get; private set; }
    public bool IsStudentStatusValid { get; private set; }

    public int ConfirmedJournalSessionsCount { get; private set; }
    public int UnconfirmedJournalSessionsCount { get; private set; }
    public int MissingScheduleJournalCount { get; private set; }

    public int TotalPlannedPeriods { get; private set; }
    public int AttendedPeriods { get; private set; }
    public int ExcusedAbsentPeriods { get; private set; }
    public int UnexcusedAbsentPeriods { get; private set; }
    public int TotalAbsentPeriods { get; private set; }
    public int EvaluatedAbsentPeriods { get; private set; }
    public decimal? AttendanceRate { get; private set; }
    public AttendanceEligibilityOutcome AttendanceEligibilityResult { get; private set; }
    public bool? IsAttendanceEligible { get; private set; }

    public decimal? ComponentGradeBp { get; private set; }
    public bool IsComponentGradeConfirmed { get; private set; }
    public bool? IsBpEligible { get; private set; }

    public string? AdditionalConditionsEvaluatedJson { get; private set; }
    public bool? AreAdditionalConditionsMet { get; private set; }

    public string ReasonCodesJson { get; private set; } = "[]";
    public string ReasonDisplaySummary { get; private set; } = string.Empty;
    public string? ReviewerComparisonNote { get; private set; }
    public DateTimeOffset AssessedAt { get; private set; }

    private ExamEligibilityAssessment()
    {
    }

    public static ExamEligibilityAssessment CreateFromEvaluation(
        Guid approvalRecordId,
        StudentEligibilityEvaluationInput input,
        StudentEligibilityEvaluationResult evaluation,
        string? existingReviewerNote = null)
    {
        Guard.Ensure(approvalRecordId != Guid.Empty, "ASSESSMENT_RECORD_REQUIRED", "Thiếu mã biên bản xét tư cách dự thi.");
        var att = input.AttendanceSnapshot;

        return new ExamEligibilityAssessment
        {
            Id = Guid.NewGuid(),
            ApprovalRecordId = approvalRecordId,
            CourseOfferingId = input.CourseOfferingId,
            StudentId = input.StudentId,
            RosterOrderNumber = input.RosterOrderNumber,
            SnapshotStudentCode = Guard.AgainstNullOrWhiteSpace(input.SnapshotStudentCode, "ASSESSMENT_CODE_REQUIRED", "Thiếu mã học viên."),
            SnapshotStudentFullName = Guard.AgainstNullOrWhiteSpace(input.SnapshotStudentFullName, "ASSESSMENT_NAME_REQUIRED", "Thiếu họ tên học viên."),
            SnapshotClassId = input.SnapshotClassId,
            SnapshotClassCode = Guard.AgainstNullOrWhiteSpace(input.SnapshotClassCode, "ASSESSMENT_CLASS_REQUIRED", "Thiếu mã lớp học viên."),
            Classification = evaluation.Classification,
            StudentStatusAtEvaluation = input.CurrentStudentStatus,
            IsStudentStatusValid = evaluation.IsStudentStatusValid,
            ConfirmedJournalSessionsCount = att.ConfirmedSessionsCount,
            UnconfirmedJournalSessionsCount = att.UnconfirmedSessionsCount,
            MissingScheduleJournalCount = input.MissingPastScheduleJournalCount,
            TotalPlannedPeriods = att.TotalPlannedPeriods,
            AttendedPeriods = att.TotalAttendedPeriods,
            ExcusedAbsentPeriods = att.ExcusedAbsentPeriods,
            UnexcusedAbsentPeriods = att.UnexcusedAbsentPeriods,
            TotalAbsentPeriods = att.TotalAbsentPeriods,
            EvaluatedAbsentPeriods = att.EvaluatedAbsentPeriods,
            AttendanceRate = att.AttendanceRate,
            AttendanceEligibilityResult = att.EligibilityResult,
            IsAttendanceEligible = evaluation.IsAttendanceEligible,
            ComponentGradeBp = input.ComponentGradeBp,
            IsComponentGradeConfirmed = input.IsComponentGradeConfirmed,
            IsBpEligible = evaluation.IsBpEligible,
            AdditionalConditionsEvaluatedJson = evaluation.AdditionalConditionsEvaluatedJson,
            AreAdditionalConditionsMet = evaluation.AreAdditionalConditionsMet,
            ReasonCodesJson = evaluation.ReasonCodesJson,
            ReasonDisplaySummary = evaluation.ReasonDisplaySummary,
            ReviewerComparisonNote = string.IsNullOrWhiteSpace(existingReviewerNote) ? null : existingReviewerNote.Trim(),
            AssessedAt = att.AssessedAt
        };
    }

    /// <summary>
    /// Updates ONLY the textual comparison note during Draft/Returned review (FR-ELG-004).
    /// Strictly NEVER bypasses or overrides <see cref="Classification"/> or hard eligibility conditions (FR-EX-016).
    /// </summary>
    public void UpdateReviewerComparisonNote(string? note, EligibilityApprovalStatus parentRecordStatus)
    {
        Guard.Ensure(
            parentRecordStatus is EligibilityApprovalStatus.Draft
                or EligibilityApprovalStatus.Returned
                or EligibilityApprovalStatus.PendingApproval,
            "ASSESSMENT_NOTE_RECORD_LOCKED",
            "Không thể sửa ghi chú đối chiếu khi biên bản đã được Chủ nhiệm lớp phê duyệt chốt.");

        var cleaned = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (cleaned is not null)
        {
            Guard.AgainstExceedingLength(cleaned, 500, "ASSESSMENT_NOTE_TOO_LONG", "Ghi chú đối chiếu không vượt quá 500 ký tự.");
        }

        ReviewerComparisonNote = cleaned;
    }
}

/// <summary>
/// Append-only workflow history trail for ExamEligibilityApprovalRecord ([Academic].[ExamEligibilityWorkflowHistories]) (FR-ELG-011).
/// </summary>
public sealed class ExamEligibilityWorkflowHistory : EntityBase
{
    public Guid ApprovalRecordId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public int VersionNumber { get; private set; }
    public EligibilityWorkflowActionType ActionType { get; private set; }
    public EligibilityApprovalStatus? FromStatus { get; private set; }
    public EligibilityApprovalStatus ToStatus { get; private set; }
    public Guid? ActorUserId { get; private set; }
    public string ActorUserName { get; private set; } = string.Empty;
    public string ActorFullName { get; private set; } = string.Empty;
    public string? ReasonOrNote { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }

    private ExamEligibilityWorkflowHistory()
    {
    }

    public static ExamEligibilityWorkflowHistory Record(
        Guid approvalRecordId,
        Guid courseOfferingId,
        int versionNumber,
        EligibilityWorkflowActionType actionType,
        EligibilityApprovalStatus? fromStatus,
        EligibilityApprovalStatus toStatus,
        Guid? actorUserId,
        string actorUserName,
        string actorFullName,
        string? reasonOrNote,
        DateTimeOffset occurredAt)
    {
        Guard.Ensure(approvalRecordId != Guid.Empty, "ELIGIBILITY_HISTORY_RECORD_REQUIRED", "Thiếu mã biên bản.");
        Guard.Ensure(courseOfferingId != Guid.Empty, "ELIGIBILITY_HISTORY_OFFERING_REQUIRED", "Thiếu mã lớp học phần.");

        return new ExamEligibilityWorkflowHistory
        {
            Id = Guid.NewGuid(),
            ApprovalRecordId = approvalRecordId,
            CourseOfferingId = courseOfferingId,
            VersionNumber = versionNumber,
            ActionType = actionType,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ActorUserId = actorUserId,
            ActorUserName = Guard.AgainstNullOrWhiteSpace(actorUserName, "ELIGIBILITY_HISTORY_ACTOR_REQUIRED", "Thiếu tài khoản người thao tác."),
            ActorFullName = Guard.AgainstNullOrWhiteSpace(actorFullName, "ELIGIBILITY_HISTORY_ACTOR_NAME_REQUIRED", "Thiếu họ tên người thao tác."),
            ReasonOrNote = string.IsNullOrWhiteSpace(reasonOrNote) ? null : reasonOrNote.Trim(),
            OccurredAt = occurredAt
        };
    }
}

/// <summary>
/// Metadata header captured into an immutable <see cref="ApprovalSnapshot"/> upon final Homeroom approval (FR-ELG-005, FR-ELG-008).
/// </summary>
public sealed record ApprovalSnapshotAdministrativeContext(
    string InstitutionName,
    string AcademicYearCode,
    string AcademicYearName,
    string SemesterCode,
    string SemesterName,
    string FacultyCode,
    string FacultyName,
    string SubjectCode,
    string SubjectName,
    string CourseOfferingCode,
    string ClassCode,
    string ClassName,
    ClassType ClassType);

/// <summary>
/// Strictly immutable, write-once frozen snapshot of an approved Exam Eligibility Approval Record
/// ([Academic].[ApprovalSnapshots]) (SRS FR-ELG-008..010, DEC-ADR-016, DEC-ADR-017).
/// Intentionally exposes ZERO mutator or delete methods; modifications after creation are rejected at both Domain and DbContext boundaries.
/// </summary>
public sealed class ApprovalSnapshot : EntityBase
{
    public Guid ApprovalRecordId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid ClassId { get; private set; }
    public int VersionNumber { get; private set; }
    public string DocumentCode { get; private set; } = string.Empty;

    public string InstitutionName { get; private set; } = string.Empty;
    public string AcademicYearCode { get; private set; } = string.Empty;
    public string AcademicYearName { get; private set; } = string.Empty;
    public string SemesterCode { get; private set; } = string.Empty;
    public string SemesterName { get; private set; } = string.Empty;
    public string FacultyCode { get; private set; } = string.Empty;
    public string FacultyName { get; private set; } = string.Empty;
    public string SubjectCode { get; private set; } = string.Empty;
    public string SubjectName { get; private set; } = string.Empty;
    public string CourseOfferingCode { get; private set; } = string.Empty;
    public string ClassCode { get; private set; } = string.Empty;
    public string ClassName { get; private set; } = string.Empty;
    public ClassType ClassType { get; private set; }

    public decimal MaxAllowedAbsenceRate { get; private set; }
    public bool IncludeExcusedAbsencesInLimit { get; private set; }
    public decimal MinRequiredBp { get; private set; }
    public string AdditionalRulesSnapshotJson { get; private set; } = "[]";

    public int TotalStudentsCount { get; private set; }
    public int EligibleCount { get; private set; }
    public int IneligibleCount { get; private set; }
    public int NeedsDataCount { get; private set; }

    public Guid PreparedByUserId { get; private set; }
    public string PreparedByFullName { get; private set; } = string.Empty;
    public DateTimeOffset PreparedAt { get; private set; }

    public Guid ApprovedByUserId { get; private set; }
    public Guid ApprovedByStaffId { get; private set; }
    public string ApprovedByFullName { get; private set; } = string.Empty;
    public Guid HomeroomAssignmentId { get; private set; }
    public string? ApprovalNotes { get; private set; }
    public DateTimeOffset ApprovedAt { get; private set; }

    public string FullDocumentSnapshotJson { get; private set; } = string.Empty;
    public string IntegrityHashSha256 { get; private set; } = string.Empty;

    private ApprovalSnapshot()
    {
    }

    public static (ApprovalSnapshot Snapshot, IReadOnlyList<ApprovalSnapshotStudentItem> Items) FreezeApprovedRecord(
        ExamEligibilityApprovalRecord approvedRecord,
        ApprovalSnapshotAdministrativeContext adminContext,
        IReadOnlyCollection<ExamEligibilityAssessment> assessments,
        string additionalRulesSnapshotJson,
        string fullDocumentSnapshotJson)
    {
        Guard.Ensure(
            approvedRecord is not null && approvedRecord.Status == EligibilityApprovalStatus.Approved,
            "SNAPSHOT_REQUIRES_APPROVED_RECORD",
            "Chỉ được phép đóng băng ApprovalSnapshot từ biên bản đã được Chủ nhiệm lớp phê duyệt chính thức.");

        Guard.Ensure(
            approvedRecord!.NeedsDataCount == 0
            && assessments.All(a => a.Classification != EligibilityClassification.NeedsData),
            "SNAPSHOT_CONTAINS_NEEDS_DATA",
            "Không thể đóng băng ApprovalSnapshot khi vẫn còn học viên ở trạng thái 'Chờ bổ sung dữ liệu'.");

        Guard.Ensure(
            approvedRecord.ApprovedByUserId.HasValue
            && approvedRecord.ApprovedByStaffId.HasValue
            && approvedRecord.VerifiedHomeroomAssignmentId.HasValue
            && approvedRecord.ApprovedAt.HasValue
            && !string.IsNullOrWhiteSpace(approvedRecord.ApprovedByFullName),
            "SNAPSHOT_MISSING_APPROVAL_SIGNATURE",
            "Thiếu chữ ký phê duyệt và tham chiếu phân công Chủ nhiệm lớp hợp lệ để đóng băng ApprovalSnapshot.");

        var approvedByUserId = approvedRecord.ApprovedByUserId!.Value;
        var approvedByStaffId = approvedRecord.ApprovedByStaffId!.Value;
        var verifiedHomeroomAssignmentId = approvedRecord.VerifiedHomeroomAssignmentId!.Value;
        var approvedAt = approvedRecord.ApprovedAt!.Value;
        var approvedByFullName = approvedRecord.ApprovedByFullName!;

        var cleanPayload = Guard.AgainstNullOrWhiteSpace(
            fullDocumentSnapshotJson,
            "SNAPSHOT_PAYLOAD_REQUIRED",
            "Nội dung JSON đóng băng toàn văn biên bản không được để trống.");

        var snapshotId = Guid.NewGuid();
        var snapshot = new ApprovalSnapshot
        {
            Id = snapshotId,
            ApprovalRecordId = approvedRecord.Id,
            CourseOfferingId = approvedRecord.CourseOfferingId,
            ClassId = approvedRecord.ClassId,
            VersionNumber = approvedRecord.VersionNumber,
            DocumentCode = approvedRecord.Code,
            InstitutionName = Guard.AgainstNullOrWhiteSpace(adminContext.InstitutionName, "SNAPSHOT_INSTITUTION_REQUIRED", "Thiếu tên Học viện."),
            AcademicYearCode = adminContext.AcademicYearCode,
            AcademicYearName = adminContext.AcademicYearName,
            SemesterCode = adminContext.SemesterCode,
            SemesterName = adminContext.SemesterName,
            FacultyCode = adminContext.FacultyCode,
            FacultyName = adminContext.FacultyName,
            SubjectCode = adminContext.SubjectCode,
            SubjectName = adminContext.SubjectName,
            CourseOfferingCode = adminContext.CourseOfferingCode,
            ClassCode = adminContext.ClassCode,
            ClassName = adminContext.ClassName,
            ClassType = adminContext.ClassType,
            MaxAllowedAbsenceRate = approvedRecord.MaxAllowedAbsenceRate,
            IncludeExcusedAbsencesInLimit = approvedRecord.IncludeExcusedAbsencesInRate,
            MinRequiredBp = approvedRecord.MinRequiredBp,
            AdditionalRulesSnapshotJson = string.IsNullOrWhiteSpace(additionalRulesSnapshotJson) ? "[]" : additionalRulesSnapshotJson,
            TotalStudentsCount = approvedRecord.TotalStudentsCount,
            EligibleCount = approvedRecord.EligibleCount,
            IneligibleCount = approvedRecord.IneligibleCount,
            NeedsDataCount = 0,
            PreparedByUserId = approvedRecord.PreparedByUserId,
            PreparedByFullName = approvedRecord.PreparedByFullName,
            PreparedAt = approvedRecord.PreparedAt,
            ApprovedByUserId = approvedByUserId,
            ApprovedByStaffId = approvedByStaffId,
            ApprovedByFullName = approvedByFullName,
            HomeroomAssignmentId = verifiedHomeroomAssignmentId,
            ApprovalNotes = approvedRecord.ApprovalNotes,
            ApprovedAt = approvedAt,
            FullDocumentSnapshotJson = cleanPayload,
            IntegrityHashSha256 = ComputeSha256Hex(cleanPayload)
        };

        var items = assessments
            .OrderBy(a => a.RosterOrderNumber)
            .ThenBy(a => a.SnapshotStudentCode)
            .Select(a => ApprovalSnapshotStudentItem.CreateFrozen(snapshotId, a))
            .ToList();

        return (snapshot, items);
    }

    public bool VerifyIntegrity() =>
        !string.IsNullOrWhiteSpace(FullDocumentSnapshotJson)
        && string.Equals(IntegrityHashSha256, ComputeSha256Hex(FullDocumentSnapshotJson), StringComparison.OrdinalIgnoreCase);

    public static string ComputeSha256Hex(string payload)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}

/// <summary>
/// Strictly immutable per-student row belonging to an <see cref="ApprovalSnapshot"/>
/// ([Academic].[ApprovalSnapshotStudentItems]) (SRS FR-ELG-008..010, DEC-ADR-017).
/// Serves as the official, indexed SQL input of Eligible candidates for Slice 5 Examination organization.
/// </summary>
public sealed class ApprovalSnapshotStudentItem : EntityBase
{
    public Guid ApprovalSnapshotId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid StudentId { get; private set; }

    public int RosterOrderNumber { get; private set; }
    public string StudentCode { get; private set; } = string.Empty;
    public string StudentFullName { get; private set; } = string.Empty;
    public Guid SnapshotClassId { get; private set; }
    public string SnapshotClassCode { get; private set; } = string.Empty;

    public EligibilityClassification Classification { get; private set; }
    public StudentStatus StudentStatus { get; private set; }

    public decimal? ComponentGradeBp { get; private set; }
    public bool IsComponentGradeConfirmed { get; private set; }

    public int TotalPlannedPeriods { get; private set; }
    public int ConfirmedSessionsCount { get; private set; }
    public int AttendedPeriods { get; private set; }
    public int ExcusedAbsentPeriods { get; private set; }
    public int UnexcusedAbsentPeriods { get; private set; }
    public int TotalAbsentPeriods { get; private set; }
    public int EvaluatedAbsentPeriods { get; private set; }
    public decimal? AttendanceRate { get; private set; }
    public AttendanceEligibilityOutcome AttendanceEligibilityResult { get; private set; }
    public bool IsAttendanceEligible { get; private set; }

    public DateTimeOffset AssessedAt { get; private set; }
    public string ReasonCodesJson { get; private set; } = "[]";
    public string ReasonSummary { get; private set; } = string.Empty;
    public string? ReviewerComparisonNote { get; private set; }

    private ApprovalSnapshotStudentItem()
    {
    }

    internal static ApprovalSnapshotStudentItem CreateFrozen(
        Guid approvalSnapshotId,
        ExamEligibilityAssessment assessment)
    {
        Guard.Ensure(approvalSnapshotId != Guid.Empty, "SNAPSHOT_ITEM_PARENT_REQUIRED", "Thiếu mã ApprovalSnapshot.");
        Guard.Ensure(
            assessment.Classification != EligibilityClassification.NeedsData,
            "SNAPSHOT_ITEM_NEEDS_DATA_FORBIDDEN",
            "Không thể đóng băng dòng học viên đang ở trạng thái 'Chờ bổ sung dữ liệu'.");

        return new ApprovalSnapshotStudentItem
        {
            Id = Guid.NewGuid(),
            ApprovalSnapshotId = approvalSnapshotId,
            CourseOfferingId = assessment.CourseOfferingId,
            StudentId = assessment.StudentId,
            RosterOrderNumber = assessment.RosterOrderNumber,
            StudentCode = assessment.SnapshotStudentCode,
            StudentFullName = assessment.SnapshotStudentFullName,
            SnapshotClassId = assessment.SnapshotClassId,
            SnapshotClassCode = assessment.SnapshotClassCode,
            Classification = assessment.Classification,
            StudentStatus = assessment.StudentStatusAtEvaluation,
            ComponentGradeBp = assessment.ComponentGradeBp,
            IsComponentGradeConfirmed = assessment.IsComponentGradeConfirmed,
            TotalPlannedPeriods = assessment.TotalPlannedPeriods,
            ConfirmedSessionsCount = assessment.ConfirmedJournalSessionsCount,
            AttendedPeriods = assessment.AttendedPeriods,
            ExcusedAbsentPeriods = assessment.ExcusedAbsentPeriods,
            UnexcusedAbsentPeriods = assessment.UnexcusedAbsentPeriods,
            TotalAbsentPeriods = assessment.TotalAbsentPeriods,
            EvaluatedAbsentPeriods = assessment.EvaluatedAbsentPeriods,
            AttendanceRate = assessment.AttendanceRate,
            AttendanceEligibilityResult = assessment.AttendanceEligibilityResult,
            IsAttendanceEligible = assessment.IsAttendanceEligible == true,
            AssessedAt = assessment.AssessedAt,
            ReasonCodesJson = assessment.ReasonCodesJson,
            ReasonSummary = assessment.ReasonDisplaySummary,
            ReviewerComparisonNote = assessment.ReviewerComparisonNote
        };
    }
}
