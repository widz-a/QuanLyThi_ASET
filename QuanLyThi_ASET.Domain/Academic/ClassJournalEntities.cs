using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Configurable reasonable-period variance policy stored in [Audit].[BusinessConfigurations] (SRS FR-LOG-010, DEC-ADR-016 / OQ-03).
/// Avoids hard-coded magic numbers while enforcing mandatory explanation whenever actual periods exceed configured bounds.
/// </summary>
public sealed record ClassJournalPeriodVariancePolicy(
    int MaxExtraPeriodsOverScheduled = 0,
    int MaxAdHocPeriodsWithoutExplanation = 6,
    int AbsoluteMaxPeriodsPerSession = 12)
{
    public const string BusinessConfigurationKey = "ClassJournal.PeriodVariancePolicy";

    public static readonly ClassJournalPeriodVariancePolicy Default = new();

    public (bool ExceedsThreshold, string? ThresholdSummary) EvaluateVariance(
        int actualPeriodCount,
        int? scheduledPeriodCount)
    {
        var safeExtra = Math.Max(0, MaxExtraPeriodsOverScheduled);
        var safeAdHocMax = Math.Max(1, MaxAdHocPeriodsWithoutExplanation);
        var safeAbsoluteMax = Math.Max(1, AbsoluteMaxPeriodsPerSession);

        if (scheduledPeriodCount.HasValue && actualPeriodCount > scheduledPeriodCount.Value + safeExtra)
        {
            return (
                true,
                $"Số tiết thực tế ({actualPeriodCount} tiết) vượt quá số tiết lịch dự kiến ({scheduledPeriodCount.Value} tiết) trên ngưỡng cho phép (+{safeExtra} tiết).");
        }

        if (!scheduledPeriodCount.HasValue && actualPeriodCount > safeAdHocMax)
        {
            return (
                true,
                $"Buổi học phát sinh ngoài lịch dự kiến ({actualPeriodCount} tiết) vượt ngưỡng {safeAdHocMax} tiết/buổi.");
        }

        if (actualPeriodCount > safeAbsoluteMax)
        {
            return (
                true,
                $"Số tiết thực tế ({actualPeriodCount} tiết) vượt ngưỡng trần {safeAbsoluteMax} tiết trong một buổi học.");
        }

        return (false, null);
    }
}

/// <summary>
/// Pure domain comparison result detecting 5-dimension discrepancies between an approved/planned ScheduledLesson
/// and the recorded ActualLesson execution (SRS FR-LOG-009).
/// </summary>
public sealed record ScheduleDiscrepancyEvaluation(
    bool HasDiscrepancy,
    string? Summary,
    IReadOnlyList<string> Reasons)
{
    public static readonly ScheduleDiscrepancyEvaluation None = new(false, null, []);

    public static ScheduleDiscrepancyEvaluation Evaluate(
        ScheduledLesson? plannedLesson,
        DateOnly actualDate,
        int actualStartPeriod,
        int actualEndPeriod,
        string? normalizedActualLocationKey,
        string actualRoomDisplay,
        Guid taughtByLecturerId)
    {
        if (plannedLesson is null)
        {
            return None;
        }

        var reasons = new List<string>();
        var actualPeriodCount = actualEndPeriod - actualStartPeriod + 1;

        if (actualDate != plannedLesson.LessonDate)
        {
            reasons.Add($"Khác ngày học (Dự kiến: {plannedLesson.LessonDate:dd/MM/yyyy}, Thực tế: {actualDate:dd/MM/yyyy})");
        }

        if (actualStartPeriod != plannedLesson.StartPeriod || actualEndPeriod != plannedLesson.EndPeriod)
        {
            reasons.Add($"Khác khung tiết (Dự kiến: Tiết {plannedLesson.StartPeriod}–{plannedLesson.EndPeriod}, Thực tế: Tiết {actualStartPeriod}–{actualEndPeriod})");
        }

        if (actualPeriodCount != plannedLesson.PeriodCount)
        {
            reasons.Add($"Lệch tổng số tiết (Dự kiến: {plannedLesson.PeriodCount} tiết, Thực tế: {actualPeriodCount} tiết)");
        }

        if (!string.Equals(normalizedActualLocationKey, plannedLesson.NormalizedLocationKey, StringComparison.OrdinalIgnoreCase))
        {
            reasons.Add($"Đổi phòng/địa điểm (Dự kiến: {plannedLesson.RoomOrLocationName}, Thực tế: {actualRoomDisplay})");
        }

        if (taughtByLecturerId != plannedLesson.MainLecturerId)
        {
            reasons.Add("Giảng viên trực tiếp giảng dạy khác với Giảng viên chính trên lịch dự kiến");
        }

        if (reasons.Count == 0)
        {
            return None;
        }

        var summary = string.Join("; ", reasons);
        if (summary.Length > 1000)
        {
            summary = summary[..1000];
        }

        return new ScheduleDiscrepancyEvaluation(true, summary, reasons);
    }
}

/// <summary>
/// Actual teaching session that took place ([Academic].[ActualLessons]) (SRS FR-TT-009, FR-TT-010, FR-LOG-001..003, FR-LOG-009..010).
/// Strictly separated from ScheduledLesson (planned timetable); links optionally via ScheduledLessonId without generating fake planned rows.
/// </summary>
public sealed class ActualLesson : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public Guid CourseOfferingId { get; private set; }
    public Guid ClassId { get; private set; }
    public Guid? ScheduledLessonId { get; private set; }
    public ActualLessonOriginType OriginType { get; private set; } = ActualLessonOriginType.ScheduledSlot;
    public DateOnly ActualDate { get; private set; }
    public int ActualStartPeriod { get; private set; }
    public int ActualEndPeriod { get; private set; }
    public int ActualPeriodCount { get; private set; }
    public Guid TaughtByLecturerId { get; private set; }
    public bool IsSubstituteTeaching { get; private set; }
    public Guid? ReplacedLecturerId { get; private set; }
    public string? SubstituteOrAdHocReason { get; private set; }
    public string ActualRoomOrLocationName { get; private set; } = string.Empty;
    public string? NormalizedActualLocationKey { get; private set; }
    public bool HasScheduleDiscrepancy { get; private set; }
    public string? DiscrepancySummary { get; private set; }
    public bool ExceedsPeriodThreshold { get; private set; }
    public string? PeriodVarianceExplanation { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private ActualLesson()
    {
    }

    /// <summary>
    /// Enforces DEC-ADR-018 (BQ-3B-01 Option A): Only lecturers actively assigned to the Course Offering
    /// OR explicitly assigned to the linked ScheduledLesson by QLĐT can teach/record the Class Journal.
    /// </summary>
    public static void ValidateLecturerAuthorityForOffering(
        Guid taughtByLecturerId,
        IReadOnlyCollection<Guid> supportingLecturerIds,
        IReadOnlySet<Guid> authorizedOfferingOrSlotLecturerIds)
    {
        Guard.Ensure(
            taughtByLecturerId != Guid.Empty,
            "ACTUAL_LESSON_LECTURER_REQUIRED",
            "Bắt buộc xác định Giảng viên trực tiếp đứng lớp giảng dạy (FR-LOG-002).");

        Guard.Ensure(
            !supportingLecturerIds.Contains(taughtByLecturerId),
            "ACTUAL_LESSON_MAIN_DUPLICATED_IN_SUPPORTING",
            "Giảng viên trực tiếp giảng dạy không được trùng trong danh sách Giảng viên hỗ trợ của cùng buổi học.");

        var allInvolved = supportingLecturerIds.Append(taughtByLecturerId);
        var hasUnauthorized = allInvolved.Any(id => !authorizedOfferingOrSlotLecturerIds.Contains(id));

        Guard.Ensure(
            !hasUnauthorized,
            "JOURNAL_LECTURER_NOT_ASSIGNED_TO_OFFERING",
            "Giảng viên được chọn không thuộc danh sách phân công hiệu lực của Học phần hoặc buổi học dự kiến được QLĐT phê duyệt (DEC-ADR-018 / BQ-3B-01).");
    }

    public static ActualLesson Create(
        Guid courseOfferingId,
        Guid classId,
        ScheduledLesson? linkedScheduledLesson,
        ActualLessonOriginType originType,
        DateOnly actualDate,
        int actualStartPeriod,
        int actualEndPeriod,
        Guid taughtByLecturerId,
        bool isSubstituteTeaching,
        Guid? replacedLecturerId,
        string? substituteOrAdHocReason,
        string actualRoomOrLocationName,
        string? periodVarianceExplanation,
        ClassJournalPeriodVariancePolicy? variancePolicy,
        DateTimeOffset now,
        string? actor,
        int maxPeriodsPerDay = ScheduledLesson.DefaultMaxPeriodsPerDay,
        Guid? explicitId = null)
    {
        Guard.Ensure(courseOfferingId != Guid.Empty, "ACTUAL_LESSON_OFFERING_REQUIRED", "Bắt buộc gắn buổi học thực tế với Học phần.");
        Guard.Ensure(classId != Guid.Empty, "ACTUAL_LESSON_CLASS_REQUIRED", "Bắt buộc xác định Lớp của buổi học thực tế.");
        Guard.Ensure(taughtByLecturerId != Guid.Empty, "ACTUAL_LESSON_LECTURER_REQUIRED", "Bắt buộc chọn Giảng viên trực tiếp giảng dạy (FR-LOG-002).");

        var lesson = new ActualLesson
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            CourseOfferingId = courseOfferingId,
            ClassId = classId
        };

        lesson.ApplyCoreDetails(
            linkedScheduledLesson,
            originType,
            actualDate,
            actualStartPeriod,
            actualEndPeriod,
            taughtByLecturerId,
            isSubstituteTeaching,
            replacedLecturerId,
            substituteOrAdHocReason,
            actualRoomOrLocationName,
            periodVarianceExplanation,
            variancePolicy,
            maxPeriodsPerDay);

        lesson.MarkCreated(now, actor);
        return lesson;
    }

    public void UpdateExecutionDetails(
        ScheduledLesson? linkedScheduledLesson,
        ActualLessonOriginType originType,
        DateOnly actualDate,
        int actualStartPeriod,
        int actualEndPeriod,
        Guid taughtByLecturerId,
        bool isSubstituteTeaching,
        Guid? replacedLecturerId,
        string? substituteOrAdHocReason,
        string actualRoomOrLocationName,
        string? periodVarianceExplanation,
        ClassJournalPeriodVariancePolicy? variancePolicy,
        DateTimeOffset now,
        string actor,
        int maxPeriodsPerDay = ScheduledLesson.DefaultMaxPeriodsPerDay)
    {
        Guard.Ensure(!IsDeleted, "ACTUAL_LESSON_DELETED", "Buổi học thực tế đã bị xóa mềm, không thể chỉnh sửa.");
        var cleanActor = Guard.AgainstNullOrWhiteSpace(actor, "ACTUAL_LESSON_ACTOR_REQUIRED", "Thiếu người thực hiện cập nhật buổi học thực tế.");

        ApplyCoreDetails(
            linkedScheduledLesson,
            originType,
            actualDate,
            actualStartPeriod,
            actualEndPeriod,
            taughtByLecturerId,
            isSubstituteTeaching,
            replacedLecturerId,
            substituteOrAdHocReason,
            actualRoomOrLocationName,
            periodVarianceExplanation,
            variancePolicy,
            maxPeriodsPerDay);

        MarkUpdated(now, cleanActor);
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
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

    private void ApplyCoreDetails(
        ScheduledLesson? linkedScheduledLesson,
        ActualLessonOriginType originType,
        DateOnly actualDate,
        int actualStartPeriod,
        int actualEndPeriod,
        Guid taughtByLecturerId,
        bool isSubstituteTeaching,
        Guid? replacedLecturerId,
        string? substituteOrAdHocReason,
        string actualRoomOrLocationName,
        string? periodVarianceExplanation,
        ClassJournalPeriodVariancePolicy? variancePolicy,
        int maxPeriodsPerDay)
    {
        Guard.Ensure(taughtByLecturerId != Guid.Empty, "ACTUAL_LESSON_LECTURER_REQUIRED", "Bắt buộc chọn Giảng viên trực tiếp giảng dạy.");
        ValidatePeriodBounds(actualStartPeriod, actualEndPeriod, maxPeriodsPerDay);

        var cleanRoom = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(actualRoomOrLocationName, "ACTUAL_LESSON_ROOM_REQUIRED", "Phòng học hoặc địa điểm giảng dạy thực tế không được để trống."),
            200,
            "ACTUAL_LESSON_ROOM_TOO_LONG",
            "Tên phòng/địa điểm thực tế không vượt quá 200 ký tự.");

        if (linkedScheduledLesson is not null)
        {
            Guard.Ensure(
                linkedScheduledLesson.CourseOfferingId == CourseOfferingId,
                "ACTUAL_LESSON_SCHEDULE_OFFERING_MISMATCH",
                "Buổi lịch dự kiến được chọn không thuộc cùng một Học phần (Course Offering).");

            Guard.Ensure(
                linkedScheduledLesson.IsEffectiveSlot,
                "ACTUAL_LESSON_SCHEDULE_INACTIVE",
                "Không thể lập sổ đầu bài gắn với buổi lịch dự kiến đã báo nghỉ (Cancelled) hoặc đã chuyển lịch (RescheduledOut).");

            OriginType = ActualLessonOriginType.ScheduledSlot;
            ScheduledLessonId = linkedScheduledLesson.Id;
        }
        else
        {
            Guard.Ensure(
                originType != ActualLessonOriginType.ScheduledSlot,
                "ACTUAL_LESSON_MISSING_SCHEDULE_SLOT",
                "Khi chọn nguồn 'Theo lịch dự kiến', bắt buộc phải chỉ định buổi học dự kiến tương ứng.");

            Guard.AgainstNullOrWhiteSpace(
                substituteOrAdHocReason,
                "ACTUAL_LESSON_ADHOC_REASON_REQUIRED",
                "Buổi học phát sinh hoặc học bù chưa có trên thời khóa biểu bắt buộc phải nhập rõ lý do phát sinh (FR-TT-010).");

            OriginType = originType;
            ScheduledLessonId = null;
        }

        var effectiveSubstitute = isSubstituteTeaching
                                  || (linkedScheduledLesson is not null && taughtByLecturerId != linkedScheduledLesson.MainLecturerId);

        if (effectiveSubstitute)
        {
            Guard.AgainstNullOrWhiteSpace(
                substituteOrAdHocReason,
                "ACTUAL_LESSON_SUBSTITUTE_REASON_REQUIRED",
                "Khi giảng viên trực tiếp đứng lớp là giảng viên dạy thay hoặc khác Giảng viên chính dự kiến, bắt buộc phải nhập lý do dạy thay (FR-LOG-003).");
        }

        var cleanSubOrAdHocReason = string.IsNullOrWhiteSpace(substituteOrAdHocReason)
            ? null
            : Guard.AgainstExceedingLength(substituteOrAdHocReason.Trim(), 500, "ACTUAL_LESSON_REASON_TOO_LONG", "Lý do dạy thay/phát sinh không vượt quá 500 ký tự.");

        var actualPeriodCount = actualEndPeriod - actualStartPeriod + 1;
        var normalizedRoom = ScheduledLesson.NormalizeLocationKey(cleanRoom);

        var discrepancy = ScheduleDiscrepancyEvaluation.Evaluate(
            linkedScheduledLesson,
            actualDate,
            actualStartPeriod,
            actualEndPeriod,
            normalizedRoom,
            cleanRoom,
            taughtByLecturerId);

        var effectivePolicy = variancePolicy ?? ClassJournalPeriodVariancePolicy.Default;
        var (exceedsVariance, varianceThresholdSummary) = effectivePolicy.EvaluateVariance(
            actualPeriodCount,
            linkedScheduledLesson?.PeriodCount);

        string? cleanVarianceExplanation = string.IsNullOrWhiteSpace(periodVarianceExplanation)
            ? null
            : Guard.AgainstExceedingLength(periodVarianceExplanation.Trim(), 500, "JOURNAL_VARIANCE_EXPLANATION_TOO_LONG", "Giải trình số tiết không vượt quá 500 ký tự.");

        if (exceedsVariance)
        {
            Guard.Ensure(
                !string.IsNullOrWhiteSpace(cleanVarianceExplanation),
                "JOURNAL_PERIOD_VARIANCE_EXPLANATION_REQUIRED",
                $"{varianceThresholdSummary} Bắt buộc phải nhập nội dung giải trình số tiết thực tế (FR-LOG-010).");
        }

        ActualDate = actualDate;
        ActualStartPeriod = actualStartPeriod;
        ActualEndPeriod = actualEndPeriod;
        ActualPeriodCount = actualPeriodCount;
        TaughtByLecturerId = taughtByLecturerId;
        IsSubstituteTeaching = effectiveSubstitute;
        ReplacedLecturerId = effectiveSubstitute
            ? (replacedLecturerId is { } repId && repId != Guid.Empty && repId != taughtByLecturerId
                ? repId
                : linkedScheduledLesson?.MainLecturerId)
            : null;
        SubstituteOrAdHocReason = cleanSubOrAdHocReason;
        ActualRoomOrLocationName = cleanRoom;
        NormalizedActualLocationKey = normalizedRoom;
        HasScheduleDiscrepancy = discrepancy.HasDiscrepancy;
        DiscrepancySummary = discrepancy.Summary;
        ExceedsPeriodThreshold = exceedsVariance;
        PeriodVarianceExplanation = cleanVarianceExplanation;
    }

    private static void ValidatePeriodBounds(int startPeriod, int endPeriod, int maxPeriodsPerDay)
    {
        var effectiveMax = maxPeriodsPerDay >= 4 ? maxPeriodsPerDay : ScheduledLesson.DefaultMaxPeriodsPerDay;

        Guard.Ensure(
            startPeriod >= 1 && startPeriod <= effectiveMax,
            "ACTUAL_LESSON_INVALID_START_PERIOD",
            $"Tiết bắt đầu thực tế phải nằm trong khoảng từ tiết 1 đến tiết {effectiveMax}.");

        Guard.Ensure(
            endPeriod >= startPeriod && endPeriod <= effectiveMax,
            "ACTUAL_LESSON_INVALID_END_PERIOD",
            $"Tiết kết thúc thực tế phải lớn hơn hoặc bằng tiết bắt đầu ({startPeriod}) và không vượt quá tiết {effectiveMax}.");
    }
}

/// <summary>
/// Lecturer participation record on an ActualLesson ([Academic].[ActualLessonLecturers]) (1 Main + 0..N Supporting).
/// </summary>
public sealed class ActualLessonLecturer : EntityBase
{
    public Guid ActualLessonId { get; private set; }
    public Guid LecturerId { get; private set; }
    public LecturerAssignmentRole Role { get; private set; }

    private ActualLessonLecturer()
    {
    }

    public static ActualLessonLecturer Create(
        Guid actualLessonId,
        Guid lecturerId,
        LecturerAssignmentRole role)
    {
        Guard.Ensure(actualLessonId != Guid.Empty, "ACTUAL_LECTURER_LESSON_REQUIRED", "Mã buổi học thực tế không hợp lệ.");
        Guard.Ensure(lecturerId != Guid.Empty, "ACTUAL_LECTURER_ID_REQUIRED", "Mã giảng viên tham gia buổi học không hợp lệ.");

        return new ActualLessonLecturer
        {
            Id = Guid.NewGuid(),
            ActualLessonId = actualLessonId,
            LecturerId = lecturerId,
            Role = role
        };
    }
}

/// <summary>
/// Electronic Class Journal aggregate root ([Academic].[ElectronicClassJournals]) linked 1-1 to an ActualLesson
/// (SRS FR-LOG-001..012, DEC-ADR-018).
/// Enforces strict post-confirmation immutability, controlled reopening with mandatory reason, and versioned snapshot preservation.
/// </summary>
public sealed class ElectronicClassJournal : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public Guid ActualLessonId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid ClassId { get; private set; }
    public string LessonContent { get; private set; } = string.Empty;
    public LessonContentCompletionStatus ContentCompletionStatus { get; private set; } = LessonContentCompletionStatus.Completed;
    public string? ContentAdjustmentOrIncompleteReason { get; private set; }
    public string? LearningAndDisciplineRemarks { get; private set; }
    public string? GeneralNotes { get; private set; }

    public int RosterCount { get; private set; }
    public int PresentCount { get; private set; }
    public int AbsentCount { get; private set; }
    public int ExcusedAbsentCount { get; private set; }
    public int UnexcusedAbsentCount { get; private set; }

    public ClassJournalStatus Status { get; private set; } = ClassJournalStatus.Draft;
    public int CurrentVersionNumber { get; private set; } = 1;

    public DateTimeOffset? LecturerConfirmedAt { get; private set; }
    public string? LecturerConfirmedBy { get; private set; }
    public Guid? LecturerConfirmedByUserId { get; private set; }

    public DateTimeOffset? ClassManagerVerifiedAt { get; private set; }
    public string? ClassManagerVerifiedBy { get; private set; }
    public Guid? ClassManagerVerifiedByUserId { get; private set; }
    public string? ClassManagerVerificationNote { get; private set; }

    public DateTimeOffset? LastReopenedAt { get; private set; }
    public string? LastReopenedBy { get; private set; }
    public Guid? LastReopenedByUserId { get; private set; }
    public string? LastReopenReason { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    /// <summary>
    /// Per DEC-ADR-018 (BQ-3B-02): Actual periods and attendance records count officially as soon as
    /// the teaching Lecturer confirms the journal (LecturerConfirmed or ClassManagerVerified).
    /// </summary>
    public bool IsOfficiallyConfirmed =>
        !IsDeleted && Status is ClassJournalStatus.LecturerConfirmed or ClassJournalStatus.ClassManagerVerified;

    public bool IsEditable =>
        !IsDeleted && Status is ClassJournalStatus.Draft or ClassJournalStatus.Reopened;

    private ElectronicClassJournal()
    {
    }

    public static ElectronicClassJournal CreateDraft(
        Guid actualLessonId,
        Guid courseOfferingId,
        Guid classId,
        string lessonContent,
        LessonContentCompletionStatus contentCompletionStatus,
        string? contentAdjustmentOrIncompleteReason,
        string? learningAndDisciplineRemarks,
        string? generalNotes,
        IReadOnlyCollection<AttendanceRecord> attendanceRecords,
        int expectedActiveRosterCount,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        Guard.Ensure(actualLessonId != Guid.Empty, "JOURNAL_ACTUAL_LESSON_REQUIRED", "Sổ đầu bài bắt buộc gắn với buổi học thực tế.");
        Guard.Ensure(courseOfferingId != Guid.Empty, "JOURNAL_OFFERING_REQUIRED", "Sổ đầu bài bắt buộc gắn với Học phần.");
        Guard.Ensure(classId != Guid.Empty, "JOURNAL_CLASS_REQUIRED", "Sổ đầu bài bắt buộc gắn với Lớp học.");

        var journal = new ElectronicClassJournal
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            ActualLessonId = actualLessonId,
            CourseOfferingId = courseOfferingId,
            ClassId = classId,
            Status = ClassJournalStatus.Draft,
            CurrentVersionNumber = 1
        };

        journal.ApplyContentAndRecalculateHeadcounts(
            lessonContent,
            contentCompletionStatus,
            contentAdjustmentOrIncompleteReason,
            learningAndDisciplineRemarks,
            generalNotes,
            attendanceRecords,
            expectedActiveRosterCount);

        journal.MarkCreated(now, actor);
        return journal;
    }

    public ClassJournalConfirmationEvent UpdateDraftOrReopened(
        string lessonContent,
        LessonContentCompletionStatus contentCompletionStatus,
        string? contentAdjustmentOrIncompleteReason,
        string? learningAndDisciplineRemarks,
        string? generalNotes,
        IReadOnlyCollection<AttendanceRecord> attendanceRecords,
        int expectedActiveRosterCount,
        Guid? actorUserId,
        string actorName,
        string? beforeSummaryJson,
        string? afterSummaryJson,
        DateTimeOffset now)
    {
        EnsureEditable();
        var cleanActor = Guard.AgainstNullOrWhiteSpace(actorName, "JOURNAL_ACTOR_REQUIRED", "Thiếu người thực hiện cập nhật sổ đầu bài.");

        var wasReopened = Status == ClassJournalStatus.Reopened;

        ApplyContentAndRecalculateHeadcounts(
            lessonContent,
            contentCompletionStatus,
            contentAdjustmentOrIncompleteReason,
            learningAndDisciplineRemarks,
            generalNotes,
            attendanceRecords,
            expectedActiveRosterCount);

        MarkUpdated(now, cleanActor);

        return ClassJournalConfirmationEvent.Record(
            electronicClassJournalId: Id,
            courseOfferingId: CourseOfferingId,
            eventType: wasReopened ? ClassJournalEventType.UpdatedAfterReopen : ClassJournalEventType.DraftUpdated,
            versionNumber: CurrentVersionNumber,
            fromStatus: Status,
            toStatus: Status,
            reasonOrNote: wasReopened ? LastReopenReason : null,
            beforeSummaryJson: beforeSummaryJson,
            afterSummaryJson: afterSummaryJson,
            occurredAt: now,
            actorUserName: cleanActor,
            actorUserId: actorUserId);
    }

    /// <summary>
    /// Confirms the journal by the lecturer who directly taught the session (FR-LOG-004, FR-LOG-011, FR-LOG-012).
    /// Locks direct editing, increments CurrentVersionNumber when re-confirming a Reopened journal,
    /// and returns an immutable ClassJournalVersionSnapshot + ClassJournalConfirmationEvent.
    /// </summary>
    public (ClassJournalVersionSnapshot Snapshot, ClassJournalConfirmationEvent Event) ConfirmByLecturer(
        Guid actorLecturerId,
        Guid taughtByLecturerIdOnActualLesson,
        Guid? actorUserId,
        string actorName,
        string snapshotPayloadJson,
        DateTimeOffset now)
    {
        EnsureEditable();

        var cleanActor = Guard.AgainstNullOrWhiteSpace(actorName, "JOURNAL_ACTOR_REQUIRED", "Thiếu thông tin Giảng viên xác nhận sổ đầu bài.");
        var cleanPayload = Guard.AgainstNullOrWhiteSpace(snapshotPayloadJson, "JOURNAL_SNAPSHOT_PAYLOAD_REQUIRED", "Thiếu dữ liệu chụp phiên bản sổ đầu bài khi xác nhận.");

        Guard.Ensure(
            actorLecturerId != Guid.Empty && actorLecturerId == taughtByLecturerIdOnActualLesson,
            "JOURNAL_CONFIRM_ONLY_TEACHING_LECTURER",
            "Chỉ Giảng viên trực tiếp đứng lớp giảng dạy buổi học đó mới được phép bấm Xác nhận Sổ đầu bài (FR-LOG-004).");

        var previousStatus = Status;
        if (previousStatus == ClassJournalStatus.Reopened)
        {
            CurrentVersionNumber += 1;
            // Clear prior class-manager verification stamp so the new version can be reviewed cleanly
            ClassManagerVerifiedAt = null;
            ClassManagerVerifiedBy = null;
            ClassManagerVerifiedByUserId = null;
            ClassManagerVerificationNote = null;
        }

        Status = ClassJournalStatus.LecturerConfirmed;
        LecturerConfirmedAt = now;
        LecturerConfirmedBy = cleanActor;
        LecturerConfirmedByUserId = actorUserId;
        MarkUpdated(now, cleanActor);

        var snapshot = ClassJournalVersionSnapshot.Capture(
            electronicClassJournalId: Id,
            courseOfferingId: CourseOfferingId,
            versionNumber: CurrentVersionNumber,
            snapshotStage: ClassJournalSnapshotStage.LecturerConfirmed,
            snapshotPayloadJson: cleanPayload,
            capturedAt: now,
            capturedBy: cleanActor,
            capturedByUserId: actorUserId);

        var confirmationEvent = ClassJournalConfirmationEvent.Record(
            electronicClassJournalId: Id,
            courseOfferingId: CourseOfferingId,
            eventType: ClassJournalEventType.LecturerConfirmed,
            versionNumber: CurrentVersionNumber,
            fromStatus: previousStatus,
            toStatus: ClassJournalStatus.LecturerConfirmed,
            reasonOrNote: previousStatus == ClassJournalStatus.Reopened
                ? $"Xác nhận lại phiên bản v{CurrentVersionNumber} sau mở khóa ({LastReopenReason})"
                : $"Giảng viên xác nhận sổ đầu bài phiên bản v{CurrentVersionNumber}",
            beforeSummaryJson: null,
            afterSummaryJson: cleanPayload,
            occurredAt: now,
            actorUserName: cleanActor,
            actorUserId: actorUserId);

        return (snapshot, confirmationEvent);
    }

    /// <summary>
    /// Class-management / Homeroom verification step (FR-LOG-005, DEC-ADR-018 / BQ-3B-02).
    /// Requires the journal to be in LecturerConfirmed state and captures an immutable verification snapshot.
    /// </summary>
    public (ClassJournalVersionSnapshot Snapshot, ClassJournalConfirmationEvent Event) VerifyByClassManager(
        Guid? actorUserId,
        string actorName,
        string? verificationNote,
        string snapshotPayloadJson,
        DateTimeOffset now)
    {
        Guard.Ensure(!IsDeleted, "JOURNAL_DELETED", "Sổ đầu bài đã xóa mềm.");
        Guard.Ensure(
            Status == ClassJournalStatus.LecturerConfirmed,
            "JOURNAL_VERIFY_REQUIRES_LECTURER_CONFIRMED",
            "Chỉ được phép kiểm tra xác nhận cấp quản lý lớp đối với Sổ đầu bài đang ở trạng thái 'Giảng viên đã xác nhận' (FR-LOG-005).");

        var cleanActor = Guard.AgainstNullOrWhiteSpace(actorName, "JOURNAL_ACTOR_REQUIRED", "Thiếu thông tin cán bộ kiểm tra sổ đầu bài.");
        var cleanPayload = Guard.AgainstNullOrWhiteSpace(snapshotPayloadJson, "JOURNAL_SNAPSHOT_PAYLOAD_REQUIRED", "Thiếu dữ liệu snapshot khi kiểm tra sổ đầu bài.");
        var cleanNote = string.IsNullOrWhiteSpace(verificationNote)
            ? null
            : Guard.AgainstExceedingLength(verificationNote.Trim(), 500, "JOURNAL_VERIFY_NOTE_TOO_LONG", "Ghi chú kiểm tra không vượt quá 500 ký tự.");

        var previousStatus = Status;
        Status = ClassJournalStatus.ClassManagerVerified;
        ClassManagerVerifiedAt = now;
        ClassManagerVerifiedBy = cleanActor;
        ClassManagerVerifiedByUserId = actorUserId;
        ClassManagerVerificationNote = cleanNote;
        MarkUpdated(now, cleanActor);

        var snapshot = ClassJournalVersionSnapshot.Capture(
            electronicClassJournalId: Id,
            courseOfferingId: CourseOfferingId,
            versionNumber: CurrentVersionNumber,
            snapshotStage: ClassJournalSnapshotStage.ClassManagerVerified,
            snapshotPayloadJson: cleanPayload,
            capturedAt: now,
            capturedBy: cleanActor,
            capturedByUserId: actorUserId);

        var confirmationEvent = ClassJournalConfirmationEvent.Record(
            electronicClassJournalId: Id,
            courseOfferingId: CourseOfferingId,
            eventType: ClassJournalEventType.ClassManagerVerified,
            versionNumber: CurrentVersionNumber,
            fromStatus: previousStatus,
            toStatus: ClassJournalStatus.ClassManagerVerified,
            reasonOrNote: cleanNote ?? "Cán bộ quản lý lớp đã kiểm tra và xác nhận sổ đầu bài",
            beforeSummaryJson: null,
            afterSummaryJson: null,
            occurredAt: now,
            actorUserName: cleanActor,
            actorUserId: actorUserId);

        return (snapshot, confirmationEvent);
    }

    /// <summary>
    /// Controlled reopening by authorized QLĐT personnel with mandatory reason (FR-LOG-011, FR-LOG-012).
    /// Existing ClassJournalVersionSnapshots remain 100% immutable; subsequent confirmation creates VersionNumber + 1.
    /// </summary>
    public ClassJournalConfirmationEvent Reopen(
        Guid? actorUserId,
        string actorName,
        string reopenReason,
        DateTimeOffset now)
    {
        Guard.Ensure(!IsDeleted, "JOURNAL_DELETED", "Sổ đầu bài đã xóa mềm.");
        Guard.Ensure(
            Status is ClassJournalStatus.LecturerConfirmed or ClassJournalStatus.ClassManagerVerified,
            "JOURNAL_REOPEN_ONLY_WHEN_CONFIRMED",
            "Chỉ thực hiện Mở lại đối với Sổ đầu bài đã được xác nhận (FR-LOG-011).");

        var cleanActor = Guard.AgainstNullOrWhiteSpace(actorName, "JOURNAL_ACTOR_REQUIRED", "Thiếu thông tin người mở lại sổ đầu bài.");
        var cleanReason = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(reopenReason, "JOURNAL_REOPEN_REASON_REQUIRED", "Bắt buộc phải nhập rõ lý do khi mở lại Sổ đầu bài đã xác nhận (FR-LOG-011)."),
            500,
            "JOURNAL_REOPEN_REASON_TOO_LONG",
            "Lý do mở lại sổ đầu bài không vượt quá 500 ký tự.");

        var previousStatus = Status;
        Status = ClassJournalStatus.Reopened;
        LastReopenedAt = now;
        LastReopenedBy = cleanActor;
        LastReopenedByUserId = actorUserId;
        LastReopenReason = cleanReason;
        MarkUpdated(now, cleanActor);

        return ClassJournalConfirmationEvent.Record(
            electronicClassJournalId: Id,
            courseOfferingId: CourseOfferingId,
            eventType: ClassJournalEventType.Reopened,
            versionNumber: CurrentVersionNumber,
            fromStatus: previousStatus,
            toStatus: ClassJournalStatus.Reopened,
            reasonOrNote: cleanReason,
            beforeSummaryJson: null,
            afterSummaryJson: null,
            occurredAt: now,
            actorUserName: cleanActor,
            actorUserId: actorUserId);
    }

    public void EnsureEditable()
    {
        Guard.Ensure(!IsDeleted, "JOURNAL_DELETED", "Sổ đầu bài đã bị xóa mềm.");
        Guard.Ensure(
            Status is ClassJournalStatus.Draft or ClassJournalStatus.Reopened,
            "CLASS_JOURNAL_CONFIRMED_IMMUTABLE",
            "Bản ghi Sổ đầu bài đã được xác nhận, tuyệt đối không được sửa trực tiếp. Vui lòng thực hiện quy trình Mở lại có thẩm quyền và lý do (FR-LOG-011).");
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
        Guard.Ensure(
            Status == ClassJournalStatus.Draft && CurrentVersionNumber == 1 && LecturerConfirmedAt is null,
            "JOURNAL_DELETE_FORBIDDEN_AFTER_CONFIRMATION",
            "Chỉ được phép xóa bản nháp Sổ đầu bài chưa từng xác nhận. Dữ liệu học thuật đã xác nhận không được phép xóa (SRS Mục 6).");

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

    private void ApplyContentAndRecalculateHeadcounts(
        string lessonContent,
        LessonContentCompletionStatus contentCompletionStatus,
        string? contentAdjustmentOrIncompleteReason,
        string? learningAndDisciplineRemarks,
        string? generalNotes,
        IReadOnlyCollection<AttendanceRecord> attendanceRecords,
        int expectedActiveRosterCount)
    {
        var cleanContent = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(lessonContent, "JOURNAL_CONTENT_REQUIRED", "Nội dung bài học giảng dạy thực tế không được để trống (FR-LOG-002)."),
            2000,
            "JOURNAL_CONTENT_TOO_LONG",
            "Nội dung bài học thực tế không vượt quá 2000 ký tự.");

        if (contentCompletionStatus != LessonContentCompletionStatus.Completed)
        {
            Guard.AgainstNullOrWhiteSpace(
                contentAdjustmentOrIncompleteReason,
                "JOURNAL_INCOMPLETE_CONTENT_REASON_REQUIRED",
                "Khi tình trạng nội dung bài giảng chưa hoàn thành đầy đủ hoặc chuyển lịch, bắt buộc phải ghi rõ lý do (FR-LOG-003).");
        }

        Guard.Ensure(
            attendanceRecords is not null,
            "JOURNAL_ATTENDANCE_REQUIRED",
            "Danh sách điểm danh học viên của buổi học không được để trống.");

        Guard.Ensure(
            expectedActiveRosterCount >= 0 && attendanceRecords!.Count == expectedActiveRosterCount,
            "JOURNAL_ATTENDANCE_ROSTER_COUNT_MISMATCH",
            $"Số lượng bản ghi điểm danh ({attendanceRecords!.Count}) phải khớp chính xác với sĩ số học viên đang học trong roster Học phần ({expectedActiveRosterCount}).");

        var distinctStudents = new HashSet<Guid>();
        int presentCount = 0;
        int excusedCount = 0;
        int unexcusedCount = 0;

        foreach (var record in attendanceRecords)
        {
            Guard.Ensure(
                record.CourseOfferingId == CourseOfferingId,
                "JOURNAL_ATTENDANCE_OFFERING_MISMATCH",
                "Phát hiện bản ghi điểm danh thuộc một Học phần khác.");

            Guard.Ensure(
                distinctStudents.Add(record.StudentId),
                "JOURNAL_DUPLICATE_STUDENT_ATTENDANCE",
                "Mỗi học viên chỉ được có tối đa một dòng điểm danh trong cùng một buổi Sổ đầu bài.");

            switch (record.Status)
            {
                case LessonAttendanceStatus.Present:
                    presentCount++;
                    break;
                case LessonAttendanceStatus.ExcusedAbsence:
                    excusedCount++;
                    break;
                case LessonAttendanceStatus.UnexcusedAbsence:
                    unexcusedCount++;
                    break;
            }
        }

        var absentCount = excusedCount + unexcusedCount;
        Guard.Ensure(
            presentCount + absentCount == attendanceRecords.Count,
            "JOURNAL_HEADCOUNT_INVARIANT_VIOLATED",
            "Tổng số học viên có mặt và vắng mặt không khớp với tổng sĩ số buổi học.");

        LessonContent = cleanContent;
        ContentCompletionStatus = contentCompletionStatus;
        ContentAdjustmentOrIncompleteReason = string.IsNullOrWhiteSpace(contentAdjustmentOrIncompleteReason)
            ? null
            : Guard.AgainstExceedingLength(contentAdjustmentOrIncompleteReason.Trim(), 500, "JOURNAL_CONTENT_REASON_TOO_LONG", "Lý do điều chỉnh nội dung không vượt quá 500 ký tự.");
        LearningAndDisciplineRemarks = string.IsNullOrWhiteSpace(learningAndDisciplineRemarks)
            ? null
            : Guard.AgainstExceedingLength(learningAndDisciplineRemarks.Trim(), 1000, "JOURNAL_REMARKS_TOO_LONG", "Nhận xét tình hình học tập không vượt quá 1000 ký tự.");
        GeneralNotes = string.IsNullOrWhiteSpace(generalNotes)
            ? null
            : Guard.AgainstExceedingLength(generalNotes.Trim(), 1000, "JOURNAL_NOTES_TOO_LONG", "Ghi chú bổ sung không vượt quá 1000 ký tự.");

        RosterCount = attendanceRecords.Count;
        PresentCount = presentCount;
        ExcusedAbsentCount = excusedCount;
        UnexcusedAbsentCount = unexcusedCount;
        AbsentCount = absentCount;
    }
}

/// <summary>
/// Per-student attendance entry within an actual teaching session ([Academic].[AttendanceRecords])
/// (SRS FR-LOG-002, FR-ATT-002, FR-ATT-003).
/// Acts as the single authoritative source of student lesson attendance; never edited when parent journal is confirmed.
/// </summary>
public sealed class AttendanceRecord : AuditableEntity, IConcurrencyTracked
{
    public Guid ElectronicClassJournalId { get; private set; }
    public Guid ActualLessonId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid StudentId { get; private set; }
    public int RosterOrderNumber { get; private set; }
    public string SnapshotStudentCode { get; private set; } = string.Empty;
    public string SnapshotStudentFullName { get; private set; } = string.Empty;
    public string SnapshotClassCode { get; private set; } = string.Empty;
    public LessonAttendanceStatus Status { get; private set; } = LessonAttendanceStatus.Present;
    public int AttendedPeriods { get; private set; }
    public int ExcusedAbsentPeriods { get; private set; }
    public int UnexcusedAbsentPeriods { get; private set; }
    public string? AbsenceReasonOrNote { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public int TotalAbsentPeriods => ExcusedAbsentPeriods + UnexcusedAbsentPeriods;

    private AttendanceRecord()
    {
    }

    public static AttendanceRecord Create(
        Guid electronicClassJournalId,
        Guid actualLessonId,
        Guid courseOfferingId,
        Guid studentId,
        int rosterOrderNumber,
        string snapshotStudentCode,
        string snapshotStudentFullName,
        string snapshotClassCode,
        int actualLessonPeriodCount,
        LessonAttendanceStatus status,
        int attendedPeriods,
        int excusedAbsentPeriods,
        int unexcusedAbsentPeriods,
        string? absenceReasonOrNote,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(electronicClassJournalId != Guid.Empty, "ATTENDANCE_JOURNAL_REQUIRED", "Bản ghi điểm danh bắt buộc gắn với Sổ đầu bài.");
        Guard.Ensure(actualLessonId != Guid.Empty, "ATTENDANCE_LESSON_REQUIRED", "Bản ghi điểm danh bắt buộc gắn với buổi học thực tế.");
        Guard.Ensure(courseOfferingId != Guid.Empty, "ATTENDANCE_OFFERING_REQUIRED", "Bản ghi điểm danh bắt buộc gắn với Học phần.");
        Guard.Ensure(studentId != Guid.Empty, "ATTENDANCE_STUDENT_REQUIRED", "Bản ghi điểm danh bắt buộc xác định Học viên.");
        Guard.Ensure(rosterOrderNumber >= 1, "ATTENDANCE_INVALID_ROSTER_ORDER", "Số thứ tự học viên phải lớn hơn hoặc bằng 1.");

        var record = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            ElectronicClassJournalId = electronicClassJournalId,
            ActualLessonId = actualLessonId,
            CourseOfferingId = courseOfferingId,
            StudentId = studentId,
            RosterOrderNumber = rosterOrderNumber,
            SnapshotStudentCode = Guard.AgainstNullOrWhiteSpace(snapshotStudentCode, "ATTENDANCE_STUDENT_CODE_REQUIRED", "Thiếu mã học viên snapshot.").Trim(),
            SnapshotStudentFullName = Guard.AgainstNullOrWhiteSpace(snapshotStudentFullName, "ATTENDANCE_STUDENT_NAME_REQUIRED", "Thiếu họ tên học viên snapshot.").Trim(),
            SnapshotClassCode = Guard.AgainstNullOrWhiteSpace(snapshotClassCode, "ATTENDANCE_CLASS_CODE_REQUIRED", "Thiếu mã lớp snapshot.").Trim()
        };

        record.ApplyAttendanceValues(
            actualLessonPeriodCount,
            status,
            attendedPeriods,
            excusedAbsentPeriods,
            unexcusedAbsentPeriods,
            absenceReasonOrNote);

        record.MarkCreated(now, actor);
        return record;
    }

    public void UpdateAttendance(
        ElectronicClassJournal parentJournal,
        int actualLessonPeriodCount,
        LessonAttendanceStatus status,
        int attendedPeriods,
        int excusedAbsentPeriods,
        int unexcusedAbsentPeriods,
        string? absenceReasonOrNote,
        DateTimeOffset now,
        string actor)
    {
        Guard.Ensure(
            parentJournal is not null && parentJournal.Id == ElectronicClassJournalId,
            "ATTENDANCE_PARENT_JOURNAL_MISMATCH",
            "Sổ đầu bài cha của bản ghi điểm danh không khớp.");

        parentJournal!.EnsureEditable();

        ApplyAttendanceValues(
            actualLessonPeriodCount,
            status,
            attendedPeriods,
            excusedAbsentPeriods,
            unexcusedAbsentPeriods,
            absenceReasonOrNote);

        MarkUpdated(now, actor);
    }

    /// <summary>
    /// Projects this per-session attendance record directly into the centralized Domain input for
    /// <see cref="AttendanceEligibilityEvaluator"/> (DEC-ADR-017, DEC-ADR-018 / BQ-3B-02).
    /// </summary>
    public TeachingSessionStudentAttendanceEntry ToEligibilitySessionEntry(bool isParentJournalConfirmed)
        => new(
            SessionId: ActualLessonId,
            CourseOfferingId: CourseOfferingId,
            StudentId: StudentId,
            SessionActualPeriods: AttendedPeriods + ExcusedAbsentPeriods + UnexcusedAbsentPeriods,
            AttendedPeriods: AttendedPeriods,
            ExcusedAbsentPeriods: ExcusedAbsentPeriods,
            UnexcusedAbsentPeriods: UnexcusedAbsentPeriods,
            IsSessionConfirmed: isParentJournalConfirmed);

    private void ApplyAttendanceValues(
        int actualLessonPeriodCount,
        LessonAttendanceStatus status,
        int attendedPeriods,
        int excusedAbsentPeriods,
        int unexcusedAbsentPeriods,
        string? absenceReasonOrNote)
    {
        Guard.Ensure(
            actualLessonPeriodCount > 0,
            "ATTENDANCE_LESSON_PERIOD_COUNT_INVALID",
            "Tổng số tiết thực tế của buổi học phải lớn hơn 0.");

        Guard.Ensure(
            attendedPeriods >= 0 && excusedAbsentPeriods >= 0 && unexcusedAbsentPeriods >= 0,
            "ATTENDANCE_NEGATIVE_PERIODS_INVALID",
            $"Số tiết có mặt/vắng của học viên '{SnapshotStudentCode}' không được nhận giá trị âm.");

        Guard.Ensure(
            attendedPeriods + excusedAbsentPeriods + unexcusedAbsentPeriods == actualLessonPeriodCount,
            "ATTENDANCE_PERIOD_SUM_MISMATCH",
            $"Học viên '{SnapshotStudentCode}': tổng số tiết có mặt ({attendedPeriods}) + vắng có lý do ({excusedAbsentPeriods}) + vắng không lý do ({unexcusedAbsentPeriods}) phải đúng bằng số tiết thực tế của buổi học ({actualLessonPeriodCount} tiết).");

        switch (status)
        {
            case LessonAttendanceStatus.Present:
                Guard.Ensure(
                    attendedPeriods == actualLessonPeriodCount && excusedAbsentPeriods == 0 && unexcusedAbsentPeriods == 0,
                    "ATTENDANCE_PRESENT_MUST_HAVE_ZERO_ABSENCE",
                    $"Học viên '{SnapshotStudentCode}' đang chọn trạng thái 'Có mặt' nên số tiết vắng phải bằng 0.");
                break;

            case LessonAttendanceStatus.ExcusedAbsence:
                Guard.Ensure(
                    excusedAbsentPeriods > 0 && unexcusedAbsentPeriods == 0,
                    "ATTENDANCE_EXCUSED_PERIODS_INVALID",
                    $"Học viên '{SnapshotStudentCode}' ở trạng thái 'Vắng có lý do' phải có số tiết vắng có lý do > 0 và 0 tiết vắng không lý do.");
                break;

            case LessonAttendanceStatus.UnexcusedAbsence:
                Guard.Ensure(
                    unexcusedAbsentPeriods > 0,
                    "ATTENDANCE_UNEXCUSED_PERIODS_INVALID",
                    $"Học viên '{SnapshotStudentCode}' ở trạng thái 'Vắng không lý do' bắt buộc phải có số tiết vắng không lý do > 0.");
                break;

            default:
                throw new DomainException("ATTENDANCE_INVALID_STATUS", "Trạng thái điểm danh buổi học không hợp lệ.");
        }

        Status = status;
        AttendedPeriods = attendedPeriods;
        ExcusedAbsentPeriods = excusedAbsentPeriods;
        UnexcusedAbsentPeriods = unexcusedAbsentPeriods;
        AbsenceReasonOrNote = string.IsNullOrWhiteSpace(absenceReasonOrNote)
            ? null
            : Guard.AgainstExceedingLength(absenceReasonOrNote.Trim(), 500, "ATTENDANCE_NOTE_TOO_LONG", "Ghi chú vắng mặt không vượt quá 500 ký tự.");
    }
}

/// <summary>
/// Immutable write-once snapshot of an ElectronicClassJournal captured upon confirmation
/// ([Academic].[ClassJournalVersionSnapshots]) (SRS FR-LOG-012).
/// Never overwritten or deleted when a journal is reopened and updated to a new version.
/// </summary>
public sealed class ClassJournalVersionSnapshot : EntityBase
{
    public Guid ElectronicClassJournalId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public int VersionNumber { get; private set; }
    public ClassJournalSnapshotStage SnapshotStage { get; private set; }
    public string SnapshotPayloadJson { get; private set; } = string.Empty;
    public DateTimeOffset CapturedAt { get; private set; }
    public string CapturedBy { get; private set; } = string.Empty;
    public Guid? CapturedByUserId { get; private set; }

    private ClassJournalVersionSnapshot()
    {
    }

    public static ClassJournalVersionSnapshot Capture(
        Guid electronicClassJournalId,
        Guid courseOfferingId,
        int versionNumber,
        ClassJournalSnapshotStage snapshotStage,
        string snapshotPayloadJson,
        DateTimeOffset capturedAt,
        string capturedBy,
        Guid? capturedByUserId)
    {
        Guard.Ensure(electronicClassJournalId != Guid.Empty, "SNAPSHOT_JOURNAL_REQUIRED", "Thiếu mã sổ đầu bài cho snapshot.");
        Guard.Ensure(courseOfferingId != Guid.Empty, "SNAPSHOT_OFFERING_REQUIRED", "Thiếu mã học phần cho snapshot.");
        Guard.Ensure(versionNumber >= 1, "SNAPSHOT_INVALID_VERSION", "Số phiên bản snapshot sổ đầu bài phải từ 1 trở lên.");

        return new ClassJournalVersionSnapshot
        {
            Id = Guid.NewGuid(),
            ElectronicClassJournalId = electronicClassJournalId,
            CourseOfferingId = courseOfferingId,
            VersionNumber = versionNumber,
            SnapshotStage = snapshotStage,
            SnapshotPayloadJson = Guard.AgainstNullOrWhiteSpace(snapshotPayloadJson, "SNAPSHOT_PAYLOAD_REQUIRED", "Dữ liệu snapshot sổ đầu bài không được để trống."),
            CapturedAt = capturedAt,
            CapturedBy = Guard.AgainstNullOrWhiteSpace(capturedBy, "SNAPSHOT_ACTOR_REQUIRED", "Thiếu người thực hiện chụp snapshot sổ đầu bài."),
            CapturedByUserId = capturedByUserId
        };
    }
}

/// <summary>
/// Immutable append-only confirmation, verification, reopen, and post-reopen edit event log
/// ([Academic].[ClassJournalConfirmationEvents]) (SRS FR-LOG-011, FR-LOG-012).
/// </summary>
public sealed class ClassJournalConfirmationEvent : EntityBase
{
    public Guid ElectronicClassJournalId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public ClassJournalEventType EventType { get; private set; }
    public int VersionNumber { get; private set; }
    public ClassJournalStatus? FromStatus { get; private set; }
    public ClassJournalStatus ToStatus { get; private set; }
    public string? ReasonOrNote { get; private set; }
    public string? BeforeSummaryJson { get; private set; }
    public string? AfterSummaryJson { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public string ActorUserName { get; private set; } = string.Empty;
    public Guid? ActorUserId { get; private set; }

    private ClassJournalConfirmationEvent()
    {
    }

    public static ClassJournalConfirmationEvent Record(
        Guid electronicClassJournalId,
        Guid courseOfferingId,
        ClassJournalEventType eventType,
        int versionNumber,
        ClassJournalStatus? fromStatus,
        ClassJournalStatus toStatus,
        string? reasonOrNote,
        string? beforeSummaryJson,
        string? afterSummaryJson,
        DateTimeOffset occurredAt,
        string actorUserName,
        Guid? actorUserId)
    {
        Guard.Ensure(electronicClassJournalId != Guid.Empty, "EVENT_JOURNAL_REQUIRED", "Thiếu mã sổ đầu bài.");
        Guard.Ensure(courseOfferingId != Guid.Empty, "EVENT_OFFERING_REQUIRED", "Thiếu mã học phần.");
        Guard.Ensure(versionNumber >= 1, "EVENT_INVALID_VERSION", "Số phiên bản lịch sử sổ đầu bài không hợp lệ.");

        return new ClassJournalConfirmationEvent
        {
            Id = Guid.NewGuid(),
            ElectronicClassJournalId = electronicClassJournalId,
            CourseOfferingId = courseOfferingId,
            EventType = eventType,
            VersionNumber = versionNumber,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            ReasonOrNote = string.IsNullOrWhiteSpace(reasonOrNote) ? null : reasonOrNote.Trim(),
            BeforeSummaryJson = string.IsNullOrWhiteSpace(beforeSummaryJson) ? null : beforeSummaryJson,
            AfterSummaryJson = string.IsNullOrWhiteSpace(afterSummaryJson) ? null : afterSummaryJson,
            OccurredAt = occurredAt,
            ActorUserName = Guard.AgainstNullOrWhiteSpace(actorUserName, "EVENT_ACTOR_REQUIRED", "Thiếu người thực hiện sự kiện sổ đầu bài."),
            ActorUserId = actorUserId
        };
    }
}
