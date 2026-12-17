using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Personnel;

/// <summary>
/// Academic Faculty ([Personnel].[Faculties]) (SRS FR-DATA-004).
/// Note: Only Faculty level exists; Sub-departments (Bộ môn) are explicitly excluded from scope.
/// </summary>
public sealed class Faculty : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; } = true;

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private Faculty()
    {
    }

    public static Faculty Create(
        string code,
        string name,
        string? description,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        var cleanCode = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(code, "FACULTY_CODE_REQUIRED", "Mã khoa không được để trống.").ToUpperInvariant(),
            32,
            "FACULTY_CODE_TOO_LONG",
            "Mã khoa không được vượt quá 32 ký tự.");

        var cleanName = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "FACULTY_NAME_REQUIRED", "Tên khoa không được để trống."),
            200,
            "FACULTY_NAME_TOO_LONG",
            "Tên khoa không được vượt quá 200 ký tự.");

        var faculty = new Faculty
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            Code = cleanCode,
            Name = cleanName,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsActive = true
        };

        faculty.MarkCreated(now, actor);
        return faculty;
    }

    public void Update(string name, string? description, bool isActive, DateTimeOffset now, string? actor)
    {
        Name = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "FACULTY_NAME_REQUIRED", "Tên khoa không được để trống."),
            200,
            "FACULTY_NAME_TOO_LONG",
            "Tên khoa không được vượt quá 200 ký tự.");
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
/// Staff / Officer profile ([Personnel].[Staff]) covering PQLHV officers, Homeroom teachers,
/// QLĐT officers, Invigilators, and Faculty staff.
/// </summary>
public sealed class Staff : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string StaffCode { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string GivenName { get; private set; } = string.Empty;
    public string FamilyAndMiddleName { get; private set; } = string.Empty;
    public Gender Gender { get; private set; } = Gender.Male;
    public DateOnly? DateOfBirth { get; private set; }
    public string? Email { get; private set; }
    public string? PhoneNumber { get; private set; }
    public string UnitName { get; private set; } = string.Empty;
    public string? PositionTitle { get; private set; }
    public Guid? FacultyId { get; private set; }
    public Guid? UserId { get; private set; }
    public bool IsActive { get; private set; } = true;

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private Staff()
    {
    }

    public static Staff Create(
        string staffCode,
        string fullName,
        Gender gender,
        DateOnly? dateOfBirth,
        string? email,
        string? phoneNumber,
        string unitName,
        string? positionTitle,
        Guid? facultyId,
        Guid? userId,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        var cleanCode = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(staffCode, "STAFF_CODE_REQUIRED", "Mã cán bộ không được để trống.").ToUpperInvariant(),
            50,
            "STAFF_CODE_TOO_LONG",
            "Mã cán bộ không vượt quá 50 ký tự.");

        var (normalizedFull, given, familyMiddle) = VietnameseNameParser.Parse(fullName);
        var cleanUnit = Guard.AgainstNullOrWhiteSpace(unitName, "STAFF_UNIT_REQUIRED", "Đơn vị công tác của cán bộ không được để trống.");

        var staff = new Staff
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            StaffCode = cleanCode,
            FullName = normalizedFull,
            GivenName = given,
            FamilyAndMiddleName = familyMiddle,
            Gender = gender,
            DateOfBirth = dateOfBirth,
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim(),
            UnitName = cleanUnit,
            PositionTitle = string.IsNullOrWhiteSpace(positionTitle) ? null : positionTitle.Trim(),
            FacultyId = facultyId is { } fid && fid != Guid.Empty ? fid : null,
            UserId = userId is { } uid && uid != Guid.Empty ? uid : null,
            IsActive = true
        };

        staff.MarkCreated(now, actor);
        return staff;
    }

    public void UpdateProfile(
        string fullName,
        Gender gender,
        DateOnly? dateOfBirth,
        string? email,
        string? phoneNumber,
        string unitName,
        string? positionTitle,
        Guid? facultyId,
        Guid? userId,
        bool isActive,
        DateTimeOffset now,
        string? actor)
    {
        var (normalizedFull, given, familyMiddle) = VietnameseNameParser.Parse(fullName);
        FullName = normalizedFull;
        GivenName = given;
        FamilyAndMiddleName = familyMiddle;
        Gender = gender;
        DateOfBirth = dateOfBirth;
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
        UnitName = Guard.AgainstNullOrWhiteSpace(unitName, "STAFF_UNIT_REQUIRED", "Đơn vị công tác không được để trống.");
        PositionTitle = string.IsNullOrWhiteSpace(positionTitle) ? null : positionTitle.Trim();
        FacultyId = facultyId is { } fid && fid != Guid.Empty ? fid : null;
        UserId = userId is { } uid && uid != Guid.Empty ? uid : null;
        IsActive = isActive;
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
/// Lecturer profile ([Personnel].[Lecturers]) linked 1-1 to Staff and belonging to EXACTLY ONE Faculty (SRS FR-DATA-004).
/// </summary>
public sealed class Lecturer : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public Guid StaffId { get; private set; }
    public Guid FacultyId { get; private set; }
    public string? AcademicTitle { get; private set; }
    public string? Specialization { get; private set; }
    public bool IsActive { get; private set; } = true;

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private Lecturer()
    {
    }

    public static Lecturer Create(
        Guid staffId,
        Guid facultyId,
        string? academicTitle,
        string? specialization,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        Guard.Ensure(staffId != Guid.Empty, "LECTURER_STAFF_REQUIRED", "Giảng viên bắt buộc phải liên kết với một hồ sơ cán bộ.");
        Guard.Ensure(facultyId != Guid.Empty, "LECTURER_FACULTY_REQUIRED", "Mỗi giảng viên bắt buộc phải thuộc đúng một Khoa (FR-DATA-004).");

        var lecturer = new Lecturer
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            StaffId = staffId,
            FacultyId = facultyId,
            AcademicTitle = string.IsNullOrWhiteSpace(academicTitle) ? null : academicTitle.Trim(),
            Specialization = string.IsNullOrWhiteSpace(specialization) ? null : specialization.Trim(),
            IsActive = true
        };

        lecturer.MarkCreated(now, actor);
        return lecturer;
    }

    public void Update(
        Guid facultyId,
        string? academicTitle,
        string? specialization,
        bool isActive,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(facultyId != Guid.Empty, "LECTURER_FACULTY_REQUIRED", "Mỗi giảng viên bắt buộc phải thuộc đúng một Khoa (FR-DATA-004).");

        FacultyId = facultyId;
        AcademicTitle = string.IsNullOrWhiteSpace(academicTitle) ? null : academicTitle.Trim();
        Specialization = string.IsNullOrWhiteSpace(specialization) ? null : specialization.Trim();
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
