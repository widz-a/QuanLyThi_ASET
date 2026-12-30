using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Grade;

/// <summary>
/// Aggregate Root representing a Course Offering's Grade Sheet ([Grade].[GradeSheets])
/// (SRS FR-GR-001..012, FR-GR-022, DEC-ADR-019, DEC-ADR-020).
/// Slice 4 populates and governs the Component Grade lifecycle (KTTX, TH, GHP -> Rounded BP) and Faculty confirmation.
/// </summary>
public sealed class GradeSheet : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string Code { get; private set; } = string.Empty;
    public Guid CourseOfferingId { get; private set; }
    public Guid AcademicYearId { get; private set; }
    public Guid SemesterId { get; private set; }
    public Guid SubjectId { get; private set; }
    public Guid FacultyId { get; private set; }
    public Guid ClassId { get; private set; }
    public bool HasPractice { get; private set; }

    public ComponentGradeSheetStatus ComponentStatus { get; private set; } = ComponentGradeSheetStatus.Draft;
    public int ConfirmationVersion { get; private set; }
    public Guid? ActiveCorrectionRequestId { get; private set; }

    public int TotalStudentsCount { get; private set; }
    public int CompletedBpCount { get; private set; }
    public int EligibleBpCount { get; private set; }
    public int IneligibleBpCount { get; private set; }

    public DateTimeOffset? EntryDeadlineAt { get; private set; }

    public DateTimeOffset? LastSubmittedAt { get; private set; }
    public Guid? LastSubmittedByUserId { get; private set; }
    public string? LastSubmittedByFullName { get; private set; }
    public string? SubmissionNote { get; private set; }

    public DateTimeOffset? LastReturnedAt { get; private set; }
    public Guid? LastReturnedByUserId { get; private set; }
    public string? LastReturnedByFullName { get; private set; }
    public string? ReturnReason { get; private set; }

    public DateTimeOffset? FacultyConfirmedAt { get; private set; }
    public Guid? FacultyConfirmedByUserId { get; private set; }
    public string? FacultyConfirmedByFullName { get; private set; }
    public string? FacultyConfirmationNote { get; private set; }

    // Forward-compatible lock/publish flags for Slice 7 (FR-GR-019..020)
    public bool IsFinalSheetLockedAndPublished { get; private set; }
    public DateTimeOffset? LockedAndPublishedAt { get; private set; }
    public Guid? LockedAndPublishedByUserId { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public bool IsEditableByLecturer =>
        !IsFinalSheetLockedAndPublished
        && ComponentStatus is ComponentGradeSheetStatus.Draft
            or ComponentGradeSheetStatus.FacultyReturned
            or ComponentGradeSheetStatus.PartiallyReopenedForCorrection;

    private GradeSheet()
    {
    }

    public static string BuildSheetCode(string courseOfferingCode)
    {
        var clean = Guard.AgainstNullOrWhiteSpace(
            courseOfferingCode,
            "GRADE_SHEET_OFFERING_CODE_REQUIRED",
            "Mã lớp học phần không được để trống.").ToUpperInvariant();

        var raw = $"BDTP-{clean}";
        return raw.Length <= 100 ? raw : raw[..100];
    }

    public static GradeSheet Create(
        string courseOfferingCode,
        Guid courseOfferingId,
        Guid academicYearId,
        Guid semesterId,
        Guid subjectId,
        Guid facultyId,
        Guid classId,
        bool hasPractice,
        DateTimeOffset now,
        string? actorUserName,
        Guid? explicitId = null)
    {
        Guard.Ensure(courseOfferingId != Guid.Empty, "GRADE_SHEET_OFFERING_REQUIRED", "Mã lớp học phần không hợp lệ.");
        Guard.Ensure(academicYearId != Guid.Empty, "GRADE_SHEET_YEAR_REQUIRED", "Mã năm học không hợp lệ.");
        Guard.Ensure(semesterId != Guid.Empty, "GRADE_SHEET_SEMESTER_REQUIRED", "Mã học kỳ không hợp lệ.");
        Guard.Ensure(subjectId != Guid.Empty, "GRADE_SHEET_SUBJECT_REQUIRED", "Mã môn học không hợp lệ.");
        Guard.Ensure(facultyId != Guid.Empty, "GRADE_SHEET_FACULTY_REQUIRED", "Mã khoa chuyên môn không hợp lệ.");
        Guard.Ensure(classId != Guid.Empty, "GRADE_SHEET_CLASS_REQUIRED", "Mã lớp không hợp lệ.");

        var sheet = new GradeSheet
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            Code = BuildSheetCode(courseOfferingCode),
            CourseOfferingId = courseOfferingId,
            AcademicYearId = academicYearId,
            SemesterId = semesterId,
            SubjectId = subjectId,
            FacultyId = facultyId,
            ClassId = classId,
            HasPractice = hasPractice,
            ComponentStatus = ComponentGradeSheetStatus.Draft,
            ConfirmationVersion = 0
        };

        sheet.MarkCreated(now, actorUserName);
        return sheet;
    }

    public void RecalculateSummaryCounts(IReadOnlyCollection<GradeEntry> entries, DateTimeOffset now, string? actorUserName)
    {
        var activeEntries = entries.Where(e => e.IsActiveInRoster).ToList();
        TotalStudentsCount = activeEntries.Count;
        CompletedBpCount = activeEntries.Count(e => e.RoundedBp.HasValue);
        EligibleBpCount = activeEntries.Count(e => e.IsBpEligible == true);
        IneligibleBpCount = activeEntries.Count(e => e.IsBpEligible == false);
        MarkUpdated(now, actorUserName);
    }

    public void SubmitToFaculty(
        IReadOnlyCollection<GradeEntry> entries,
        GradeCorrectionRequest? activeCorrectionRequest,
        Guid actorUserId,
        string actorUserName,
        string actorFullName,
        string? submissionNote,
        DateTimeOffset now)
    {
        Guard.Ensure(
            !IsFinalSheetLockedAndPublished,
            "GRADE_SHEET_FINAL_LOCKED",
            "Bảng điểm đã được khóa và công bố chính thức, không thể gửi lại điểm thành phần.");

        Guard.Ensure(
            ComponentStatus is ComponentGradeSheetStatus.Draft
                or ComponentGradeSheetStatus.FacultyReturned
                or ComponentGradeSheetStatus.PartiallyReopenedForCorrection,
            "GRADE_SHEET_INVALID_SUBMIT_STATE",
            $"Chỉ có thể gửi Khoa xác nhận khi bảng điểm đang ở Bản nháp, Khoa trả lại hoặc Đang mở sửa điểm (hiện tại: '{ComponentStatus.ToVietnamese()}').");

        var activeEntries = entries.Where(e => e.IsActiveInRoster).ToList();
        Guard.Ensure(
            activeEntries.Count > 0,
            "GRADE_SHEET_EMPTY_ROSTER",
            "Lớp học phần chưa có học viên đang theo học trong danh sách để gửi bảng điểm.");

        var incompleteEntries = activeEntries.Where(e => !e.HasAllRequiredComponentScores(HasPractice) || !e.RoundedBp.HasValue).ToList();
        Guard.Ensure(
            incompleteEntries.Count == 0,
            "GRADE_SHEET_INCOMPLETE_SCORES",
            $"Còn {incompleteEntries.Count}/{activeEntries.Count} học viên chưa nhập đủ các cột điểm thành phần bắt buộc ({(HasPractice ? "KTTX, TH, GHP" : "KTTX, GHP")}). Hệ thống không tự gán điểm 0 cho ô trống; vui lòng nhập đủ trước khi gửi Khoa xác nhận.");

        if (ComponentStatus == ComponentGradeSheetStatus.PartiallyReopenedForCorrection && activeCorrectionRequest is not null)
        {
            activeCorrectionRequest.MarkResubmittedToFaculty(actorUserId, actorFullName, submissionNote, now, actorUserName);
        }

        RecalculateSummaryCounts(activeEntries, now, actorUserName);

        ComponentStatus = ComponentGradeSheetStatus.SubmittedToFaculty;
        LastSubmittedAt = now;
        LastSubmittedByUserId = actorUserId;
        LastSubmittedByFullName = Guard.AgainstNullOrWhiteSpace(actorFullName, "GRADE_SHEET_ACTOR_REQUIRED", "Thiếu họ tên giảng viên gửi bảng điểm.");
        SubmissionNote = string.IsNullOrWhiteSpace(submissionNote) ? null : Guard.AgainstExceedingLength(submissionNote.Trim(), 500, "GRADE_NOTE_TOO_LONG", "Ghi chú gửi duyệt không vượt quá 500 ký tự.");
        MarkUpdated(now, actorUserName);
    }

    public void ReturnByFaculty(
        IReadOnlyCollection<GradeEntry> entries,
        GradeCorrectionRequest? activeCorrectionRequest,
        Guid actorUserId,
        string actorUserName,
        string actorFullName,
        string returnReason,
        DateTimeOffset now)
    {
        Guard.Ensure(
            ComponentStatus == ComponentGradeSheetStatus.SubmittedToFaculty,
            "GRADE_SHEET_INVALID_RETURN_STATE",
            $"Chỉ có thể trả lại bảng điểm đang ở trạng thái Chờ Khoa xác nhận (hiện tại: '{ComponentStatus.ToVietnamese()}').");

        var cleanReason = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(
                returnReason,
                "GRADE_SHEET_RETURN_REASON_REQUIRED",
                "Bắt buộc nhập lý do khi Khoa trả lại bảng điểm thành phần cho Giảng viên chỉnh sửa."),
            500,
            "GRADE_SHEET_RETURN_REASON_TOO_LONG",
            "Lý do trả lại không vượt quá 500 ký tự.");

        LastReturnedAt = now;
        LastReturnedByUserId = actorUserId;
        LastReturnedByFullName = Guard.AgainstNullOrWhiteSpace(actorFullName, "GRADE_SHEET_ACTOR_REQUIRED", "Thiếu họ tên cán bộ Khoa trả lại.");
        ReturnReason = cleanReason;

        // DEC-ADR-020 #1: If returning a post-confirmation correction resubmission, keep ONLY the correction request's student rows unlocked!
        if (ActiveCorrectionRequestId.HasValue && activeCorrectionRequest is not null)
        {
            var requestedIds = entries.Where(e => e.ActiveCorrectionRequestId == activeCorrectionRequest.Id).ToList();
            foreach (var entry in requestedIds)
            {
                entry.UnlockForApprovedCorrection(activeCorrectionRequest.Id, now, actorUserName);
            }

            activeCorrectionRequest.ReturnToLecturerForFurtherEdit(actorUserId, actorFullName, cleanReason, now, actorUserName);
            ComponentStatus = ComponentGradeSheetStatus.PartiallyReopenedForCorrection;
        }
        else
        {
            ComponentStatus = ComponentGradeSheetStatus.FacultyReturned;
        }

        MarkUpdated(now, actorUserName);
    }

    public void ConfirmByFaculty(
        IReadOnlyCollection<GradeEntry> entries,
        GradeCorrectionRequest? activeCorrectionRequest,
        Guid actorUserId,
        string actorUserName,
        string actorFullName,
        string? confirmationNote,
        DateTimeOffset now)
    {
        Guard.Ensure(
            ComponentStatus == ComponentGradeSheetStatus.SubmittedToFaculty,
            "GRADE_SHEET_INVALID_CONFIRM_STATE",
            $"Bảng điểm phải ở trạng thái Chờ Khoa xác nhận trước khi Khoa phê duyệt xác nhận (hiện tại: '{ComponentStatus.ToVietnamese()}').");

        var activeEntries = entries.Where(e => e.IsActiveInRoster).ToList();
        Guard.Ensure(
            activeEntries.Count > 0 && activeEntries.All(e => e.HasAllRequiredComponentScores(HasPractice) && e.RoundedBp.HasValue),
            "GRADE_SHEET_INCOMPLETE_FOR_CONFIRM",
            "Không thể xác nhận bảng điểm thành phần khi vẫn còn học viên thiếu điểm bắt buộc.");

        foreach (var entry in activeEntries)
        {
            entry.MarkFacultyConfirmed(now, actorUserName);
        }

        if (ActiveCorrectionRequestId.HasValue && activeCorrectionRequest is not null)
        {
            activeCorrectionRequest.MarkCompleted(actorUserId, actorFullName, confirmationNote, now, actorUserName);
        }

        ActiveCorrectionRequestId = null;
        ConfirmationVersion++;
        ComponentStatus = ComponentGradeSheetStatus.FacultyConfirmed;
        FacultyConfirmedAt = now;
        FacultyConfirmedByUserId = actorUserId;
        FacultyConfirmedByFullName = Guard.AgainstNullOrWhiteSpace(actorFullName, "GRADE_SHEET_ACTOR_REQUIRED", "Thiếu họ tên cán bộ Khoa xác nhận.");
        FacultyConfirmationNote = string.IsNullOrWhiteSpace(confirmationNote)
            ? null
            : Guard.AgainstExceedingLength(confirmationNote.Trim(), 500, "GRADE_NOTE_TOO_LONG", "Ý kiến xác nhận của Khoa không vượt quá 500 ký tự.");

        RecalculateSummaryCounts(activeEntries, now, actorUserName);
    }

    /// <summary>
    /// Selective reopening by QLĐT after Faculty approves a Lecturer's GradeCorrectionRequest (FR-GR-005, DEC-ADR-020 #1):
    /// Unlocks ONLY the specific student entries included in the approved correction request, preserving Faculty confirmation on all other students!
    /// </summary>
    public void ReopenSelectedEntriesForCorrection(
        IReadOnlyCollection<GradeEntry> targetEntriesToUnlock,
        Guid correctionRequestId,
        string actorUserName,
        DateTimeOffset now)
    {
        Guard.Ensure(
            !IsFinalSheetLockedAndPublished,
            "GRADE_SHEET_FINAL_LOCKED",
            "Bảng điểm học phần đã khóa và công bố chính thức; cần mở khóa bảng điểm công bố trước.");

        Guard.Ensure(
            ComponentStatus == ComponentGradeSheetStatus.FacultyConfirmed,
            "GRADE_SHEET_REOPEN_REQUIRES_CONFIRMED",
            $"Chỉ áp dụng mở khóa sửa điểm theo phiếu khi bảng điểm thành phần đang ở trạng thái Khoa đã xác nhận (hiện tại: '{ComponentStatus.ToVietnamese()}').");

        Guard.Ensure(
            correctionRequestId != Guid.Empty && targetEntriesToUnlock is { Count: > 0 },
            "GRADE_SHEET_REOPEN_TARGETS_REQUIRED",
            "Bắt buộc xác định danh sách học viên nằm trong phiếu yêu cầu sửa điểm để mở khóa.");

        foreach (var entry in targetEntriesToUnlock)
        {
            Guard.Ensure(
                entry.GradeSheetId == Id,
                "GRADE_ENTRY_SHEET_MISMATCH",
                "Dòng điểm học viên không thuộc bảng điểm đang mở khóa.");

            entry.UnlockForApprovedCorrection(correctionRequestId, now, actorUserName);
        }

        ActiveCorrectionRequestId = correctionRequestId;
        ComponentStatus = ComponentGradeSheetStatus.PartiallyReopenedForCorrection;
        MarkUpdated(now, actorUserName);
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
        Guard.Ensure(
            ConfirmationVersion == 0 && ComponentStatus == ComponentGradeSheetStatus.Draft,
            "GRADE_SHEET_CONFIRMED_CANNOT_DELETE",
            "Bảng điểm đã phát sinh xác nhận học thuật không được phép xóa (SRS Mục 4 #10).");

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
}

/// <summary>
/// Per-student component grade row belonging to a <see cref="GradeSheet"/> ([Grade].[GradeEntries])
/// (SRS FR-GR-001..012, FR-GR-022, DEC-ADR-019, DEC-ADR-020).
/// </summary>
public sealed class GradeEntry : AuditableEntity, IConcurrencyTracked
{
    public Guid GradeSheetId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid StudentId { get; private set; }

    public int RosterOrderNumber { get; private set; }
    public string SnapshotStudentCode { get; private set; } = string.Empty;
    public string SnapshotStudentFullName { get; private set; } = string.Empty;
    public Guid SnapshotClassId { get; private set; }
    public string SnapshotClassCode { get; private set; } = string.Empty;
    public bool IsActiveInRoster { get; private set; } = true;

    public decimal? RegularScore { get; private set; }
    public decimal? PracticeScore { get; private set; }
    public decimal? MidtermScore { get; private set; }
    public decimal? RoundedBp { get; private set; }
    public bool? IsBpEligible { get; private set; }
    public string? EntryNote { get; private set; }

    public bool IsFacultyConfirmed { get; private set; }
    public DateTimeOffset? FacultyConfirmedAt { get; private set; }

    public bool IsUnlockedForCorrection { get; private set; }
    public Guid? ActiveCorrectionRequestId { get; private set; }

    public Guid? LastEnteredByUserId { get; private set; }
    public string? LastEnteredByFullName { get; private set; }
    public DateTimeOffset? LastEnteredAt { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    private GradeEntry()
    {
    }

    public static GradeEntry CreateForRosterStudent(
        Guid gradeSheetId,
        Guid courseOfferingId,
        Guid studentId,
        int rosterOrderNumber,
        string snapshotStudentCode,
        string snapshotStudentFullName,
        Guid snapshotClassId,
        string snapshotClassCode,
        bool isActiveInRoster,
        DateTimeOffset now,
        string? actorUserName)
    {
        Guard.Ensure(gradeSheetId != Guid.Empty, "GRADE_ENTRY_SHEET_REQUIRED", "Thiếu mã bảng điểm.");
        Guard.Ensure(courseOfferingId != Guid.Empty, "GRADE_ENTRY_OFFERING_REQUIRED", "Thiếu mã lớp học phần.");
        Guard.Ensure(studentId != Guid.Empty, "GRADE_ENTRY_STUDENT_REQUIRED", "Thiếu mã học viên.");

        var entry = new GradeEntry
        {
            Id = Guid.NewGuid(),
            GradeSheetId = gradeSheetId,
            CourseOfferingId = courseOfferingId,
            StudentId = studentId,
            RosterOrderNumber = rosterOrderNumber,
            SnapshotStudentCode = Guard.AgainstNullOrWhiteSpace(snapshotStudentCode, "GRADE_ENTRY_CODE_REQUIRED", "Thiếu mã học viên."),
            SnapshotStudentFullName = Guard.AgainstNullOrWhiteSpace(snapshotStudentFullName, "GRADE_ENTRY_NAME_REQUIRED", "Thiếu họ tên học viên."),
            SnapshotClassId = snapshotClassId,
            SnapshotClassCode = Guard.AgainstNullOrWhiteSpace(snapshotClassCode, "GRADE_ENTRY_CLASS_REQUIRED", "Thiếu mã lớp."),
            IsActiveInRoster = isActiveInRoster
        };

        entry.MarkCreated(now, actorUserName);
        return entry;
    }

    public void SyncRosterMetadata(
        int rosterOrderNumber,
        string snapshotStudentCode,
        string snapshotStudentFullName,
        Guid snapshotClassId,
        string snapshotClassCode,
        bool isActiveInRoster,
        DateTimeOffset now,
        string? actorUserName)
    {
        RosterOrderNumber = rosterOrderNumber;
        SnapshotStudentCode = snapshotStudentCode;
        SnapshotStudentFullName = snapshotStudentFullName;
        SnapshotClassId = snapshotClassId;
        SnapshotClassCode = snapshotClassCode;
        IsActiveInRoster = isActiveInRoster;
        MarkUpdated(now, actorUserName);
    }

    public bool HasAllRequiredComponentScores(bool hasPractice) =>
        RegularScore.HasValue
        && MidtermScore.HasValue
        && (!hasPractice || PracticeScore.HasValue);

    public bool CanLecturerEditRow(ComponentGradeSheetStatus sheetStatus, bool isFinalLocked)
    {
        if (isFinalLocked || !IsActiveInRoster)
        {
            return false;
        }

        return sheetStatus switch
        {
            ComponentGradeSheetStatus.Draft or ComponentGradeSheetStatus.FacultyReturned => true,
            ComponentGradeSheetStatus.PartiallyReopenedForCorrection => IsUnlockedForCorrection,
            _ => false
        };
    }

    /// <summary>
    /// Validates 0.5-step component scores (DEC-ADR-019 #2 - 1B), updates KTTX/TH/GHP, recalculates rounded BP,
    /// and emits immutable <see cref="GradeChangeHistory"/> records for every changed value (FR-GR-006).
    /// </summary>
    public IReadOnlyList<GradeChangeHistory> ApplyComponentScores(
        ComponentGradeSheetStatus parentSheetStatus,
        bool isParentFinalLocked,
        bool hasPractice,
        decimal? regularScore,
        decimal? practiceScore,
        decimal? midtermScore,
        string? entryNote,
        Guid actorUserId,
        string actorUserName,
        string actorFullName,
        string? changeReason,
        DateTimeOffset now)
    {
        Guard.Ensure(
            !isParentFinalLocked,
            "GRADE_SHEET_FINAL_LOCKED",
            "Bảng điểm đã khóa và công bố chính thức, không được sửa điểm.");

        Guard.Ensure(
            IsActiveInRoster,
            "GRADE_ENTRY_INACTIVE_ROSTER",
            $"Học viên '{SnapshotStudentCode}' không còn trong danh sách đang học của lớp học phần.");

        if (parentSheetStatus == ComponentGradeSheetStatus.PartiallyReopenedForCorrection)
        {
            Guard.Ensure(
                IsUnlockedForCorrection,
                "GRADE_ENTRY_LOCKED_NOT_IN_CORRECTION_REQUEST",
                $"Học viên '{SnapshotStudentCode} – {SnapshotStudentFullName}' không nằm trong phiếu yêu cầu sửa điểm được Phòng QLĐT mở khóa; điểm đã xác nhận của học viên này được giữ nguyên (DEC-ADR-020).");
        }
        else
        {
            Guard.Ensure(
                parentSheetStatus is ComponentGradeSheetStatus.Draft or ComponentGradeSheetStatus.FacultyReturned,
                "GRADE_SHEET_LOCKED_FOR_EDIT",
                $"Bảng điểm đang ở trạng thái '{parentSheetStatus.ToVietnamese()}', không được phép chỉnh sửa trực tiếp (FR-GR-005).");
        }

        var normalizedKttx = regularScore.HasValue
            ? GradeCalculator.ValidateHalfStepScore(regularScore.Value, $"Điểm KTTX của HV {SnapshotStudentCode}")
            : (decimal?)null;

        decimal? normalizedTh = null;
        if (practiceScore.HasValue)
        {
            Guard.Ensure(
                hasPractice,
                "GRADE_PRACTICE_NOT_APPLICABLE",
                "Học phần không có Thực hành (TH) nên không được nhập cột điểm Thực hành.");

            normalizedTh = GradeCalculator.ValidateHalfStepScore(practiceScore.Value, $"Điểm TH của HV {SnapshotStudentCode}");
        }

        var normalizedGhp = midtermScore.HasValue
            ? GradeCalculator.ValidateHalfStepScore(midtermScore.Value, $"Điểm GHP của HV {SnapshotStudentCode}")
            : (decimal?)null;

        var computedBp = GradeCalculator.TryCalculateComponentAverage(
            normalizedKttx,
            normalizedTh,
            normalizedGhp,
            hasPractice);

        var cleanedNote = string.IsNullOrWhiteSpace(entryNote)
            ? null
            : Guard.AgainstExceedingLength(entryNote.Trim(), 300, "GRADE_ENTRY_NOTE_TOO_LONG", "Ghi chú dòng điểm không vượt quá 300 ký tự.");

        var histories = new List<GradeChangeHistory>(4);
        var effectiveReason = string.IsNullOrWhiteSpace(changeReason)
            ? (IsUnlockedForCorrection ? "Chỉnh sửa điểm thành phần theo phiếu yêu cầu sửa điểm đã được mở khóa" : null)
            : changeReason.Trim();

        RecordDiffIfChanged(histories, GradeChangeComponentType.RegularKttx, RegularScore, normalizedKttx, actorUserId, actorUserName, actorFullName, effectiveReason, now);
        RecordDiffIfChanged(histories, GradeChangeComponentType.PracticeTh, PracticeScore, normalizedTh, actorUserId, actorUserName, actorFullName, effectiveReason, now);
        RecordDiffIfChanged(histories, GradeChangeComponentType.MidtermGhp, MidtermScore, normalizedGhp, actorUserId, actorUserName, actorFullName, effectiveReason, now);
        RecordDiffIfChanged(histories, GradeChangeComponentType.ComponentAverageBp, RoundedBp, computedBp, actorUserId, actorUserName, actorFullName, effectiveReason, now);

        bool anyScoreOrNoteChanged = histories.Count > 0 || !string.Equals(EntryNote, cleanedNote, StringComparison.Ordinal);
        if (!anyScoreOrNoteChanged)
        {
            return histories;
        }

        RegularScore = normalizedKttx;
        PracticeScore = normalizedTh;
        MidtermScore = normalizedGhp;
        RoundedBp = computedBp;
        IsBpEligible = computedBp.HasValue ? GradeCalculator.IsEligibleForFinalExam(computedBp.Value) : null;
        EntryNote = cleanedNote;

        IsFacultyConfirmed = false;
        LastEnteredByUserId = actorUserId;
        LastEnteredByFullName = Guard.AgainstNullOrWhiteSpace(actorFullName, "GRADE_ACTOR_NAME_REQUIRED", "Thiếu họ tên giảng viên nhập điểm.");
        LastEnteredAt = now;
        MarkUpdated(now, actorUserName);

        return histories;
    }

    internal void MarkFacultyConfirmed(DateTimeOffset confirmedAt, string? actorUserName)
    {
        IsFacultyConfirmed = true;
        FacultyConfirmedAt = confirmedAt;
        IsUnlockedForCorrection = false;
        ActiveCorrectionRequestId = null;
        MarkUpdated(confirmedAt, actorUserName);
    }

    internal void UnlockForApprovedCorrection(Guid correctionRequestId, DateTimeOffset now, string? actorUserName)
    {
        Guard.Ensure(correctionRequestId != Guid.Empty, "CORRECTION_ID_REQUIRED", "Thiếu mã phiếu yêu cầu sửa điểm.");
        IsUnlockedForCorrection = true;
        ActiveCorrectionRequestId = correctionRequestId;
        IsFacultyConfirmed = false;
        MarkUpdated(now, actorUserName);
    }

    private void RecordDiffIfChanged(
        List<GradeChangeHistory> target,
        GradeChangeComponentType componentType,
        decimal? oldVal,
        decimal? newVal,
        Guid actorUserId,
        string actorUserName,
        string actorFullName,
        string? reason,
        DateTimeOffset now)
    {
        if (oldVal == newVal)
        {
            return;
        }

        target.Add(GradeChangeHistory.Record(
            gradeSheetId: GradeSheetId,
            gradeEntryId: Id,
            courseOfferingId: CourseOfferingId,
            studentId: StudentId,
            snapshotStudentCode: SnapshotStudentCode,
            snapshotStudentFullName: SnapshotStudentFullName,
            componentType: componentType,
            oldScore: oldVal,
            newScore: newVal,
            gradeCorrectionRequestId: ActiveCorrectionRequestId,
            changedByUserId: actorUserId,
            changedByUserName: actorUserName,
            changedByFullName: actorFullName,
            reason: reason,
            changedAt: now));
    }
}

/// <summary>
/// Strictly append-only, immutable audit record for every component or final score change ([Grade].[GradeChangeHistories]) (SRS FR-GR-006).
/// </summary>
public sealed class GradeChangeHistory : EntityBase
{
    public Guid GradeSheetId { get; private set; }
    public Guid GradeEntryId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid StudentId { get; private set; }
    public string SnapshotStudentCode { get; private set; } = string.Empty;
    public string SnapshotStudentFullName { get; private set; } = string.Empty;

    public GradeChangeComponentType ComponentType { get; private set; }
    public decimal? OldScore { get; private set; }
    public decimal? NewScore { get; private set; }
    public Guid? GradeCorrectionRequestId { get; private set; }

    public Guid ChangedByUserId { get; private set; }
    public string ChangedByUserName { get; private set; } = string.Empty;
    public string ChangedByFullName { get; private set; } = string.Empty;
    public string? Reason { get; private set; }
    public DateTimeOffset ChangedAt { get; private set; }

    private GradeChangeHistory()
    {
    }

    public static GradeChangeHistory Record(
        Guid gradeSheetId,
        Guid gradeEntryId,
        Guid courseOfferingId,
        Guid studentId,
        string snapshotStudentCode,
        string snapshotStudentFullName,
        GradeChangeComponentType componentType,
        decimal? oldScore,
        decimal? newScore,
        Guid? gradeCorrectionRequestId,
        Guid changedByUserId,
        string changedByUserName,
        string changedByFullName,
        string? reason,
        DateTimeOffset changedAt)
    {
        Guard.Ensure(gradeSheetId != Guid.Empty, "GRADE_HISTORY_SHEET_REQUIRED", "Thiếu mã bảng điểm.");
        Guard.Ensure(gradeEntryId != Guid.Empty, "GRADE_HISTORY_ENTRY_REQUIRED", "Thiếu mã dòng điểm.");
        Guard.Ensure(changedByUserId != Guid.Empty, "GRADE_HISTORY_ACTOR_REQUIRED", "Thiếu định danh người thay đổi điểm.");

        return new GradeChangeHistory
        {
            Id = Guid.NewGuid(),
            GradeSheetId = gradeSheetId,
            GradeEntryId = gradeEntryId,
            CourseOfferingId = courseOfferingId,
            StudentId = studentId,
            SnapshotStudentCode = Guard.AgainstNullOrWhiteSpace(snapshotStudentCode, "GRADE_HISTORY_CODE_REQUIRED", "Thiếu mã học viên."),
            SnapshotStudentFullName = Guard.AgainstNullOrWhiteSpace(snapshotStudentFullName, "GRADE_HISTORY_NAME_REQUIRED", "Thiếu họ tên học viên."),
            ComponentType = componentType,
            OldScore = oldScore,
            NewScore = newScore,
            GradeCorrectionRequestId = gradeCorrectionRequestId,
            ChangedByUserId = changedByUserId,
            ChangedByUserName = Guard.AgainstNullOrWhiteSpace(changedByUserName, "GRADE_HISTORY_USERNAME_REQUIRED", "Thiếu tài khoản người thao tác."),
            ChangedByFullName = Guard.AgainstNullOrWhiteSpace(changedByFullName, "GRADE_HISTORY_FULLNAME_REQUIRED", "Thiếu họ tên người thao tác."),
            Reason = string.IsNullOrWhiteSpace(reason)
                ? null
                : Guard.AgainstExceedingLength(reason.Trim(), 500, "GRADE_HISTORY_REASON_TOO_LONG", "Lý do thay đổi điểm không vượt quá 500 ký tự."),
            ChangedAt = changedAt
        };
    }
}

/// <summary>
/// Controlled post-confirmation component grade correction request ([Grade].[GradeCorrectionRequests])
/// (SRS FR-GR-005, DEC-ADR-019 #3, DEC-ADR-020 #1):
/// Lecturer requests with reason -> Faculty approves/rejects -> QLĐT selectively unlocks ONLY the requested students -> Lecturer edits -> Faculty re-confirms.
/// </summary>
public sealed class GradeCorrectionRequest : AuditableEntity, IConcurrencyTracked
{
    public string Code { get; private set; } = string.Empty;
    public Guid GradeSheetId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid FacultyId { get; private set; }
    public GradeCorrectionRequestStatus Status { get; private set; } = GradeCorrectionRequestStatus.PendingFacultyReview;

    public Guid RequestedByUserId { get; private set; }
    public Guid RequestedByLecturerId { get; private set; }
    public string RequestedByFullName { get; private set; } = string.Empty;
    public string RequestReason { get; private set; } = string.Empty;
    public DateTimeOffset RequestedAt { get; private set; }

    public Guid? FacultyReviewedByUserId { get; private set; }
    public string? FacultyReviewedByFullName { get; private set; }
    public string? FacultyReviewNote { get; private set; }
    public DateTimeOffset? FacultyReviewedAt { get; private set; }

    public Guid? QldtProcessedByUserId { get; private set; }
    public string? QldtProcessedByFullName { get; private set; }
    public string? QldtDecisionNote { get; private set; }
    public DateTimeOffset? QldtProcessedAt { get; private set; }

    public Guid? ResubmittedByUserId { get; private set; }
    public string? ResubmittedByFullName { get; private set; }
    public string? ResubmissionNote { get; private set; }
    public DateTimeOffset? ResubmittedAt { get; private set; }

    public Guid? CompletedByUserId { get; private set; }
    public string? CompletedByFullName { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public bool IsOpenActiveRequest =>
        Status is GradeCorrectionRequestStatus.PendingFacultyReview
            or GradeCorrectionRequestStatus.PendingQldtReopen
            or GradeCorrectionRequestStatus.ReopenedForLecturerEdit
            or GradeCorrectionRequestStatus.ResubmittedToFaculty;

    private GradeCorrectionRequest()
    {
    }

    public static string BuildRequestCode(string courseOfferingCode, int sequenceNumber)
    {
        var clean = Guard.AgainstNullOrWhiteSpace(courseOfferingCode, "CORRECTION_OFFERING_CODE_REQUIRED", "Thiếu mã lớp học phần.").ToUpperInvariant();
        var raw = $"YCSD-{clean}-{sequenceNumber:D2}";
        return raw.Length <= 100 ? raw : raw[..100];
    }

    public static (GradeCorrectionRequest Request, IReadOnlyList<GradeCorrectionRequestItem> Items) Create(
        GradeSheet confirmedSheet,
        string courseOfferingCode,
        int sequenceNumber,
        Guid requestedByUserId,
        Guid requestedByLecturerId,
        string actorUserName,
        string requestedByFullName,
        string requestReason,
        IReadOnlyCollection<(GradeEntry Entry, decimal? ProposedKttx, decimal? ProposedTh, decimal? ProposedGhp, string? ItemReason)> requestedItems,
        DateTimeOffset now)
    {
        Guard.Ensure(
            confirmedSheet is not null && confirmedSheet.ComponentStatus == ComponentGradeSheetStatus.FacultyConfirmed,
            "CORRECTION_REQUIRES_CONFIRMED_SHEET",
            "Chỉ gửi phiếu yêu cầu sửa điểm khi bảng điểm thành phần đã được Khoa xác nhận. Nếu bảng điểm đang mở, giảng viên có thể sửa trực tiếp.");

        Guard.Ensure(
            !confirmedSheet!.IsFinalSheetLockedAndPublished,
            "CORRECTION_FINAL_SHEET_LOCKED",
            "Bảng điểm học phần đã khóa và công bố chính thức.");

        Guard.Ensure(
            requestedByUserId != Guid.Empty && requestedByLecturerId != Guid.Empty,
            "CORRECTION_LECTURER_REQUIRED",
            "Thiếu thông tin giảng viên gửi phiếu yêu cầu sửa điểm.");

        var cleanReason = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(
                requestReason,
                "CORRECTION_REASON_REQUIRED",
                "Bắt buộc nhập lý do yêu cầu sửa điểm thành phần sau khi Khoa đã xác nhận (FR-GR-005)."),
            500,
            "CORRECTION_REASON_TOO_LONG",
            "Lý do yêu cầu sửa điểm không vượt quá 500 ký tự.");

        Guard.Ensure(
            requestedItems is { Count: > 0 },
            "CORRECTION_ITEMS_REQUIRED",
            "Phiếu yêu cầu sửa điểm phải chọn ít nhất 1 học viên cần điều chỉnh điểm.");

        var requestId = Guid.NewGuid();
        var seenEntryIds = new HashSet<Guid>();
        var items = new List<GradeCorrectionRequestItem>(requestedItems.Count);

        foreach (var spec in requestedItems)
        {
            Guard.Ensure(
                spec.Entry.GradeSheetId == confirmedSheet.Id && spec.Entry.IsActiveInRoster,
                "CORRECTION_ENTRY_INVALID",
                "Học viên được chọn không thuộc danh sách đang học của bảng điểm này.");

            Guard.Ensure(
                seenEntryIds.Add(spec.Entry.Id),
                "CORRECTION_DUPLICATE_STUDENT",
                $"Học viên '{spec.Entry.SnapshotStudentCode}' bị trùng lặp trong cùng một phiếu yêu cầu sửa điểm.");

            if (spec.ProposedKttx.HasValue)
            {
                GradeCalculator.ValidateHalfStepScore(spec.ProposedKttx.Value, $"Điểm KTTX đề xuất sửa của HV {spec.Entry.SnapshotStudentCode}");
            }

            if (spec.ProposedTh.HasValue)
            {
                Guard.Ensure(confirmedSheet.HasPractice, "GRADE_PRACTICE_NOT_APPLICABLE", "Học phần không có điểm Thực hành (TH).");
                GradeCalculator.ValidateHalfStepScore(spec.ProposedTh.Value, $"Điểm TH đề xuất sửa của HV {spec.Entry.SnapshotStudentCode}");
            }

            if (spec.ProposedGhp.HasValue)
            {
                GradeCalculator.ValidateHalfStepScore(spec.ProposedGhp.Value, $"Điểm GHP đề xuất sửa của HV {spec.Entry.SnapshotStudentCode}");
            }

            items.Add(GradeCorrectionRequestItem.Create(
                requestId,
                spec.Entry,
                spec.ProposedKttx,
                spec.ProposedTh,
                spec.ProposedGhp,
                spec.ItemReason));
        }

        var request = new GradeCorrectionRequest
        {
            Id = requestId,
            Code = BuildRequestCode(courseOfferingCode, sequenceNumber),
            GradeSheetId = confirmedSheet.Id,
            CourseOfferingId = confirmedSheet.CourseOfferingId,
            FacultyId = confirmedSheet.FacultyId,
            Status = GradeCorrectionRequestStatus.PendingFacultyReview,
            RequestedByUserId = requestedByUserId,
            RequestedByLecturerId = requestedByLecturerId,
            RequestedByFullName = Guard.AgainstExceedingLength(
                Guard.AgainstNullOrWhiteSpace(requestedByFullName, "CORRECTION_ACTOR_NAME_REQUIRED", "Thiếu họ tên giảng viên."),
                200,
                "CORRECTION_ACTOR_NAME_TOO_LONG",
                "Họ tên giảng viên không vượt quá 200 ký tự."),
            RequestReason = cleanReason,
            RequestedAt = now
        };

        request.MarkCreated(now, actorUserName);
        return (request, items);
    }

    public void ReviewByFaculty(
        bool approved,
        Guid reviewerUserId,
        string reviewerUserName,
        string reviewerFullName,
        string? reviewNote,
        DateTimeOffset now)
    {
        Guard.Ensure(
            Status == GradeCorrectionRequestStatus.PendingFacultyReview,
            "CORRECTION_INVALID_FACULTY_REVIEW_STATE",
            $"Phiếu yêu cầu sửa điểm không ở trạng thái Chờ Khoa xem xét (hiện tại: '{Status.ToVietnamese()}').");

        if (!approved)
        {
            Guard.AgainstNullOrWhiteSpace(
                reviewNote,
                "CORRECTION_FACULTY_REJECT_REASON_REQUIRED",
                "Bắt buộc nhập lý do khi Khoa từ chối phiếu yêu cầu sửa điểm.");
        }

        FacultyReviewedByUserId = reviewerUserId;
        FacultyReviewedByFullName = Guard.AgainstNullOrWhiteSpace(reviewerFullName, "CORRECTION_REVIEWER_REQUIRED", "Thiếu họ tên cán bộ Khoa xem xét.");
        FacultyReviewNote = string.IsNullOrWhiteSpace(reviewNote)
            ? null
            : Guard.AgainstExceedingLength(reviewNote.Trim(), 500, "CORRECTION_NOTE_TOO_LONG", "Ý kiến của Khoa không vượt quá 500 ký tự.");
        FacultyReviewedAt = now;
        Status = approved
            ? GradeCorrectionRequestStatus.PendingQldtReopen
            : GradeCorrectionRequestStatus.RejectedByFaculty;

        MarkUpdated(now, reviewerUserName);
    }

    public void ProcessByQldt(
        bool approvedToReopen,
        Guid qldtUserId,
        string qldtUserName,
        string qldtFullName,
        string? decisionNote,
        DateTimeOffset now)
    {
        Guard.Ensure(
            Status == GradeCorrectionRequestStatus.PendingQldtReopen,
            "CORRECTION_INVALID_QLDT_STATE",
            $"Phiếu yêu cầu sửa điểm phải được Khoa đồng ý trước khi Phòng QLĐT mở khóa (trạng thái hiện tại: '{Status.ToVietnamese()}').");

        var cleanNote = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(
                decisionNote,
                "CORRECTION_QLDT_REASON_REQUIRED",
                "Phòng QLĐT bắt buộc nhập lý do / ghi chú quyết định khi mở khóa hoặc từ chối mở khóa sửa điểm (FR-GR-005, FR-GR-020)."),
            500,
            "CORRECTION_NOTE_TOO_LONG",
            "Nội dung quyết định của Phòng QLĐT không vượt quá 500 ký tự.");

        QldtProcessedByUserId = qldtUserId;
        QldtProcessedByFullName = Guard.AgainstNullOrWhiteSpace(qldtFullName, "CORRECTION_QLDT_ACTOR_REQUIRED", "Thiếu họ tên cán bộ Phòng QLĐT.");
        QldtDecisionNote = cleanNote;
        QldtProcessedAt = now;
        Status = approvedToReopen
            ? GradeCorrectionRequestStatus.ReopenedForLecturerEdit
            : GradeCorrectionRequestStatus.RejectedByQldt;

        MarkUpdated(now, qldtUserName);
    }

    internal void MarkResubmittedToFaculty(
        Guid lecturerUserId,
        string lecturerFullName,
        string? note,
        DateTimeOffset now,
        string? actorUserName)
    {
        Guard.Ensure(
            Status == GradeCorrectionRequestStatus.ReopenedForLecturerEdit,
            "CORRECTION_INVALID_RESUBMIT_STATE",
            $"Phiếu sửa điểm không ở trạng thái Đã mở khóa chờ sửa (hiện tại: '{Status.ToVietnamese()}').");

        ResubmittedByUserId = lecturerUserId;
        ResubmittedByFullName = lecturerFullName;
        ResubmissionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        ResubmittedAt = now;
        Status = GradeCorrectionRequestStatus.ResubmittedToFaculty;
        MarkUpdated(now, actorUserName);
    }

    internal void ReturnToLecturerForFurtherEdit(
        Guid facultyUserId,
        string facultyFullName,
        string returnReason,
        DateTimeOffset now,
        string? actorUserName)
    {
        FacultyReviewedByUserId = facultyUserId;
        FacultyReviewedByFullName = facultyFullName;
        FacultyReviewNote = returnReason;
        FacultyReviewedAt = now;
        Status = GradeCorrectionRequestStatus.ReopenedForLecturerEdit;
        MarkUpdated(now, actorUserName);
    }

    internal void MarkCompleted(
        Guid facultyUserId,
        string facultyFullName,
        string? note,
        DateTimeOffset now,
        string? actorUserName)
    {
        CompletedByUserId = facultyUserId;
        CompletedByFullName = facultyFullName;
        CompletedAt = now;
        if (!string.IsNullOrWhiteSpace(note))
        {
            FacultyReviewNote = Guard.AgainstExceedingLength(note.Trim(), 500, "CORRECTION_NOTE_TOO_LONG", "Ý kiến xác nhận không vượt quá 500 ký tự.");
        }

        Status = GradeCorrectionRequestStatus.Completed;
        MarkUpdated(now, actorUserName);
    }
}

/// <summary>
/// Per-student item belonging to a <see cref="GradeCorrectionRequest"/> ([Grade].[GradeCorrectionRequestItems])
/// capturing before-scores and proposed scores for selective unlocking (DEC-ADR-020 #1).
/// </summary>
public sealed class GradeCorrectionRequestItem : EntityBase
{
    public Guid GradeCorrectionRequestId { get; private set; }
    public Guid GradeEntryId { get; private set; }
    public Guid StudentId { get; private set; }
    public string SnapshotStudentCode { get; private set; } = string.Empty;
    public string SnapshotStudentFullName { get; private set; } = string.Empty;

    public decimal? CurrentRegularScore { get; private set; }
    public decimal? CurrentPracticeScore { get; private set; }
    public decimal? CurrentMidtermScore { get; private set; }
    public decimal? CurrentRoundedBp { get; private set; }

    public decimal? ProposedRegularScore { get; private set; }
    public decimal? ProposedPracticeScore { get; private set; }
    public decimal? ProposedMidtermScore { get; private set; }
    public string? ItemReason { get; private set; }

    private GradeCorrectionRequestItem()
    {
    }

    internal static GradeCorrectionRequestItem Create(
        Guid requestId,
        GradeEntry entry,
        decimal? proposedKttx,
        decimal? proposedTh,
        decimal? proposedGhp,
        string? itemReason)
    {
        return new GradeCorrectionRequestItem
        {
            Id = Guid.NewGuid(),
            GradeCorrectionRequestId = requestId,
            GradeEntryId = entry.Id,
            StudentId = entry.StudentId,
            SnapshotStudentCode = entry.SnapshotStudentCode,
            SnapshotStudentFullName = entry.SnapshotStudentFullName,
            CurrentRegularScore = entry.RegularScore,
            CurrentPracticeScore = entry.PracticeScore,
            CurrentMidtermScore = entry.MidtermScore,
            CurrentRoundedBp = entry.RoundedBp,
            ProposedRegularScore = proposedKttx,
            ProposedPracticeScore = proposedTh,
            ProposedMidtermScore = proposedGhp,
            ItemReason = string.IsNullOrWhiteSpace(itemReason)
                ? null
                : Guard.AgainstExceedingLength(itemReason.Trim(), 300, "CORRECTION_ITEM_REASON_TOO_LONG", "Ghi chú chi tiết học viên không vượt quá 300 ký tự.")
        };
    }
}
