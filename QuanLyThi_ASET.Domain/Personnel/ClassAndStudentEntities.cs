using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Personnel;

/// <summary>
/// Unified class entity persisted in [Personnel].[Classes] with Type = PLATOON | CUSTOM (SRS FR-DATA-005, ADR-009).
/// Supports user-entered or system-generated unique code (FR-DATA-009).
/// </summary>
public sealed class SchoolClass : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public ClassType Type { get; private set; }
    public string? CohortName { get; private set; }
    public string? Description { get; private set; }
    public bool IsActive { get; private set; } = true;

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private SchoolClass()
    {
    }

    public static string GenerateCode(ClassType type, DateTimeOffset now, int sequenceNumber)
    {
        var prefix = type == ClassType.Platoon ? "B" : "GRP";
        return $"{prefix}-{now.Year % 100:00}-{sequenceNumber:000}";
    }

    public static SchoolClass Create(
        string code,
        string name,
        ClassType type,
        string? cohortName,
        string? description,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        var cleanCode = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(code, "CLASS_CODE_REQUIRED", "Mã lớp không được để trống.").ToUpperInvariant(),
            40,
            "CLASS_CODE_TOO_LONG",
            "Mã lớp không vượt quá 40 ký tự.");

        var cleanName = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "CLASS_NAME_REQUIRED", "Tên lớp không được để trống."),
            200,
            "CLASS_NAME_TOO_LONG",
            "Tên lớp không vượt quá 200 ký tự.");

        var schoolClass = new SchoolClass
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            Code = cleanCode,
            Name = cleanName,
            Type = type,
            CohortName = string.IsNullOrWhiteSpace(cohortName) ? null : cohortName.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsActive = true
        };

        schoolClass.MarkCreated(now, actor);
        return schoolClass;
    }

    public void Update(string name, string? cohortName, string? description, bool isActive, DateTimeOffset now, string? actor)
    {
        Name = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "CLASS_NAME_REQUIRED", "Tên lớp không được để trống."),
            200,
            "CLASS_NAME_TOO_LONG",
            "Tên lớp không vượt quá 200 ký tự.");
        CohortName = string.IsNullOrWhiteSpace(cohortName) ? null : cohortName.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        IsActive = isActive;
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
/// Student academic profile ([Personnel].[Students]) (SRS FR-DATA-001..003, FR-DATA-006).
/// Every student has exactly one active PLATOON class and optional phone/email.
/// </summary>
public sealed class Student : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string StudentCode { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string GivenName { get; private set; } = string.Empty;
    public string FamilyAndMiddleName { get; private set; } = string.Empty;
    public DateOnly DateOfBirth { get; private set; }
    public Gender Gender { get; private set; }
    public string Hometown { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }
    public string? Email { get; private set; }
    public Guid CurrentPlatoonClassId { get; private set; }
    public StudentStatus Status { get; private set; } = StudentStatus.Studying;
    public Guid? UserId { get; private set; }

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private Student()
    {
    }

    public static Student Create(
        string studentCode,
        string fullName,
        DateOnly dateOfBirth,
        Gender gender,
        string hometown,
        string? phoneNumber,
        string? email,
        Guid initialPlatoonClassId,
        StudentStatus initialStatus,
        Guid? userId,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        var cleanCode = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(studentCode, "STUDENT_CODE_REQUIRED", "Mã học viên không được để trống.").ToUpperInvariant(),
            50,
            "STUDENT_CODE_TOO_LONG",
            "Mã học viên không vượt quá 50 ký tự.");

        Guard.Ensure(
            initialPlatoonClassId != Guid.Empty,
            "STUDENT_PLATOON_REQUIRED",
            "Mỗi học viên bắt buộc phải thuộc đúng một lớp quản lý/trung đội (PLATOON) (FR-DATA-006).");

        var (normalizedFull, given, familyMiddle) = VietnameseNameParser.Parse(fullName);
        var cleanHometown = Guard.AgainstNullOrWhiteSpace(hometown, "STUDENT_HOMETOWN_REQUIRED", "Quê quán của học viên không được để trống.");

        var student = new Student
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            StudentCode = cleanCode,
            FullName = normalizedFull,
            GivenName = given,
            FamilyAndMiddleName = familyMiddle,
            DateOfBirth = dateOfBirth,
            Gender = gender,
            Hometown = cleanHometown,
            PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            CurrentPlatoonClassId = initialPlatoonClassId,
            Status = initialStatus,
            UserId = userId is { } uid && uid != Guid.Empty ? uid : null
        };

        student.MarkCreated(now, actor);
        return student;
    }

    public void UpdateProfile(
        string fullName,
        DateOnly dateOfBirth,
        Gender gender,
        string hometown,
        string? phoneNumber,
        string? email,
        Guid? userId,
        DateTimeOffset now,
        string? actor)
    {
        var (normalizedFull, given, familyMiddle) = VietnameseNameParser.Parse(fullName);
        FullName = normalizedFull;
        GivenName = given;
        FamilyAndMiddleName = familyMiddle;
        DateOfBirth = dateOfBirth;
        Gender = gender;
        Hometown = Guard.AgainstNullOrWhiteSpace(hometown, "STUDENT_HOMETOWN_REQUIRED", "Quê quán của học viên không được để trống.");
        PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        UserId = userId is { } uid && uid != Guid.Empty ? uid : null;
        MarkUpdated(now, actor);
    }

    public StudentStatusHistory ChangeStatus(
        StudentStatus newStatus,
        DateOnly effectiveDate,
        string reason,
        DateTimeOffset now,
        string actor)
    {
        Guard.Ensure(
            newStatus != Status,
            "STUDENT_STATUS_UNCHANGED",
            "Trạng thái mới của học viên trùng với trạng thái hiện tại.");

        var cleanReason = Guard.AgainstNullOrWhiteSpace(
            reason,
            "STUDENT_STATUS_REASON_REQUIRED",
            "Bắt buộc nhập lý do khi thay đổi trạng thái học tập của học viên (FR-DATA-003).");

        var oldStatus = Status;
        Status = newStatus;
        MarkUpdated(now, actor);

        return StudentStatusHistory.Create(
            Id,
            oldStatus,
            newStatus,
            effectiveDate,
            cleanReason,
            now,
            actor);
    }

    public void ApplyPlatoonTransfer(Guid newPlatoonClassId, DateTimeOffset now, string? actor)
    {
        Guard.Ensure(
            newPlatoonClassId != Guid.Empty && newPlatoonClassId != CurrentPlatoonClassId,
            "STUDENT_INVALID_NEW_PLATOON",
            "Lớp quản lý (PLATOON) chuyển đến phải hợp lệ và khác lớp hiện tại.");

        CurrentPlatoonClassId = newPlatoonClassId;
        MarkUpdated(now, actor);
    }

    public void LinkUserAccount(Guid? userId, DateTimeOffset now, string? actor)
    {
        UserId = userId is { } uid && uid != Guid.Empty ? uid : null;
        MarkUpdated(now, actor);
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
}

/// <summary>
/// Immutable historical record of student status transitions ([Personnel].[StudentStatusHistories]) (SRS FR-DATA-003).
/// </summary>
public sealed class StudentStatusHistory : EntityBase
{
    public Guid StudentId { get; private set; }
    public StudentStatus? PreviousStatus { get; private set; }
    public StudentStatus NewStatus { get; private set; }
    public DateOnly EffectiveDate { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTimeOffset ChangedAt { get; private set; }
    public string ChangedBy { get; private set; } = string.Empty;

    private StudentStatusHistory()
    {
    }

    public static StudentStatusHistory Create(
        Guid studentId,
        StudentStatus? previousStatus,
        StudentStatus newStatus,
        DateOnly effectiveDate,
        string reason,
        DateTimeOffset changedAt,
        string changedBy)
    {
        Guard.Ensure(studentId != Guid.Empty, "STATUS_HISTORY_STUDENT_REQUIRED", "Mã học viên không hợp lệ.");

        return new StudentStatusHistory
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            EffectiveDate = effectiveDate,
            Reason = Guard.AgainstNullOrWhiteSpace(reason, "STATUS_HISTORY_REASON_REQUIRED", "Lý do thay đổi trạng thái không được để trống."),
            ChangedAt = changedAt,
            ChangedBy = Guard.AgainstNullOrWhiteSpace(changedBy, "STATUS_HISTORY_ACTOR_REQUIRED", "Người thực hiện không được để trống.")
        };
    }
}

/// <summary>
/// Time-bounded Student-Class membership history ([Personnel].[ClassMemberships]) (SRS FR-DATA-006, FR-DATA-007).
/// Stores ClassType directly to enable a SQL Server filtered unique index guaranteeing at most 1 active PLATOON per student.
/// </summary>
public sealed class ClassMembership : EntityBase
{
    public Guid StudentId { get; private set; }
    public Guid ClassId { get; private set; }
    public ClassType ClassType { get; private set; }
    public DateTimeOffset StartDate { get; private set; }
    public DateTimeOffset? EndDate { get; private set; }
    public string CreatedBy { get; private set; } = string.Empty;
    public string? EndedBy { get; private set; }
    public string? Reason { get; private set; }
    public string? EndReason { get; private set; }

    public bool IsActive => EndDate is null;

    private ClassMembership()
    {
    }

    public static ClassMembership Enroll(
        Guid studentId,
        Guid classId,
        ClassType classType,
        DateTimeOffset startDate,
        string createdBy,
        string? reason = null)
    {
        Guard.Ensure(studentId != Guid.Empty, "MEMBERSHIP_STUDENT_REQUIRED", "Mã học viên không hợp lệ.");
        Guard.Ensure(classId != Guid.Empty, "MEMBERSHIP_CLASS_REQUIRED", "Mã lớp không hợp lệ.");

        return new ClassMembership
        {
            Id = Guid.NewGuid(),
            StudentId = studentId,
            ClassId = classId,
            ClassType = classType,
            StartDate = startDate,
            EndDate = null,
            CreatedBy = Guard.AgainstNullOrWhiteSpace(createdBy, "MEMBERSHIP_ACTOR_REQUIRED", "Thiếu thông tin người thực hiện."),
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
        };
    }

    public void EndMembership(DateTimeOffset endDate, string endedBy, string reason)
    {
        Guard.Ensure(EndDate is null, "MEMBERSHIP_ALREADY_ENDED", "Thành viên lớp này đã kết thúc hiệu lực trước đó.");
        Guard.Ensure(endDate >= StartDate, "MEMBERSHIP_INVALID_END_DATE", "Thời điểm kết thúc membership không được nhỏ hơn thời điểm bắt đầu.");

        EndDate = endDate;
        EndedBy = Guard.AgainstNullOrWhiteSpace(endedBy, "MEMBERSHIP_ACTOR_REQUIRED", "Thiếu thông tin người kết thúc membership.");
        EndReason = Guard.AgainstNullOrWhiteSpace(reason, "MEMBERSHIP_END_REASON_REQUIRED", "Bắt buộc nhập lý do khi chuyển hoặc kết thúc thành viên lớp.");
    }
}

/// <summary>
/// Time-bounded Homeroom Teacher assignment history ([Personnel].[HomeroomAssignments]) (SRS FR-DATA-007, FR-DATA-008).
/// A class has at most ONE active homeroom teacher at any moment; one officer can manage multiple classes.
/// </summary>
public sealed class HomeroomAssignment : EntityBase
{
    public Guid ClassId { get; private set; }
    public Guid StaffId { get; private set; }
    public DateTimeOffset StartAt { get; private set; }
    public DateTimeOffset? EndAt { get; private set; }
    public string AssignedBy { get; private set; } = string.Empty;
    public string? EndedBy { get; private set; }
    public string? Reason { get; private set; }
    public string? EndReason { get; private set; }

    public bool IsActive => EndAt is null;

    private HomeroomAssignment()
    {
    }

    public static HomeroomAssignment Assign(
        Guid classId,
        Guid staffId,
        DateTimeOffset startAt,
        string assignedBy,
        string? reason = null)
    {
        Guard.Ensure(classId != Guid.Empty, "HOMEROOM_CLASS_REQUIRED", "Mã lớp phân công chủ nhiệm không hợp lệ.");
        Guard.Ensure(staffId != Guid.Empty, "HOMEROOM_STAFF_REQUIRED", "Mã cán bộ chủ nhiệm không hợp lệ.");

        return new HomeroomAssignment
        {
            Id = Guid.NewGuid(),
            ClassId = classId,
            StaffId = staffId,
            StartAt = startAt,
            EndAt = null,
            AssignedBy = Guard.AgainstNullOrWhiteSpace(assignedBy, "HOMEROOM_ACTOR_REQUIRED", "Thiếu người thực hiện phân công chủ nhiệm."),
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()
        };
    }

    public void EndAssignment(DateTimeOffset endAt, string endedBy, string reason)
    {
        Guard.Ensure(EndAt is null, "HOMEROOM_ALREADY_ENDED", "Phân công chủ nhiệm này đã kết thúc trước đó.");
        Guard.Ensure(endAt >= StartAt, "HOMEROOM_INVALID_END_DATE", "Thời điểm kết thúc không được nhỏ hơn thời điểm bắt đầu.");

        EndAt = endAt;
        EndedBy = Guard.AgainstNullOrWhiteSpace(endedBy, "HOMEROOM_ACTOR_REQUIRED", "Thiếu thông tin người kết thúc phân công.");
        EndReason = Guard.AgainstNullOrWhiteSpace(reason, "HOMEROOM_END_REASON_REQUIRED", "Bắt buộc nhập lý do kết thúc hoặc thay đổi chủ nhiệm.");
    }

    public static void EnsureNoTimeOverlap(
        IEnumerable<HomeroomAssignment> existingAssignmentsForClass,
        DateTimeOffset candidateStart,
        DateTimeOffset? candidateEnd = null)
    {
        var effectiveCandidateEnd = candidateEnd ?? DateTimeOffset.MaxValue;

        foreach (var existing in existingAssignmentsForClass)
        {
            var existingEnd = existing.EndAt ?? DateTimeOffset.MaxValue;
            // Strict half-open interval overlap check: [StartAt, EndAt)
            if (candidateStart < existingEnd && existing.StartAt < effectiveCandidateEnd)
            {
                throw new DomainException(
                    "HOMEROOM_TIME_OVERLAP",
                    "Khoảng thời gian phân công chủ nhiệm bị chồng lấn với một phân công khác của lớp này (FR-DATA-008).");
            }
        }
    }
}
