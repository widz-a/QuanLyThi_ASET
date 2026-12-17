using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Course Offering ([Academic].[CourseOfferings]) – one instance of opening a Subject for a specific Class
/// in a Semester, owning an isolated Roster Snapshot and Lecturer Assignments (SRS FR-ACA-001..009).
/// </summary>
public sealed class CourseOffering : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string Code { get; private set; } = string.Empty;
    public Guid SemesterId { get; private set; }
    public Guid SubjectId { get; private set; }
    public Guid ClassId { get; private set; }
    public bool HasPractice { get; private set; }
    public CourseOfferingStatus Status { get; private set; } = CourseOfferingStatus.Draft;
    public DateTimeOffset? OpenedAt { get; private set; }
    public string? OpenedBy { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public string? Notes { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private CourseOffering()
    {
    }

    public static string GenerateCode(string subjectCode, string semesterCode, string classCode)
        => $"HP-{subjectCode.Trim().ToUpperInvariant()}-{semesterCode.Trim().ToUpperInvariant()}-{classCode.Trim().ToUpperInvariant()}";

    public static CourseOffering Create(
        string code,
        Guid semesterId,
        Guid subjectId,
        Guid classId,
        bool hasPractice,
        bool openImmediately,
        string? notes,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        Guard.Ensure(semesterId != Guid.Empty, "OFFERING_SEMESTER_REQUIRED", "Bắt buộc chọn Học kỳ mở học phần.");
        Guard.Ensure(subjectId != Guid.Empty, "OFFERING_SUBJECT_REQUIRED", "Bắt buộc chọn Môn học.");
        Guard.Ensure(classId != Guid.Empty, "OFFERING_CLASS_REQUIRED", "Bắt buộc chọn Lớp (PLATOON hoặc CUSTOM) mở học phần.");

        var cleanCode = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(code, "OFFERING_CODE_REQUIRED", "Mã học phần không được để trống.").ToUpperInvariant(),
            80,
            "OFFERING_CODE_TOO_LONG",
            "Mã học phần không vượt quá 80 ký tự.");

        var offering = new CourseOffering
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            Code = cleanCode,
            SemesterId = semesterId,
            SubjectId = subjectId,
            ClassId = classId,
            HasPractice = hasPractice,
            Status = openImmediately ? CourseOfferingStatus.Open : CourseOfferingStatus.Draft,
            OpenedAt = openImmediately ? now : null,
            OpenedBy = openImmediately ? actor : null,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };

        offering.MarkCreated(now, actor);
        return offering;
    }

    public void UpdateConfiguration(bool hasPractice, string? notes, DateTimeOffset now, string? actor)
    {
        EnsureNotClosed();

        if (HasPractice != hasPractice)
        {
            Guard.Ensure(
                Status is CourseOfferingStatus.Draft or CourseOfferingStatus.Open,
                "OFFERING_PRACTICE_FLAG_LOCKED",
                "Chỉ được phép thay đổi cấu hình có điểm Thực hành (TH) khi học phần đang ở trạng thái Bản nháp (DRAFT) hoặc Đang mở (OPEN).");
            HasPractice = hasPractice;
        }

        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        MarkUpdated(now, actor);
    }

    public void TransitionTo(
        CourseOfferingStatus targetStatus,
        int activeMainLecturersCount,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(
            targetStatus != Status,
            "OFFERING_STATUS_UNCHANGED",
            "Trạng thái học phần mới trùng với trạng thái hiện tại.");

        // 08_OPEN_DECISIONS.md L28: Closed Course Offerings cannot be reopened by default
        EnsureNotClosed();

        var validTransition = (Status, targetStatus) switch
        {
            (CourseOfferingStatus.Draft, CourseOfferingStatus.Open) => true,
            (CourseOfferingStatus.Open, CourseOfferingStatus.Teaching) => true,
            (CourseOfferingStatus.Teaching, CourseOfferingStatus.Examination) => true,
            (CourseOfferingStatus.Open, CourseOfferingStatus.Examination) => true,
            (CourseOfferingStatus.Examination, CourseOfferingStatus.Finalizing) => true,
            (CourseOfferingStatus.Teaching, CourseOfferingStatus.Finalizing) => true,
            (CourseOfferingStatus.Finalizing, CourseOfferingStatus.Completed) => true,
            (CourseOfferingStatus.Completed, CourseOfferingStatus.Finalizing) => true, // Allowed when QLĐT unlocks grade sheet
            (CourseOfferingStatus.Completed, CourseOfferingStatus.Closed) => true,
            _ => false
        };

        Guard.Ensure(
            validTransition,
            "OFFERING_INVALID_STATUS_TRANSITION",
            $"Không thể chuyển trạng thái học phần từ '{Status.ToVietnamese()}' sang '{targetStatus.ToVietnamese()}'.");

        if (targetStatus != CourseOfferingStatus.Draft)
        {
            Guard.Ensure(
                activeMainLecturersCount == 1,
                "OFFERING_MAIN_LECTURER_REQUIRED",
                "Học phần bắt buộc phải có đúng 1 Giảng viên chính trước khi mở và triển khai (FR-ACA-003).");
        }

        Status = targetStatus;

        if (targetStatus == CourseOfferingStatus.Open && OpenedAt is null)
        {
            OpenedAt = now;
            OpenedBy = actor;
        }
        else if (targetStatus == CourseOfferingStatus.Completed)
        {
            CompletedAt = now;
        }
        else if (targetStatus == CourseOfferingStatus.Closed)
        {
            ClosedAt = now;
        }

        MarkUpdated(now, actor);
    }

    public void EnsureRosterEditable()
    {
        EnsureNotClosed();
        Guard.Ensure(
            Status is not CourseOfferingStatus.Completed,
            "OFFERING_ROSTER_LOCKED_COMPLETED",
            "Học phần đã công bố điểm chính thức (COMPLETED). Không thể thêm/rút roster nếu chưa chuyển về trạng thái hoàn thiện điểm.");
    }

    public void EnsureLecturersEditable()
    {
        EnsureNotClosed();
        Guard.Ensure(
            Status is not CourseOfferingStatus.Completed,
            "OFFERING_LECTURERS_LOCKED",
            "Không thể thay đổi phân công giảng viên của học phần đã hoàn thành/đã đóng.");
    }

    public void EnsureNotClosed()
    {
        Guard.Ensure(
            Status != CourseOfferingStatus.Closed,
            "COURSE_OFFERING_CLOSED_IMMUTABLE",
            "Học phần đã đóng (CLOSED), không cho phép chỉnh sửa hoặc mở lại thao tác thông thường (08_OPEN_DECISIONS).");
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
        Guard.Ensure(
            Status == CourseOfferingStatus.Draft,
            "OFFERING_DELETE_ONLY_IN_DRAFT",
            "Chỉ được phép xóa mềm học phần khi còn ở trạng thái Bản nháp (DRAFT). Dữ liệu học thuật đã mở không được xóa (SRS mục 4.10).");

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
/// Lecturer assignment on a Course Offering ([Academic].[CourseOfferingLecturers]) (SRS FR-ACA-003).
/// Enforces 1 Main Lecturer + N Supporting Lecturers while keeping historical removals intact.
/// </summary>
public sealed class CourseOfferingLecturer : EntityBase
{
    public Guid CourseOfferingId { get; private set; }
    public Guid LecturerId { get; private set; }
    public LecturerAssignmentRole Role { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset AssignedAt { get; private set; }
    public string AssignedBy { get; private set; } = string.Empty;
    public DateTimeOffset? RemovedAt { get; private set; }
    public string? RemovedBy { get; private set; }
    public string? RemoveReason { get; private set; }

    private CourseOfferingLecturer()
    {
    }

    public static CourseOfferingLecturer Assign(
        Guid courseOfferingId,
        Guid lecturerId,
        LecturerAssignmentRole role,
        DateTimeOffset now,
        string assignedBy)
    {
        Guard.Ensure(courseOfferingId != Guid.Empty, "OFFERING_LECTURER_COURSE_REQUIRED", "Mã học phần không hợp lệ.");
        Guard.Ensure(lecturerId != Guid.Empty, "OFFERING_LECTURER_REQUIRED", "Mã giảng viên không hợp lệ.");

        return new CourseOfferingLecturer
        {
            Id = Guid.NewGuid(),
            CourseOfferingId = courseOfferingId,
            LecturerId = lecturerId,
            Role = role,
            IsActive = true,
            AssignedAt = now,
            AssignedBy = Guard.AgainstNullOrWhiteSpace(assignedBy, "OFFERING_LECTURER_ACTOR_REQUIRED", "Thiếu người phân công giảng viên.")
        };
    }

    public void RemoveAssignment(DateTimeOffset now, string removedBy, string reason)
    {
        if (!IsActive)
        {
            return;
        }

        var cleanActor = Guard.AgainstNullOrWhiteSpace(removedBy, "OFFERING_LECTURER_ACTOR_REQUIRED", "Thiếu người gỡ phân công.");
        var cleanReason = Guard.AgainstNullOrWhiteSpace(reason, "OFFERING_LECTURER_REASON_REQUIRED", "Thiếu lý do thay đổi phân công giảng viên.");

        IsActive = false;
        RemovedAt = now;
        RemovedBy = cleanActor;
        RemoveReason = cleanReason;
    }
}

/// <summary>
/// Roster Snapshot entry for a Course Offering ([Academic].[CourseOfferingStudents]) (SRS FR-ACA-004..009).
/// Captures student & class identity and deterministic order number (STT) at enrollment time.
/// Class transfers in [Personnel] NEVER mutate or delete existing CourseOfferingStudents rows!
/// </summary>
public sealed class CourseOfferingStudent : EntityBase
{
    public Guid CourseOfferingId { get; private set; }
    public Guid StudentId { get; private set; }
    public string SnapshotStudentCode { get; private set; } = string.Empty;
    public string SnapshotStudentFullName { get; private set; } = string.Empty;
    public string SnapshotGivenName { get; private set; } = string.Empty;
    public string SnapshotFamilyMiddleName { get; private set; } = string.Empty;
    public Guid SnapshotClassId { get; private set; }
    public string SnapshotClassCode { get; private set; } = string.Empty;
    public int RosterOrderNumber { get; private set; }
    public RosterEnrollmentStatus EnrollmentStatus { get; private set; } = RosterEnrollmentStatus.Active;
    public StudentCourseCompletionStatus CompletionStatus { get; private set; } = StudentCourseCompletionStatus.InProgress;
    public DateTimeOffset AddedAt { get; private set; }
    public string AddedBy { get; private set; } = string.Empty;
    public DateTimeOffset? RemovedAt { get; private set; }
    public string? RemovedBy { get; private set; }
    public string? LastChangeReason { get; private set; }

    private CourseOfferingStudent()
    {
    }

    public static CourseOfferingStudent CreateSnapshotEntry(
        Guid courseOfferingId,
        Guid studentId,
        string studentCode,
        string studentFullName,
        string givenName,
        string familyMiddleName,
        Guid snapshotClassId,
        string snapshotClassCode,
        int rosterOrderNumber,
        DateTimeOffset addedAt,
        string addedBy,
        string? reason = null)
    {
        Guard.Ensure(courseOfferingId != Guid.Empty, "ROSTER_COURSE_REQUIRED", "Mã học phần không hợp lệ.");
        Guard.Ensure(studentId != Guid.Empty, "ROSTER_STUDENT_REQUIRED", "Mã học viên không hợp lệ.");
        Guard.Ensure(rosterOrderNumber >= 1, "ROSTER_INVALID_ORDER", "Số thứ tự học viên trong roster phải từ 1 trở lên.");

        return new CourseOfferingStudent
        {
            Id = Guid.NewGuid(),
            CourseOfferingId = courseOfferingId,
            StudentId = studentId,
            SnapshotStudentCode = Guard.AgainstNullOrWhiteSpace(studentCode, "ROSTER_CODE_REQUIRED", "Mã học viên snapshot không hợp lệ."),
            SnapshotStudentFullName = Guard.AgainstNullOrWhiteSpace(studentFullName, "ROSTER_NAME_REQUIRED", "Họ tên học viên snapshot không hợp lệ."),
            SnapshotGivenName = givenName,
            SnapshotFamilyMiddleName = familyMiddleName,
            SnapshotClassId = snapshotClassId,
            SnapshotClassCode = Guard.AgainstNullOrWhiteSpace(snapshotClassCode, "ROSTER_CLASS_CODE_REQUIRED", "Mã lớp snapshot không hợp lệ."),
            RosterOrderNumber = rosterOrderNumber,
            EnrollmentStatus = RosterEnrollmentStatus.Active,
            CompletionStatus = StudentCourseCompletionStatus.InProgress,
            AddedAt = addedAt,
            AddedBy = Guard.AgainstNullOrWhiteSpace(addedBy, "ROSTER_ACTOR_REQUIRED", "Thiếu người thực hiện thêm vào roster."),
            LastChangeReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
        };
    }

    public void RemoveFromRoster(DateTimeOffset now, string actor, string reason)
    {
        Guard.Ensure(
            EnrollmentStatus == RosterEnrollmentStatus.Active,
            "ROSTER_ALREADY_REMOVED",
            "Học viên này đã được rút khỏi danh sách học phần trước đó.");

        var cleanActor = Guard.AgainstNullOrWhiteSpace(actor, "ROSTER_ACTOR_REQUIRED", "Thiếu người thực hiện rút roster.");
        var cleanReason = Guard.AgainstNullOrWhiteSpace(reason, "ROSTER_REASON_REQUIRED", "Bắt buộc nhập lý do khi rút học viên khỏi roster học phần (FR-ACA-005).");

        EnrollmentStatus = RosterEnrollmentStatus.Removed;
        CompletionStatus = StudentCourseCompletionStatus.Withdrawn;
        RemovedAt = now;
        RemovedBy = cleanActor;
        LastChangeReason = cleanReason;
    }

    public void ReinstateToRoster(int rosterOrderNumber, DateTimeOffset now, string actor, string reason)
    {
        Guard.Ensure(
            EnrollmentStatus == RosterEnrollmentStatus.Removed,
            "ROSTER_ALREADY_ACTIVE",
            "Học viên này đang có mặt trong danh sách học phần.");
        Guard.Ensure(rosterOrderNumber >= 1, "ROSTER_INVALID_ORDER", "Số thứ tự học viên trong roster phải từ 1 trở lên.");

        var cleanActor = Guard.AgainstNullOrWhiteSpace(actor, "ROSTER_ACTOR_REQUIRED", "Thiếu người thực hiện khôi phục roster.");
        var cleanReason = Guard.AgainstNullOrWhiteSpace(reason, "ROSTER_REASON_REQUIRED", "Bắt buộc nhập lý do khi bổ sung lại học viên vào roster (FR-ACA-005).");

        EnrollmentStatus = RosterEnrollmentStatus.Active;
        CompletionStatus = StudentCourseCompletionStatus.InProgress;
        RosterOrderNumber = rosterOrderNumber;
        RemovedAt = null;
        RemovedBy = null;
        AddedAt = now;
        AddedBy = cleanActor;
        LastChangeReason = cleanReason;
    }

    public void UpdateCompletionStatus(StudentCourseCompletionStatus newStatus, string? reason)
    {
        Guard.Ensure(
            EnrollmentStatus == RosterEnrollmentStatus.Active,
            "ROSTER_INACTIVE_CANNOT_COMPLETE",
            "Không thể cập nhật trạng thái hoàn thành cho học viên đã rút khỏi danh sách học phần.");

        CompletionStatus = newStatus;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            LastChangeReason = reason.Trim();
        }
    }
}

/// <summary>
/// Immutable log of every addition, removal, or snapshot initialization on a Course Offering's roster (SRS FR-ACA-005).
/// </summary>
public sealed class CourseOfferingRosterHistory : EntityBase
{
    public Guid CourseOfferingId { get; private set; }
    public Guid? StudentId { get; private set; }
    public RosterChangeActionType ActionType { get; private set; }
    public string ContentSummary { get; private set; } = string.Empty;
    public string? Reason { get; private set; }
    public DateTimeOffset PerformedAt { get; private set; }
    public string PerformedBy { get; private set; } = string.Empty;

    private CourseOfferingRosterHistory()
    {
    }

    public static CourseOfferingRosterHistory Record(
        Guid courseOfferingId,
        Guid? studentId,
        RosterChangeActionType actionType,
        string contentSummary,
        string? reason,
        DateTimeOffset performedAt,
        string performedBy)
    {
        return new CourseOfferingRosterHistory
        {
            Id = Guid.NewGuid(),
            CourseOfferingId = courseOfferingId,
            StudentId = studentId,
            ActionType = actionType,
            ContentSummary = Guard.AgainstNullOrWhiteSpace(contentSummary, "ROSTER_HISTORY_CONTENT_REQUIRED", "Nội dung lịch sử roster không được để trống."),
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            PerformedAt = performedAt,
            PerformedBy = Guard.AgainstNullOrWhiteSpace(performedBy, "ROSTER_HISTORY_ACTOR_REQUIRED", "Thiếu người thực hiện thay đổi roster.")
        };
    }
}
