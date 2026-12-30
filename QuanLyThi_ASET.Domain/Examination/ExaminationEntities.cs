using System.Text;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Examination;

/// <summary>
/// Physical examination room catalog ([Examination].[ExamRooms]) (SRS FR-EX-007).
/// </summary>
public sealed class ExamRoom : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string Code { get; private set; } = string.Empty;
    public string NormalizedLocationKey { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string BuildingOrLocation { get; private set; } = string.Empty;
    public int Capacity { get; private set; }
    public bool IsActive { get; private set; } = true;
    public string? Notes { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private ExamRoom()
    {
    }

    public static string NormalizeRoomKey(string rawCodeOrName)
    {
        if (string.IsNullOrWhiteSpace(rawCodeOrName))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(rawCodeOrName.Length);
        foreach (var ch in rawCodeOrName.Trim().ToUpperInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }

    public static ExamRoom Create(
        string code,
        string name,
        string buildingOrLocation,
        int capacity,
        string? notes,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        var cleanCode = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(code, "EXAM_ROOM_CODE_REQUIRED", "Mã phòng thi không được để trống.").ToUpperInvariant(),
            40,
            "EXAM_ROOM_CODE_TOO_LONG",
            "Mã phòng thi không vượt quá 40 ký tự.");

        var normalizedKey = NormalizeRoomKey(cleanCode);
        Guard.Ensure(!string.IsNullOrEmpty(normalizedKey), "EXAM_ROOM_CODE_INVALID", "Mã phòng thi phải chứa ký tự chữ hoặc số hợp lệ.");

        var cleanName = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "EXAM_ROOM_NAME_REQUIRED", "Tên phòng thi không được để trống."),
            150,
            "EXAM_ROOM_NAME_TOO_LONG",
            "Tên phòng thi không vượt quá 150 ký tự.");

        var cleanLocation = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(buildingOrLocation, "EXAM_ROOM_LOCATION_REQUIRED", "Vị trí / Tòa nhà của phòng thi không được để trống."),
            200,
            "EXAM_ROOM_LOCATION_TOO_LONG",
            "Vị trí phòng thi không vượt quá 200 ký tự.");

        Guard.Ensure(
            capacity is >= 1 and <= 1000,
            "EXAM_ROOM_CAPACITY_INVALID",
            "Sức chứa tối đa của phòng thi phải nằm trong khoảng từ 1 đến 1.000 thí sinh (FR-EX-007).");

        var room = new ExamRoom
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            Code = cleanCode,
            NormalizedLocationKey = normalizedKey,
            Name = cleanName,
            BuildingOrLocation = cleanLocation,
            Capacity = capacity,
            IsActive = true,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : Guard.AgainstExceedingLength(notes.Trim(), 300, "EXAM_ROOM_NOTES_TOO_LONG", "Ghi chú phòng thi không vượt quá 300 ký tự.")
        };

        room.MarkCreated(now, actor);
        return room;
    }

    public void Update(
        string name,
        string buildingOrLocation,
        int capacity,
        bool isActive,
        string? notes,
        DateTimeOffset now,
        string? actor)
    {
        Name = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "EXAM_ROOM_NAME_REQUIRED", "Tên phòng thi không được để trống."),
            150,
            "EXAM_ROOM_NAME_TOO_LONG",
            "Tên phòng thi không vượt quá 150 ký tự.");

        BuildingOrLocation = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(buildingOrLocation, "EXAM_ROOM_LOCATION_REQUIRED", "Vị trí / Tòa nhà của phòng thi không được để trống."),
            200,
            "EXAM_ROOM_LOCATION_TOO_LONG",
            "Vị trí phòng thi không vượt quá 200 ký tự.");

        Guard.Ensure(
            capacity is >= 1 and <= 1000,
            "EXAM_ROOM_CAPACITY_INVALID",
            "Sức chứa tối đa của phòng thi phải nằm trong khoảng từ 1 đến 1.000 thí sinh.");

        Capacity = capacity;
        IsActive = isActive;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : Guard.AgainstExceedingLength(notes.Trim(), 300, "EXAM_ROOM_NOTES_TOO_LONG", "Ghi chú phòng thi không vượt quá 300 ký tự.");
        MarkUpdated(now, actor);
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
        IsDeleted = true;
        IsActive = false;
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
/// Aggregate Root representing an Examination Batch / Period ([Examination].[Exams])
/// (SRS FR-EX-001..003, FR-EX-021..022).
/// Lifecycle: Draft -> Published -> InProgress -> Completed -> Locked (plus controlled IsCancelled).
/// </summary>
public sealed class Exam : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public Guid AcademicYearId { get; private set; }
    public Guid SemesterId { get; private set; }
    public ExamType ExamType { get; private set; }
    public ExamStatus Status { get; private set; } = ExamStatus.Draft;

    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public string? Description { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }
    public Guid? PublishedByUserId { get; private set; }
    public string? PublishedByFullName { get; private set; }

    public DateTimeOffset? StartedInProgressAt { get; private set; }
    public Guid? StartedInProgressByUserId { get; private set; }

    public bool IsCancelled { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public Guid? CancelledByUserId { get; private set; }
    public string? CancellationReason { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public bool IsVisibleToNonManagers => !IsCancelled && Status != ExamStatus.Draft;

    private Exam()
    {
    }

    public static Exam Create(
        string code,
        string name,
        Guid academicYearId,
        Guid semesterId,
        ExamType examType,
        DateOnly startDate,
        DateOnly endDate,
        string? description,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        Guard.Ensure(academicYearId != Guid.Empty, "EXAM_YEAR_REQUIRED", "Bắt buộc chọn Năm học cho kỳ thi.");
        Guard.Ensure(semesterId != Guid.Empty, "EXAM_SEMESTER_REQUIRED", "Bắt buộc chọn Học kỳ cho kỳ thi.");

        var cleanCode = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(code, "EXAM_CODE_REQUIRED", "Mã kỳ thi không được để trống.").ToUpperInvariant(),
            60,
            "EXAM_CODE_TOO_LONG",
            "Mã kỳ thi không vượt quá 60 ký tự.");

        var cleanName = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "EXAM_NAME_REQUIRED", "Tên kỳ thi không được để trống."),
            200,
            "EXAM_NAME_TOO_LONG",
            "Tên kỳ thi không vượt quá 200 ký tự.");

        Guard.Ensure(
            endDate >= startDate,
            "EXAM_DATE_RANGE_INVALID",
            "Ngày kết thúc kỳ thi phải lớn hơn hoặc bằng ngày bắt đầu kỳ thi.");

        var exam = new Exam
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            Code = cleanCode,
            Name = cleanName,
            AcademicYearId = academicYearId,
            SemesterId = semesterId,
            ExamType = examType,
            Status = ExamStatus.Draft,
            StartDate = startDate,
            EndDate = endDate,
            Description = string.IsNullOrWhiteSpace(description)
                ? null
                : Guard.AgainstExceedingLength(description.Trim(), 500, "EXAM_DESC_TOO_LONG", "Mô tả kỳ thi không vượt quá 500 ký tự.")
        };

        exam.MarkCreated(now, actor);
        return exam;
    }

    public void EnsureNotCancelledOrLocked()
    {
        Guard.Ensure(!IsCancelled, "EXAM_ALREADY_CANCELLED", "Kỳ thi này đã bị hủy, không thể tiếp tục chỉnh sửa hoặc tổ chức thi.");
        Guard.Ensure(
            Status is not ExamStatus.Completed and not ExamStatus.Locked,
            "EXAM_COMPLETED_OR_LOCKED",
            $"Kỳ thi đang ở trạng thái '{Status.ToVietnamese()}', không thể thay đổi cấu hình lịch thi.");
    }

    public void UpdateHeader(
        string name,
        DateOnly startDate,
        DateOnly endDate,
        string? description,
        string? postPublishReason,
        DateTimeOffset now,
        string? actor)
    {
        EnsureNotCancelledOrLocked();

        if (Status != ExamStatus.Draft)
        {
            Guard.AgainstNullOrWhiteSpace(
                postPublishReason,
                "EXAM_POST_PUBLISH_REASON_REQUIRED",
                "Bắt buộc nhập lý do khi điều chỉnh thông tin kỳ thi đã công bố hoặc đang diễn ra (FR-EX-021..022).");
        }

        Guard.Ensure(endDate >= startDate, "EXAM_DATE_RANGE_INVALID", "Ngày kết thúc kỳ thi không được nhỏ hơn ngày bắt đầu.");

        Name = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "EXAM_NAME_REQUIRED", "Tên kỳ thi không được để trống."),
            200,
            "EXAM_NAME_TOO_LONG",
            "Tên kỳ thi không vượt quá 200 ký tự.");

        StartDate = startDate;
        EndDate = endDate;
        Description = string.IsNullOrWhiteSpace(description)
            ? null
            : Guard.AgainstExceedingLength(description.Trim(), 500, "EXAM_DESC_TOO_LONG", "Mô tả kỳ thi không vượt quá 500 ký tự.");
        MarkUpdated(now, actor);
    }

    public void Publish(Guid actorUserId, string actorFullName, DateTimeOffset now, string? actorUserName)
    {
        EnsureNotCancelledOrLocked();
        Guard.Ensure(
            Status == ExamStatus.Draft,
            "EXAM_INVALID_PUBLISH_STATE",
            $"Chỉ có thể công bố kỳ thi đang ở trạng thái Bản nháp (hiện tại: '{Status.ToVietnamese()}').");

        Status = ExamStatus.Published;
        PublishedAt = now;
        PublishedByUserId = actorUserId;
        PublishedByFullName = Guard.AgainstNullOrWhiteSpace(actorFullName, "EXAM_PUBLISHER_REQUIRED", "Thiếu họ tên cán bộ Phòng QLĐT công bố lịch thi.");
        MarkUpdated(now, actorUserName);
    }

    public void StartInProgress(Guid actorUserId, DateTimeOffset now, string? actorUserName)
    {
        EnsureNotCancelledOrLocked();
        Guard.Ensure(
            Status == ExamStatus.Published,
            "EXAM_START_REQUIRES_PUBLISHED",
            $"Kỳ thi phải được công bố chính thức trước khi chuyển sang trạng thái Đang tổ chức thi (hiện tại: '{Status.ToVietnamese()}').");

        Status = ExamStatus.InProgress;
        StartedInProgressAt = now;
        StartedInProgressByUserId = actorUserId;
        MarkUpdated(now, actorUserName);
    }

    public void Cancel(Guid actorUserId, string reason, DateTimeOffset now, string? actorUserName)
    {
        Guard.Ensure(!IsCancelled, "EXAM_ALREADY_CANCELLED", "Kỳ thi đã ở trạng thái hủy.");
        Guard.Ensure(
            Status is ExamStatus.Draft or ExamStatus.Published,
            "EXAM_CANCEL_FORBIDDEN_AFTER_START",
            $"Không thể hủy kỳ thi đang ở trạng thái '{Status.ToVietnamese()}'.");

        CancellationReason = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(reason, "EXAM_CANCEL_REASON_REQUIRED", "Bắt buộc nhập lý do khi hủy kỳ thi."),
            500,
            "EXAM_CANCEL_REASON_TOO_LONG",
            "Lý do hủy kỳ thi không vượt quá 500 ký tự.");

        IsCancelled = true;
        CancelledAt = now;
        CancelledByUserId = actorUserId;
        MarkUpdated(now, actorUserName);
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
        Guard.Ensure(
            Status == ExamStatus.Draft && PublishedAt is null,
            "EXAM_PUBLISHED_CANNOT_DELETE",
            "Kỳ thi đã từng công bố hoặc phát sinh lịch sử tổ chức thi tuyệt đối không được xóa (SRS Mục 4 #10, Mục 6).");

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
/// Subject / Course Offering scheduled within an <see cref="Exam"/> ([Examination].[SubjectExams])
/// (SRS FR-EX-002, FR-EX-004..006, FR-EX-015).
/// One CourseOffering (which binds one Subject + one Class in a Semester) appears at most ONCE per Exam,
/// guaranteeing a class is never split into multiple sessions for the same subject in the same exam (FR-EX-006).
/// </summary>
public sealed class SubjectExam : AuditableEntity, IConcurrencyTracked
{
    public Guid ExamId { get; private set; }
    public Guid CourseOfferingId { get; private set; }
    public Guid SubjectId { get; private set; }
    public Guid FacultyId { get; private set; }
    public Guid ClassId { get; private set; }

    public ExamFormat ExamFormat { get; private set; }
    public int DurationMinutes { get; private set; }
    public bool RequiresPhysicalRoom => ExamFormat.RequiresPhysicalRoom();
    public bool RequiresFacultyLecturerPresence => ExamFormat.RequiresFacultyLecturerPresence();

    public Guid? SourceApprovalSnapshotId { get; private set; }
    public int? SourceApprovalVersionNumber { get; private set; }
    public string? SourceApprovalDocumentCode { get; private set; }

    public int ActiveCandidateCount { get; private set; }
    public int RemovedCandidateCount { get; private set; }
    public string? Notes { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    private SubjectExam()
    {
    }

    public static SubjectExam Create(
        Guid examId,
        Guid courseOfferingId,
        Guid subjectId,
        Guid facultyId,
        Guid classId,
        ExamFormat examFormat,
        int durationMinutes,
        Guid? sourceApprovalSnapshotId,
        int? sourceApprovalVersionNumber,
        string? sourceApprovalDocumentCode,
        string? notes,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(examId != Guid.Empty, "SUBJECT_EXAM_EXAM_REQUIRED", "Thiếu mã kỳ thi.");
        Guard.Ensure(courseOfferingId != Guid.Empty, "SUBJECT_EXAM_OFFERING_REQUIRED", "Bắt buộc chọn Lớp học phần cần tổ chức thi.");
        Guard.Ensure(subjectId != Guid.Empty, "SUBJECT_EXAM_SUBJECT_REQUIRED", "Thiếu mã môn học.");
        Guard.Ensure(facultyId != Guid.Empty, "SUBJECT_EXAM_FACULTY_REQUIRED", "Thiếu mã khoa chuyên môn của môn học.");
        Guard.Ensure(classId != Guid.Empty, "SUBJECT_EXAM_CLASS_REQUIRED", "Thiếu mã lớp của học phần.");
        Guard.Ensure(
            durationMinutes is >= 15 and <= 1440,
            "SUBJECT_EXAM_DURATION_INVALID",
            "Thời lượng làm bài / chấm thi phải nằm trong khoảng từ 15 đến 1.440 phút.");

        var item = new SubjectExam
        {
            Id = Guid.NewGuid(),
            ExamId = examId,
            CourseOfferingId = courseOfferingId,
            SubjectId = subjectId,
            FacultyId = facultyId,
            ClassId = classId,
            ExamFormat = examFormat,
            DurationMinutes = durationMinutes,
            SourceApprovalSnapshotId = sourceApprovalSnapshotId,
            SourceApprovalVersionNumber = sourceApprovalVersionNumber,
            SourceApprovalDocumentCode = string.IsNullOrWhiteSpace(sourceApprovalDocumentCode) ? null : sourceApprovalDocumentCode.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes)
                ? null
                : Guard.AgainstExceedingLength(notes.Trim(), 400, "SUBJECT_EXAM_NOTES_TOO_LONG", "Ghi chú môn thi không vượt quá 400 ký tự.")
        };

        item.MarkCreated(now, actor);
        return item;
    }

    public void UpdateFormatAndDuration(
        ExamFormat examFormat,
        int durationMinutes,
        string? notes,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(
            durationMinutes is >= 15 and <= 1440,
            "SUBJECT_EXAM_DURATION_INVALID",
            "Thời lượng thi phải nằm trong khoảng từ 15 đến 1.440 phút.");

        ExamFormat = examFormat;
        DurationMinutes = durationMinutes;
        Notes = string.IsNullOrWhiteSpace(notes)
            ? null
            : Guard.AgainstExceedingLength(notes.Trim(), 400, "SUBJECT_EXAM_NOTES_TOO_LONG", "Ghi chú môn thi không vượt quá 400 ký tự.");
        MarkUpdated(now, actor);
    }

    public void UpdateApprovalSnapshotReference(
        Guid approvalSnapshotId,
        int versionNumber,
        string documentCode,
        DateTimeOffset now,
        string? actor)
    {
        SourceApprovalSnapshotId = approvalSnapshotId;
        SourceApprovalVersionNumber = versionNumber;
        SourceApprovalDocumentCode = documentCode;
        MarkUpdated(now, actor);
    }

    public void RecalculateCandidateCounts(IReadOnlyCollection<ExamCandidate> candidates, DateTimeOffset now, string? actor)
    {
        ActiveCandidateCount = candidates.Count(c => c.EligibilityStatus == ExamCandidateStatus.EligibleActive);
        RemovedCandidateCount = candidates.Count(c => c.EligibilityStatus == ExamCandidateStatus.RemovedIneligible);
        MarkUpdated(now, actor);
    }
}

/// <summary>
/// Exam Session for a <see cref="SubjectExam"/> ([Examination].[ExamSessions]) (SRS FR-EX-002, FR-EX-006).
/// Unique 1-to-1 per SubjectExam so a class is NEVER split into multiple sessions for the same subject in the same exam (SRS Section 4 #3).
/// </summary>
public sealed class ExamSession : AuditableEntity, IConcurrencyTracked
{
    public Guid ExamId { get; private set; }
    public Guid SubjectExamId { get; private set; }
    public Guid ClassId { get; private set; }

    public DateOnly SessionDate { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public bool IsCompleted { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string? Notes { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    private ExamSession()
    {
    }

    public static ExamSession Create(
        Guid examId,
        Guid subjectExamId,
        Guid classId,
        DateOnly examStartDate,
        DateOnly examEndDate,
        DateOnly sessionDate,
        TimeOnly startTime,
        TimeOnly endTime,
        string? notes,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(examId != Guid.Empty && subjectExamId != Guid.Empty && classId != Guid.Empty, "SESSION_IDS_REQUIRED", "Thiếu thông tin liên kết kỳ thi/môn thi.");
        ValidateDateAndTimeWindow(examStartDate, examEndDate, sessionDate, startTime, endTime);

        var session = new ExamSession
        {
            Id = Guid.NewGuid(),
            ExamId = examId,
            SubjectExamId = subjectExamId,
            ClassId = classId,
            SessionDate = sessionDate,
            StartTime = startTime,
            EndTime = endTime,
            Notes = string.IsNullOrWhiteSpace(notes)
                ? null
                : Guard.AgainstExceedingLength(notes.Trim(), 400, "SESSION_NOTES_TOO_LONG", "Ghi chú ca thi không vượt quá 400 ký tự.")
        };

        session.MarkCreated(now, actor);
        return session;
    }

    public void Reschedule(
        DateOnly examStartDate,
        DateOnly examEndDate,
        DateOnly sessionDate,
        TimeOnly startTime,
        TimeOnly endTime,
        string? notes,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(!IsCompleted, "SESSION_ALREADY_COMPLETED", "Ca thi đã hoàn thành, không thể đổi ngày giờ thi.");
        ValidateDateAndTimeWindow(examStartDate, examEndDate, sessionDate, startTime, endTime);

        SessionDate = sessionDate;
        StartTime = startTime;
        EndTime = endTime;
        Notes = string.IsNullOrWhiteSpace(notes)
            ? null
            : Guard.AgainstExceedingLength(notes.Trim(), 400, "SESSION_NOTES_TOO_LONG", "Ghi chú ca thi không vượt quá 400 ký tự.");
        MarkUpdated(now, actor);
    }

    public bool OverlapsWith(DateOnly otherDate, TimeOnly otherStart, TimeOnly otherEnd)
        => SessionDate == otherDate && StartTime < otherEnd && otherStart < EndTime;

    private static void ValidateDateAndTimeWindow(
        DateOnly examStartDate,
        DateOnly examEndDate,
        DateOnly sessionDate,
        TimeOnly startTime,
        TimeOnly endTime)
    {
        Guard.Ensure(
            sessionDate >= examStartDate && sessionDate <= examEndDate,
            "SESSION_DATE_OUTSIDE_EXAM_RANGE",
            $"Ngày tổ chức ca thi ({sessionDate:dd/MM/yyyy}) phải nằm trong khung thời gian của kỳ thi ({examStartDate:dd/MM/yyyy} – {examEndDate:dd/MM/yyyy}).");

        Guard.Ensure(
            endTime > startTime,
            "SESSION_TIME_RANGE_INVALID",
            "Giờ kết thúc ca thi phải lớn hơn giờ bắt đầu ca thi.");
    }
}

/// <summary>
/// Physical room allocated to an <see cref="ExamSession"/> ([Examination].[SessionRooms])
/// (SRS FR-EX-008..009, Section 4 #1..2, DEC-ADR-020 #2).
/// Strictly bound to a single <see cref="ClassId"/> so two classes can NEVER share a room.
/// </summary>
public sealed class SessionRoom : AuditableEntity, IConcurrencyTracked
{
    public Guid ExamId { get; private set; }
    public Guid SubjectExamId { get; private set; }
    public Guid ExamSessionId { get; private set; }
    public Guid ExamRoomId { get; private set; }
    public Guid ClassId { get; private set; }

    public int RoomOrderNumber { get; private set; }
    public string SnapshotRoomCode { get; private set; } = string.Empty;
    public string SnapshotRoomName { get; private set; } = string.Empty;
    public int RoomCapacitySnapshot { get; private set; }
    public int AssignedCandidateCount { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    private SessionRoom()
    {
    }

    public static SessionRoom Create(
        Guid examId,
        Guid subjectExamId,
        Guid examSessionId,
        Guid examRoomId,
        Guid classId,
        int roomOrderNumber,
        string snapshotRoomCode,
        string snapshotRoomName,
        int roomCapacitySnapshot,
        int assignedCandidateCount,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        Guard.Ensure(examSessionId != Guid.Empty && examRoomId != Guid.Empty && classId != Guid.Empty, "SESSION_ROOM_IDS_REQUIRED", "Thiếu định danh ca thi, phòng thi hoặc lớp.");
        Guard.Ensure(roomCapacitySnapshot > 0, "SESSION_ROOM_CAPACITY_INVALID", "Sức chứa phòng thi phải lớn hơn 0.");
        Guard.Ensure(
            assignedCandidateCount >= 0 && assignedCandidateCount <= roomCapacitySnapshot,
            "SESSION_ROOM_CAPACITY_EXCEEDED",
            $"Số thí sinh xếp vào phòng '{snapshotRoomCode}' ({assignedCandidateCount}) vượt quá sức chứa tối đa của phòng ({roomCapacitySnapshot}) (FR-EX-008).");

        var sr = new SessionRoom
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            ExamId = examId,
            SubjectExamId = subjectExamId,
            ExamSessionId = examSessionId,
            ExamRoomId = examRoomId,
            ClassId = classId,
            RoomOrderNumber = roomOrderNumber,
            SnapshotRoomCode = Guard.AgainstNullOrWhiteSpace(snapshotRoomCode, "SESSION_ROOM_CODE_REQUIRED", "Thiếu mã phòng thi."),
            SnapshotRoomName = Guard.AgainstNullOrWhiteSpace(snapshotRoomName, "SESSION_ROOM_NAME_REQUIRED", "Thiếu tên phòng thi."),
            RoomCapacitySnapshot = roomCapacitySnapshot,
            AssignedCandidateCount = assignedCandidateCount
        };

        sr.MarkCreated(now, actor);
        return sr;
    }

    public void UpdateAssignedCount(int activeCandidatesInThisRoom, DateTimeOffset now, string? actor)
    {
        Guard.Ensure(
            activeCandidatesInThisRoom >= 0 && activeCandidatesInThisRoom <= RoomCapacitySnapshot,
            "SESSION_ROOM_CAPACITY_EXCEEDED",
            $"Số thí sinh trong phòng '{SnapshotRoomCode}' ({activeCandidatesInThisRoom}) không hợp lệ hoặc vượt sức chứa ({RoomCapacitySnapshot}).");

        AssignedCandidateCount = activeCandidatesInThisRoom;
        MarkUpdated(now, actor);
    }
}

/// <summary>
/// Candidate enrolled in a <see cref="SubjectExam"/> ([Examination].[ExamCandidates])
/// (SRS FR-EX-010..011, FR-EX-015..020, DEC-ADR-020 #3, DEC-ADR-023 #1).
/// Supports in-place removal when a student loses eligibility without altering remaining candidates' rooms or SBDs.
/// </summary>
public sealed class ExamCandidate : AuditableEntity, IConcurrencyTracked
{
    public Guid ExamId { get; private set; }
    public Guid SubjectExamId { get; private set; }
    public Guid? ExamSessionId { get; private set; }
    public Guid? SessionRoomId { get; private set; }
    public Guid? PreviousSessionRoomId { get; private set; }
    public string? PreviousSessionRoomCode { get; private set; }

    public Guid StudentId { get; private set; }
    public Guid ClassId { get; private set; }
    public string SnapshotClassCode { get; private set; } = string.Empty;
    public string SnapshotStudentCode { get; private set; } = string.Empty;
    public string SnapshotStudentFullName { get; private set; } = string.Empty;

    public int RosterOrderNumber { get; private set; }
    public int CandidateOrderNumber { get; private set; }
    public string CandidateNumberSbd { get; private set; } = string.Empty;
    public decimal SnapshotComponentGradeBp { get; private set; }

    public ExamCandidateSourceType SourceType { get; private set; }
    public Guid? SourceApprovalSnapshotId { get; private set; }

    public ExamCandidateStatus EligibilityStatus { get; private set; } = ExamCandidateStatus.EligibleActive;
    public DateTimeOffset? RemovedAt { get; private set; }
    public string? RemovedBy { get; private set; }
    public string? RemovalReason { get; private set; }
    public string? RemovalDetectionSource { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    private ExamCandidate()
    {
    }

    public static ExamCandidate CreateFromOrderedAssignment(
        Guid examId,
        Guid subjectExamId,
        OrderedCandidateSbdAssignment assignment,
        ExamCandidateSourceType sourceType,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(examId != Guid.Empty && subjectExamId != Guid.Empty, "CANDIDATE_EXAM_REQUIRED", "Thiếu định danh kỳ thi/môn thi.");
        Guard.Ensure(assignment.StudentId != Guid.Empty, "CANDIDATE_STUDENT_REQUIRED", "Thiếu mã học viên.");

        var candidate = new ExamCandidate
        {
            Id = Guid.NewGuid(),
            ExamId = examId,
            SubjectExamId = subjectExamId,
            StudentId = assignment.StudentId,
            ClassId = assignment.ClassId,
            SnapshotClassCode = Guard.AgainstNullOrWhiteSpace(assignment.ClassCode, "CANDIDATE_CLASS_CODE_REQUIRED", "Thiếu mã lớp."),
            SnapshotStudentCode = Guard.AgainstNullOrWhiteSpace(assignment.StudentCode, "CANDIDATE_CODE_REQUIRED", "Thiếu mã học viên."),
            SnapshotStudentFullName = Guard.AgainstNullOrWhiteSpace(assignment.StudentFullName, "CANDIDATE_NAME_REQUIRED", "Thiếu họ tên học viên."),
            RosterOrderNumber = assignment.RosterOrderNumber,
            CandidateOrderNumber = assignment.CandidateOrderNumber,
            CandidateNumberSbd = Guard.AgainstNullOrWhiteSpace(assignment.CandidateNumberSbd, "CANDIDATE_SBD_REQUIRED", "Thiếu Số báo danh (SBD)."),
            SnapshotComponentGradeBp = assignment.ComponentGradeBp,
            SourceType = sourceType,
            SourceApprovalSnapshotId = assignment.SourceApprovalSnapshotId,
            EligibilityStatus = ExamCandidateStatus.EligibleActive
        };

        candidate.MarkCreated(now, actor);
        return candidate;
    }

    public void AssignToSessionAndRoom(
        Guid examSessionId,
        Guid? sessionRoomId,
        Guid? roomClassId,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(
            EligibilityStatus == ExamCandidateStatus.EligibleActive,
            "CANDIDATE_INELIGIBLE_CANNOT_ALLOCATE",
            $"Thí sinh '{SnapshotStudentCode}' đã mất điều kiện dự thi nên không được xếp vào phòng thi.");

        if (sessionRoomId.HasValue)
        {
            Guard.Ensure(
                roomClassId == ClassId,
                "EXAM_MIXED_CLASSES_FORBIDDEN",
                "Không được xếp thí sinh vào phòng thi của lớp khác (FR-EX-008, DEC-ADR-020 #2).");
        }

        ExamSessionId = examSessionId;
        SessionRoomId = sessionRoomId;
        MarkUpdated(now, actor);
    }

    public void RefreshOrderAndSbdInDraft(
        int newOrderNumber,
        string newSbd,
        decimal latestBp,
        Guid? latestApprovalSnapshotId,
        DateTimeOffset now,
        string? actor)
    {
        CandidateOrderNumber = newOrderNumber;
        CandidateNumberSbd = Guard.AgainstNullOrWhiteSpace(newSbd, "CANDIDATE_SBD_REQUIRED", "Thiếu SBD.");
        SnapshotComponentGradeBp = latestBp;
        SourceApprovalSnapshotId = latestApprovalSnapshotId;
        MarkUpdated(now, actor);
    }

    /// <summary>
    /// In-place removal when a candidate loses eligibility before or after exam publication/start
    /// (SRS FR-EX-019..020, DEC-ADR-020 #3): withdraws the candidate from their room while preserving
    /// their historical room reference and keeping all remaining candidates' rooms and SBDs intact.
    /// </summary>
    public void RemoveInPlaceDueToIneligibility(
        string? currentRoomCode,
        string reason,
        string detectionSource,
        DateTimeOffset now,
        string? actor)
    {
        if (EligibilityStatus == ExamCandidateStatus.RemovedIneligible)
        {
            return;
        }

        var cleanReason = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(reason, "CANDIDATE_REMOVAL_REASON_REQUIRED", "Bắt buộc ghi nhận lý do mất điều kiện dự thi."),
            500,
            "CANDIDATE_REMOVAL_REASON_TOO_LONG",
            "Lý do loại thí sinh không vượt quá 500 ký tự.");

        PreviousSessionRoomId = SessionRoomId;
        PreviousSessionRoomCode = string.IsNullOrWhiteSpace(currentRoomCode) ? null : currentRoomCode.Trim();
        SessionRoomId = null;
        EligibilityStatus = ExamCandidateStatus.RemovedIneligible;
        RemovedAt = now;
        RemovedBy = actor;
        RemovalReason = cleanReason;
        RemovalDetectionSource = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(detectionSource, "CANDIDATE_REMOVAL_SOURCE_REQUIRED", "Thiếu nguồn phát hiện mất điều kiện dự thi."),
            200,
            "CANDIDATE_REMOVAL_SOURCE_TOO_LONG",
            "Nguồn phát hiện không vượt quá 200 ký tự.");

        MarkUpdated(now, actor);
    }
}

/// <summary>
/// Invigilator staffing assignment on a <see cref="SessionRoom"/> ([Examination].[InvigilatorAssignments])
/// (SRS FR-EX-012, Section 4 #4): every physical session room requires EXACTLY 2 active invigilators.
/// </summary>
public sealed class InvigilatorAssignment : EntityBase
{
    public const int DefaultRequiredInvigilatorsPerRoom = 2;

    public Guid ExamId { get; private set; }
    public Guid ExamSessionId { get; private set; }
    public Guid SessionRoomId { get; private set; }
    public Guid StaffId { get; private set; }
    public int SlotNumber { get; private set; }

    public string SnapshotStaffCode { get; private set; } = string.Empty;
    public string SnapshotStaffFullName { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    public DateTimeOffset AssignedAt { get; private set; }
    public string? AssignedBy { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevokedBy { get; private set; }
    public string? RevokeReason { get; private set; }

    private InvigilatorAssignment()
    {
    }

    public static InvigilatorAssignment Assign(
        Guid examId,
        Guid examSessionId,
        Guid sessionRoomId,
        Guid staffId,
        int slotNumber,
        string snapshotStaffCode,
        string snapshotStaffFullName,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(sessionRoomId != Guid.Empty && staffId != Guid.Empty, "INVIGILATOR_IDS_REQUIRED", "Thiếu thông tin phòng thi hoặc cán bộ coi thi.");
        Guard.Ensure(
            slotNumber is 1 or 2,
            "INVIGILATOR_SLOT_INVALID",
            "Mỗi phòng thi cố định đúng 2 vị trí cán bộ coi thi (Cán bộ coi thi số 1 và Cán bộ coi thi số 2) (FR-EX-012).");

        return new InvigilatorAssignment
        {
            Id = Guid.NewGuid(),
            ExamId = examId,
            ExamSessionId = examSessionId,
            SessionRoomId = sessionRoomId,
            StaffId = staffId,
            SlotNumber = slotNumber,
            SnapshotStaffCode = Guard.AgainstNullOrWhiteSpace(snapshotStaffCode, "INVIGILATOR_CODE_REQUIRED", "Thiếu mã cán bộ coi thi."),
            SnapshotStaffFullName = Guard.AgainstNullOrWhiteSpace(snapshotStaffFullName, "INVIGILATOR_NAME_REQUIRED", "Thiếu họ tên cán bộ coi thi."),
            IsActive = true,
            AssignedAt = now,
            AssignedBy = actor
        };
    }

    public void Revoke(DateTimeOffset now, string? actor, string? reason)
    {
        IsActive = false;
        RevokedAt = now;
        RevokedBy = actor;
        RevokeReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public static void EnsureExactTwoDistinctInvigilators(
        string roomCode,
        Guid firstStaffId,
        Guid secondStaffId)
    {
        Guard.Ensure(
            firstStaffId != Guid.Empty && secondStaffId != Guid.Empty,
            "INVIGILATOR_PAIR_INCOMPLETE",
            $"Phòng thi '{roomCode}' bắt buộc phải phân công đủ 2 cán bộ coi thi cố định (FR-EX-012, SRS Mục 4 #4).");

        Guard.Ensure(
            firstStaffId != secondStaffId,
            "INVIGILATOR_DUPLICATE_IN_SAME_ROOM",
            $"Hai vị trí cán bộ coi thi của phòng '{roomCode}' phải là hai cán bộ khác nhau.");
    }
}

/// <summary>
/// Mandatory Faculty Lecturer presence assignment for Oral examination rooms ([Examination].[RequiredLecturerAssignments])
/// (SRS FR-EX-013: Oral exams require at least one lecturer belonging to the teaching Faculty in each room; QLĐT still enters CP).
/// </summary>
public sealed class RequiredLecturerAssignment : EntityBase
{
    public Guid ExamId { get; private set; }
    public Guid ExamSessionId { get; private set; }
    public Guid SessionRoomId { get; private set; }
    public Guid LecturerId { get; private set; }
    public Guid StaffId { get; private set; }
    public Guid FacultyId { get; private set; }

    public string SnapshotStaffCode { get; private set; } = string.Empty;
    public string SnapshotLecturerFullName { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    public DateTimeOffset AssignedAt { get; private set; }
    public string? AssignedBy { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public string? RevokedBy { get; private set; }

    private RequiredLecturerAssignment()
    {
    }

    public static RequiredLecturerAssignment Assign(
        Guid examId,
        Guid examSessionId,
        Guid sessionRoomId,
        Guid lecturerId,
        Guid staffId,
        Guid lecturerFacultyId,
        Guid requiredSubjectFacultyId,
        string snapshotStaffCode,
        string snapshotLecturerFullName,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(
            lecturerFacultyId == requiredSubjectFacultyId,
            "ORAL_LECTURER_WRONG_FACULTY",
            $"Giảng viên '{snapshotLecturerFullName}' không thuộc Khoa chuyên môn phụ trách môn thi vấn đáp này (FR-EX-013).");

        return new RequiredLecturerAssignment
        {
            Id = Guid.NewGuid(),
            ExamId = examId,
            ExamSessionId = examSessionId,
            SessionRoomId = sessionRoomId,
            LecturerId = lecturerId,
            StaffId = staffId,
            FacultyId = lecturerFacultyId,
            SnapshotStaffCode = Guard.AgainstNullOrWhiteSpace(snapshotStaffCode, "ORAL_LECTURER_CODE_REQUIRED", "Thiếu mã giảng viên."),
            SnapshotLecturerFullName = Guard.AgainstNullOrWhiteSpace(snapshotLecturerFullName, "ORAL_LECTURER_NAME_REQUIRED", "Thiếu họ tên giảng viên."),
            IsActive = true,
            AssignedAt = now,
            AssignedBy = actor
        };
    }

    public void Revoke(DateTimeOffset now, string? actor)
    {
        IsActive = false;
        RevokedAt = now;
        RevokedBy = actor;
    }
}

/// <summary>
/// Strictly append-only, immutable audit/version log for examination schedule modifications and candidate removals
/// ([Examination].[ExamScheduleChangeHistories]) (SRS FR-EX-019..022).
/// </summary>
public sealed class ExamScheduleChangeHistory : EntityBase
{
    public Guid ExamId { get; private set; }
    public Guid? SubjectExamId { get; private set; }
    public Guid? ExamSessionId { get; private set; }
    public Guid? SessionRoomId { get; private set; }
    public Guid? StudentId { get; private set; }

    public ExamScheduleChangeType ChangeType { get; private set; }
    public string? BeforeSnapshotJson { get; private set; }
    public string? AfterSnapshotJson { get; private set; }
    public string Reason { get; private set; } = string.Empty;

    public Guid? ActorUserId { get; private set; }
    public string ActorUserName { get; private set; } = string.Empty;
    public string ActorFullName { get; private set; } = string.Empty;
    public DateTimeOffset ChangedAt { get; private set; }

    private ExamScheduleChangeHistory()
    {
    }

    public static ExamScheduleChangeHistory Record(
        Guid examId,
        Guid? subjectExamId,
        Guid? examSessionId,
        Guid? sessionRoomId,
        Guid? studentId,
        ExamScheduleChangeType changeType,
        string? beforeSnapshotJson,
        string? afterSnapshotJson,
        string reason,
        Guid? actorUserId,
        string actorUserName,
        string actorFullName,
        DateTimeOffset changedAt)
    {
        Guard.Ensure(examId != Guid.Empty, "EXAM_HISTORY_EXAM_REQUIRED", "Thiếu mã kỳ thi khi ghi lịch sử thay đổi.");

        return new ExamScheduleChangeHistory
        {
            Id = Guid.NewGuid(),
            ExamId = examId,
            SubjectExamId = subjectExamId,
            ExamSessionId = examSessionId,
            SessionRoomId = sessionRoomId,
            StudentId = studentId,
            ChangeType = changeType,
            BeforeSnapshotJson = beforeSnapshotJson,
            AfterSnapshotJson = afterSnapshotJson,
            Reason = Guard.AgainstExceedingLength(
                Guard.AgainstNullOrWhiteSpace(reason, "EXAM_HISTORY_REASON_REQUIRED", "Thiếu nội dung lý do khi ghi lịch sử kỳ thi."),
                500,
                "EXAM_HISTORY_REASON_TOO_LONG",
                "Lý do lịch sử kỳ thi không vượt quá 500 ký tự."),
            ActorUserId = actorUserId,
            ActorUserName = Guard.AgainstNullOrWhiteSpace(actorUserName, "EXAM_HISTORY_ACTOR_REQUIRED", "Thiếu tài khoản người thực hiện."),
            ActorFullName = Guard.AgainstNullOrWhiteSpace(actorFullName, "EXAM_HISTORY_FULLNAME_REQUIRED", "Thiếu họ tên người thực hiện."),
            ChangedAt = changedAt
        };
    }
}
