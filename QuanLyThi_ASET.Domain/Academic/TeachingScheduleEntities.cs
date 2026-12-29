using System.Text.RegularExpressions;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Pure domain value object summarizing planned vs. actual vs. remaining teaching periods
/// for a Course Offering without adding credit/hour columns to Subject or CourseOffering (FR-TT-006, FR-TT-007, DEC-ADR-016).
/// </summary>
public sealed record CoursePeriodProgressSummary(
    int? TargetPlannedPeriods,
    int ScheduledPlannedPeriods,
    int EffectivePlannedPeriods,
    int ConfirmedActualPeriods,
    int UnconfirmedDraftActualPeriods,
    int RemainingPeriods,
    int UnscheduledPeriods,
    decimal CompletionPercentage)
{
    public static CoursePeriodProgressSummary Calculate(
        int? targetPlannedPeriods,
        int scheduledPlannedPeriods,
        int confirmedActualPeriods,
        int unconfirmedDraftActualPeriods = 0)
    {
        var safeScheduled = Math.Max(0, scheduledPlannedPeriods);
        var safeConfirmed = Math.Max(0, confirmedActualPeriods);
        var safeDraft = Math.Max(0, unconfirmedDraftActualPeriods);

        var effectivePlanned = targetPlannedPeriods is > 0
            ? targetPlannedPeriods.Value
            : safeScheduled;

        var remaining = Math.Max(0, effectivePlanned - safeConfirmed);
        var unscheduled = targetPlannedPeriods is > 0
            ? Math.Max(0, targetPlannedPeriods.Value - safeScheduled)
            : 0;

        var pct = effectivePlanned > 0
            ? Math.Round((decimal)safeConfirmed * 100m / effectivePlanned, 1, MidpointRounding.AwayFromZero)
            : 0m;

        return new CoursePeriodProgressSummary(
            TargetPlannedPeriods: targetPlannedPeriods,
            ScheduledPlannedPeriods: safeScheduled,
            EffectivePlannedPeriods: effectivePlanned,
            ConfirmedActualPeriods: safeConfirmed,
            UnconfirmedDraftActualPeriods: safeDraft,
            RemainingPeriods: remaining,
            UnscheduledPeriods: unscheduled,
            CompletionPercentage: pct);
    }
}

/// <summary>
/// Teaching Schedule aggregate root ([Academic].[TeachingSchedules]) owning the planned timetable
/// for a specific Course Offering (SRS FR-TT-001..009).
/// Strictly separated from actual lesson execution and Electronic Class Journals (FR-TT-009).
/// </summary>
public sealed class TeachingSchedule : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public Guid CourseOfferingId { get; private set; }
    public Guid SemesterId { get; private set; }
    public Guid ClassId { get; private set; }
    public TeachingScheduleStatus Status { get; private set; } = TeachingScheduleStatus.Draft;
    public int? TargetPlannedPeriods { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }
    public string? PublishedBy { get; private set; }
    public string? Notes { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private TeachingSchedule()
    {
    }

    public static TeachingSchedule Create(
        Guid courseOfferingId,
        Guid semesterId,
        Guid classId,
        int? targetPlannedPeriods,
        string? notes,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        Guard.Ensure(courseOfferingId != Guid.Empty, "SCHEDULE_OFFERING_REQUIRED", "Bắt buộc xác định Học phần cho thời khóa biểu.");
        Guard.Ensure(semesterId != Guid.Empty, "SCHEDULE_SEMESTER_REQUIRED", "Bắt buộc xác định Học kỳ cho thời khóa biểu.");
        Guard.Ensure(classId != Guid.Empty, "SCHEDULE_CLASS_REQUIRED", "Bắt buộc xác định Lớp học cho thời khóa biểu.");
        ValidateTargetPlannedPeriods(targetPlannedPeriods);

        var schedule = new TeachingSchedule
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            CourseOfferingId = courseOfferingId,
            SemesterId = semesterId,
            ClassId = classId,
            Status = TeachingScheduleStatus.Draft,
            TargetPlannedPeriods = targetPlannedPeriods,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };

        schedule.MarkCreated(now, actor);
        return schedule;
    }

    public void UpdatePlanHeader(
        int? targetPlannedPeriods,
        string? notes,
        DateTimeOffset now,
        string? actor)
    {
        EnsureEditable();
        ValidateTargetPlannedPeriods(targetPlannedPeriods);

        TargetPlannedPeriods = targetPlannedPeriods;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        MarkUpdated(now, actor);
    }

    public void Publish(DateTimeOffset now, string actor)
    {
        EnsureEditable();
        var cleanActor = Guard.AgainstNullOrWhiteSpace(actor, "SCHEDULE_ACTOR_REQUIRED", "Thiếu thông tin người công bố thời khóa biểu.");

        Status = TeachingScheduleStatus.Published;
        PublishedAt = now;
        PublishedBy = cleanActor;
        MarkUpdated(now, cleanActor);
    }

    public void Archive(DateTimeOffset now, string? actor)
    {
        Status = TeachingScheduleStatus.Archived;
        MarkUpdated(now, actor);
    }

    public void EnsureEditable()
    {
        Guard.Ensure(
            Status != TeachingScheduleStatus.Archived,
            "SCHEDULE_ARCHIVED_IMMUTABLE",
            "Thời khóa biểu của học phần đã lưu trữ, không thể chỉnh sửa.");
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
        Guard.Ensure(
            Status == TeachingScheduleStatus.Draft,
            "SCHEDULE_DELETE_ONLY_IN_DRAFT",
            "Chỉ được phép xóa mềm kế hoạch thời khóa biểu khi còn ở trạng thái Bản nháp.");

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

    private static void ValidateTargetPlannedPeriods(int? targetPlannedPeriods)
    {
        if (targetPlannedPeriods.HasValue)
        {
            Guard.Ensure(
                targetPlannedPeriods.Value is >= 1 and <= 500,
                "SCHEDULE_INVALID_TARGET_PERIODS",
                "Định mức tổng số tiết kế hoạch của học phần phải nằm trong khoảng từ 1 đến 500 tiết.");
        }
    }
}

/// <summary>
/// A single planned lesson slot on a Teaching Schedule ([Academic].[ScheduledLessons]) (SRS FR-TT-002..009).
/// Represents ONLY planned/scheduled intent; actual lesson execution lives separately in ActualLesson (Slice 3B).
/// </summary>
public sealed partial class ScheduledLesson : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public const int DefaultMaxPeriodsPerDay = 16;

    public Guid TeachingScheduleId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid ClassId { get; private set; }
    public DateOnly LessonDate { get; private set; }
    public int StartPeriod { get; private set; }
    public int EndPeriod { get; private set; }
    public int PeriodCount { get; private set; }
    public ScheduledLessonKind LessonKind { get; private set; } = ScheduledLessonKind.Regular;
    public ScheduledLessonStatus Status { get; private set; } = ScheduledLessonStatus.Scheduled;
    public Guid? ReferenceScheduledLessonId { get; private set; }
    public Guid MainLecturerId { get; private set; }
    public string RoomOrLocationName { get; private set; } = string.Empty;
    public string? NormalizedLocationKey { get; private set; }
    public string PlannedContent { get; private set; } = string.Empty;
    public bool IsAuthorizedAssignmentOverride { get; private set; }
    public string? AssignmentOverrideReason { get; private set; }
    public string? CancellationOrChangeReason { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    /// <summary>
    /// True when this slot actively occupies time/room/lecturer capacity and counts toward planned periods.
    /// Cancelled or RescheduledOut slots are preserved for historical trace without blocking new bookings.
    /// </summary>
    public bool IsEffectiveSlot =>
        !IsDeleted && Status is ScheduledLessonStatus.Draft or ScheduledLessonStatus.Scheduled;

    private ScheduledLesson()
    {
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    /// <summary>
    /// Normalizes a room/location display string into a deterministic conflict-detection key (FR-TT-005, DEC-ADR-016).
    /// Collapses whitespace and removes spaces after '.' or '-' so "p. 101", "P.101", and " P. 101 " produce "P.101".
    /// </summary>
    public static string? NormalizeLocationKey(string? rawRoomOrLocation)
    {
        if (string.IsNullOrWhiteSpace(rawRoomOrLocation))
        {
            return null;
        }

        var collapsed = MultiSpaceRegex().Replace(rawRoomOrLocation.Trim(), " ").ToUpperInvariant();
        collapsed = collapsed
            .Replace(". ", ".", StringComparison.Ordinal)
            .Replace(" .", ".", StringComparison.Ordinal)
            .Replace("- ", "-", StringComparison.Ordinal)
            .Replace(" -", "-", StringComparison.Ordinal);

        return collapsed.Length > 80 ? collapsed[..80] : collapsed;
    }

    /// <summary>
    /// Pure interval overlap check for two period ranges [startA, endA] and [startB, endB].
    /// </summary>
    public static bool DoPeriodRangesOverlap(int startA, int endA, int startB, int endB)
        => startA <= endB && startB <= endA;

    public bool OverlapsWith(DateOnly candidateDate, int candidateStartPeriod, int candidateEndPeriod)
        => IsEffectiveSlot
           && LessonDate == candidateDate
           && DoPeriodRangesOverlap(StartPeriod, EndPeriod, candidateStartPeriod, candidateEndPeriod);

    /// <summary>
    /// Enforces FR-TT-003: Lecturers assigned to a scheduled lesson must either belong to the CourseOffering's
    /// active assigned lecturers, OR be explicitly flagged as an authorized change/substitute with a mandatory reason.
    /// </summary>
    public static void ValidateLecturerAssignmentAgainstOffering(
        Guid mainLecturerId,
        IReadOnlyCollection<Guid> supportingLecturerIds,
        IReadOnlySet<Guid> activeOfferingLecturerIds,
        bool isAuthorizedOverride,
        string? overrideReason)
    {
        Guard.Ensure(mainLecturerId != Guid.Empty, "LESSON_MAIN_LECTURER_REQUIRED", "Buổi học dự kiến bắt buộc phải có 1 Giảng viên chính (FR-TT-002).");

        Guard.Ensure(
            !supportingLecturerIds.Contains(mainLecturerId),
            "LESSON_MAIN_DUPLICATED_IN_SUPPORTING",
            "Giảng viên chính không được trùng trong danh sách Giảng viên hỗ trợ của cùng buổi học.");

        var hasOutsideLecturer = !activeOfferingLecturerIds.Contains(mainLecturerId)
                                 || supportingLecturerIds.Any(id => !activeOfferingLecturerIds.Contains(id));

        if (hasOutsideLecturer)
        {
            Guard.Ensure(
                isAuthorizedOverride && !string.IsNullOrWhiteSpace(overrideReason),
                "LESSON_UNAUTHORIZED_LECTURER_OVERRIDE",
                "Giảng viên được chọn không nằm trong phân công mặc định của Học phần. Bắt buộc xác nhận điều động/dạy thay có thẩm quyền và nhập rõ lý do (FR-TT-003).");
        }
    }

    public static ScheduledLesson Create(
        Guid teachingScheduleId,
        Guid courseOfferingId,
        Guid classId,
        DateOnly lessonDate,
        int startPeriod,
        int endPeriod,
        ScheduledLessonKind lessonKind,
        ScheduledLessonStatus initialStatus,
        Guid mainLecturerId,
        string roomOrLocationName,
        string plannedContent,
        bool isAuthorizedAssignmentOverride,
        string? assignmentOverrideReason,
        Guid? referenceScheduledLessonId,
        string? changeOrMakeUpReason,
        DateTimeOffset now,
        string? actor,
        int maxPeriodsPerDay = DefaultMaxPeriodsPerDay,
        Guid? explicitId = null)
    {
        Guard.Ensure(teachingScheduleId != Guid.Empty, "LESSON_SCHEDULE_REQUIRED", "Bắt buộc gắn buổi học với Thời khóa biểu học phần.");
        Guard.Ensure(courseOfferingId != Guid.Empty, "LESSON_OFFERING_REQUIRED", "Bắt buộc gắn buổi học với Học phần.");
        Guard.Ensure(classId != Guid.Empty, "LESSON_CLASS_REQUIRED", "Bắt buộc xác định Lớp của buổi học.");
        Guard.Ensure(mainLecturerId != Guid.Empty, "LESSON_MAIN_LECTURER_REQUIRED", "Bắt buộc chọn Giảng viên chính cho buổi học.");

        ValidatePeriodBounds(startPeriod, endPeriod, maxPeriodsPerDay);

        var cleanRoom = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(roomOrLocationName, "LESSON_ROOM_REQUIRED", "Phòng học hoặc địa điểm học không được để trống (FR-TT-002)."),
            200,
            "LESSON_ROOM_TOO_LONG",
            "Tên phòng/địa điểm học không vượt quá 200 ký tự.");

        var cleanContent = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(plannedContent, "LESSON_CONTENT_REQUIRED", "Nội dung dự kiến của buổi học không được để trống (FR-TT-002)."),
            1000,
            "LESSON_CONTENT_TOO_LONG",
            "Nội dung dự kiến không vượt quá 1000 ký tự.");

        if (isAuthorizedAssignmentOverride)
        {
            Guard.AgainstNullOrWhiteSpace(
                assignmentOverrideReason,
                "LESSON_OVERRIDE_REASON_REQUIRED",
                "Bắt buộc nhập lý do khi phân công giảng viên ngoài danh sách mặc định của Học phần (FR-TT-003).");
        }

        if (lessonKind is ScheduledLessonKind.MakeUp or ScheduledLessonKind.Substitute or ScheduledLessonKind.Rescheduled)
        {
            Guard.AgainstNullOrWhiteSpace(
                changeOrMakeUpReason,
                "LESSON_SPECIAL_KIND_REASON_REQUIRED",
                "Lịch học bù, dạy thay hoặc dời lịch bắt buộc phải có lý do ghi nhận (FR-TT-004, FR-TT-008).");
        }

        var lesson = new ScheduledLesson
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            TeachingScheduleId = teachingScheduleId,
            CourseOfferingId = courseOfferingId,
            ClassId = classId,
            LessonDate = lessonDate,
            StartPeriod = startPeriod,
            EndPeriod = endPeriod,
            PeriodCount = endPeriod - startPeriod + 1,
            LessonKind = lessonKind,
            Status = initialStatus,
            ReferenceScheduledLessonId = referenceScheduledLessonId is { } refId && refId != Guid.Empty ? refId : null,
            MainLecturerId = mainLecturerId,
            RoomOrLocationName = cleanRoom,
            NormalizedLocationKey = NormalizeLocationKey(cleanRoom),
            PlannedContent = cleanContent,
            IsAuthorizedAssignmentOverride = isAuthorizedAssignmentOverride,
            AssignmentOverrideReason = string.IsNullOrWhiteSpace(assignmentOverrideReason) ? null : assignmentOverrideReason.Trim(),
            CancellationOrChangeReason = string.IsNullOrWhiteSpace(changeOrMakeUpReason) ? null : changeOrMakeUpReason.Trim()
        };

        lesson.MarkCreated(now, actor);
        return lesson;
    }

    public void AdjustLesson(
        DateOnly newDate,
        int newStartPeriod,
        int newEndPeriod,
        ScheduledLessonKind updatedKind,
        Guid newMainLecturerId,
        string newRoomOrLocationName,
        string newPlannedContent,
        bool isAuthorizedAssignmentOverride,
        string? assignmentOverrideReason,
        string changeReason,
        DateTimeOffset now,
        string actor,
        int maxPeriodsPerDay = DefaultMaxPeriodsPerDay)
    {
        EnsureCanModifyActiveSlot();
        Guard.Ensure(newMainLecturerId != Guid.Empty, "LESSON_MAIN_LECTURER_REQUIRED", "Bắt buộc chọn Giảng viên chính cho buổi học.");
        ValidatePeriodBounds(newStartPeriod, newEndPeriod, maxPeriodsPerDay);

        var cleanActor = Guard.AgainstNullOrWhiteSpace(actor, "LESSON_ACTOR_REQUIRED", "Thiếu người thực hiện điều chỉnh lịch.");
        var cleanReason = Guard.AgainstNullOrWhiteSpace(changeReason, "LESSON_CHANGE_REASON_REQUIRED", "Bắt buộc nhập lý do khi điều chỉnh lịch giảng dạy (FR-TT-008).");
        var cleanRoom = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(newRoomOrLocationName, "LESSON_ROOM_REQUIRED", "Phòng/địa điểm học không được để trống."),
            200,
            "LESSON_ROOM_TOO_LONG",
            "Tên phòng/địa điểm học không vượt quá 200 ký tự.");
        var cleanContent = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(newPlannedContent, "LESSON_CONTENT_REQUIRED", "Nội dung dự kiến không được để trống."),
            1000,
            "LESSON_CONTENT_TOO_LONG",
            "Nội dung dự kiến không vượt quá 1000 ký tự.");

        if (isAuthorizedAssignmentOverride)
        {
            Guard.AgainstNullOrWhiteSpace(
                assignmentOverrideReason,
                "LESSON_OVERRIDE_REASON_REQUIRED",
                "Bắt buộc nhập lý do phân công giảng viên ngoài danh sách Học phần.");
        }

        LessonDate = newDate;
        StartPeriod = newStartPeriod;
        EndPeriod = newEndPeriod;
        PeriodCount = newEndPeriod - newStartPeriod + 1;
        LessonKind = updatedKind;
        MainLecturerId = newMainLecturerId;
        RoomOrLocationName = cleanRoom;
        NormalizedLocationKey = NormalizeLocationKey(cleanRoom);
        PlannedContent = cleanContent;
        IsAuthorizedAssignmentOverride = isAuthorizedAssignmentOverride;
        AssignmentOverrideReason = string.IsNullOrWhiteSpace(assignmentOverrideReason) ? null : assignmentOverrideReason.Trim();
        CancellationOrChangeReason = cleanReason;
        MarkUpdated(now, cleanActor);
    }

    public void CancelLesson(DateTimeOffset now, string actor, string reason)
    {
        EnsureCanModifyActiveSlot();
        var cleanActor = Guard.AgainstNullOrWhiteSpace(actor, "LESSON_ACTOR_REQUIRED", "Thiếu người thực hiện hủy buổi học.");
        var cleanReason = Guard.AgainstNullOrWhiteSpace(reason, "LESSON_CANCEL_REASON_REQUIRED", "Bắt buộc nhập lý do khi báo nghỉ / hủy buổi học (FR-TT-004, FR-TT-008).");

        Status = ScheduledLessonStatus.Cancelled;
        CancellationOrChangeReason = cleanReason;
        MarkUpdated(now, cleanActor);
    }

    public void MarkRescheduledOut(DateTimeOffset now, string actor, string reason)
    {
        EnsureCanModifyActiveSlot();
        var cleanActor = Guard.AgainstNullOrWhiteSpace(actor, "LESSON_ACTOR_REQUIRED", "Thiếu người thực hiện chuyển lịch.");
        var cleanReason = Guard.AgainstNullOrWhiteSpace(reason, "LESSON_RESCHEDULE_REASON_REQUIRED", "Bắt buộc nhập lý do khi chuyển buổi học sang lịch bù/mới.");

        Status = ScheduledLessonStatus.RescheduledOut;
        CancellationOrChangeReason = cleanReason;
        MarkUpdated(now, cleanActor);
    }

    public void PromoteDraftToScheduled(DateTimeOffset now, string? actor)
    {
        if (Status == ScheduledLessonStatus.Draft)
        {
            Status = ScheduledLessonStatus.Scheduled;
            MarkUpdated(now, actor);
        }
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
        Guard.Ensure(
            Status == ScheduledLessonStatus.Draft,
            "LESSON_DELETE_ONLY_IN_DRAFT",
            "Chỉ được phép xóa mềm buổi học khi còn ở trạng thái Dự thảo (Draft). Buổi học đã xếp/công bố phải thực hiện Hủy buổi (Cancelled) kèm lý do để bảo toàn lịch sử (FR-TT-008).");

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

    private void EnsureCanModifyActiveSlot()
    {
        Guard.Ensure(
            Status is ScheduledLessonStatus.Draft or ScheduledLessonStatus.Scheduled,
            "LESSON_ALREADY_INACTIVE",
            $"Buổi học đang ở trạng thái '{Status.ToVietnamese()}', không thể tiếp tục chỉnh sửa hoặc hủy lại.");
    }

    private static void ValidatePeriodBounds(int startPeriod, int endPeriod, int maxPeriodsPerDay)
    {
        var effectiveMax = maxPeriodsPerDay >= 4 ? maxPeriodsPerDay : DefaultMaxPeriodsPerDay;

        Guard.Ensure(
            startPeriod >= 1 && startPeriod <= effectiveMax,
            "LESSON_INVALID_START_PERIOD",
            $"Tiết bắt đầu phải nằm trong khoảng từ tiết 1 đến tiết {effectiveMax}.");

        Guard.Ensure(
            endPeriod >= startPeriod && endPeriod <= effectiveMax,
            "LESSON_INVALID_END_PERIOD",
            $"Tiết kết thúc phải lớn hơn hoặc bằng tiết bắt đầu ({startPeriod}) và không vượt quá tiết {effectiveMax}.");
    }
}

/// <summary>
/// Lecturer assignment on a specific ScheduledLesson ([Academic].[ScheduledLessonLecturers]) (SRS FR-TT-002, FR-TT-003).
/// Supports 1 Main Lecturer + 0..N Supporting Lecturers per lesson slot.
/// </summary>
public sealed class ScheduledLessonLecturer : EntityBase
{
    public Guid ScheduledLessonId { get; private set; }
    public Guid LecturerId { get; private set; }
    public LecturerAssignmentRole Role { get; private set; }

    private ScheduledLessonLecturer()
    {
    }

    public static ScheduledLessonLecturer Create(
        Guid scheduledLessonId,
        Guid lecturerId,
        LecturerAssignmentRole role)
    {
        Guard.Ensure(scheduledLessonId != Guid.Empty, "LESSON_LECTURER_LESSON_REQUIRED", "Mã buổi học dự kiến không hợp lệ.");
        Guard.Ensure(lecturerId != Guid.Empty, "LESSON_LECTURER_REQUIRED", "Mã giảng viên phân công buổi học không hợp lệ.");

        return new ScheduledLessonLecturer
        {
            Id = Guid.NewGuid(),
            ScheduledLessonId = scheduledLessonId,
            LecturerId = lecturerId,
            Role = role
        };
    }
}

/// <summary>
/// Immutable append-only history of every creation, modification, room/lecturer change, cancellation,
/// or make-up scheduling on a Teaching Schedule ([Academic].[ScheduleChangeHistories]) (SRS FR-TT-008).
/// Captures before/after lesson state AND the exact snapshot of affected class & active students at change time.
/// </summary>
public sealed class ScheduleChangeHistory : EntityBase
{
    public Guid TeachingScheduleId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid? ScheduledLessonId { get; private set; }
    public Guid? RelatedScheduledLessonId { get; private set; }
    public ScheduleChangeType ChangeType { get; private set; }
    public string? BeforeSnapshotJson { get; private set; }
    public string AfterSnapshotJson { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public Guid AffectedClassId { get; private set; }
    public string AffectedClassCode { get; private set; } = string.Empty;
    public int AffectedStudentCount { get; private set; }
    public string AffectedStudentsSnapshotJson { get; private set; } = "[]";
    public DateTimeOffset ChangedAt { get; private set; }
    public string ChangedBy { get; private set; } = string.Empty;
    public Guid? ChangedByUserId { get; private set; }

    private ScheduleChangeHistory()
    {
    }

    public static ScheduleChangeHistory Record(
        Guid teachingScheduleId,
        Guid courseOfferingId,
        Guid? scheduledLessonId,
        Guid? relatedScheduledLessonId,
        ScheduleChangeType changeType,
        string? beforeSnapshotJson,
        string afterSnapshotJson,
        string reason,
        Guid affectedClassId,
        string affectedClassCode,
        int affectedStudentCount,
        string affectedStudentsSnapshotJson,
        DateTimeOffset changedAt,
        string changedBy,
        Guid? changedByUserId)
    {
        Guard.Ensure(teachingScheduleId != Guid.Empty, "HISTORY_SCHEDULE_REQUIRED", "Thiếu mã thời khóa biểu.");
        Guard.Ensure(courseOfferingId != Guid.Empty, "HISTORY_OFFERING_REQUIRED", "Thiếu mã học phần.");
        Guard.Ensure(affectedClassId != Guid.Empty, "HISTORY_CLASS_REQUIRED", "Thiếu mã lớp chịu ảnh hưởng.");

        var cleanAfter = Guard.AgainstNullOrWhiteSpace(afterSnapshotJson, "HISTORY_AFTER_REQUIRED", "Thiếu dữ liệu trạng thái mới của lịch.");
        var cleanReason = Guard.AgainstNullOrWhiteSpace(reason, "HISTORY_REASON_REQUIRED", "Lý do thay đổi thời khóa biểu không được để trống (FR-TT-008).");
        var cleanClassCode = Guard.AgainstNullOrWhiteSpace(affectedClassCode, "HISTORY_CLASS_CODE_REQUIRED", "Thiếu mã hiển thị lớp chịu ảnh hưởng.");
        var cleanActor = Guard.AgainstNullOrWhiteSpace(changedBy, "HISTORY_ACTOR_REQUIRED", "Thiếu người thực hiện thay đổi lịch.");

        return new ScheduleChangeHistory
        {
            Id = Guid.NewGuid(),
            TeachingScheduleId = teachingScheduleId,
            CourseOfferingId = courseOfferingId,
            ScheduledLessonId = scheduledLessonId,
            RelatedScheduledLessonId = relatedScheduledLessonId,
            ChangeType = changeType,
            BeforeSnapshotJson = string.IsNullOrWhiteSpace(beforeSnapshotJson) ? null : beforeSnapshotJson,
            AfterSnapshotJson = cleanAfter,
            Reason = cleanReason,
            AffectedClassId = affectedClassId,
            AffectedClassCode = cleanClassCode.Trim(),
            AffectedStudentCount = Math.Max(0, affectedStudentCount),
            AffectedStudentsSnapshotJson = string.IsNullOrWhiteSpace(affectedStudentsSnapshotJson) ? "[]" : affectedStudentsSnapshotJson,
            ChangedAt = changedAt,
            ChangedBy = cleanActor,
            ChangedByUserId = changedByUserId
        };
    }
}
