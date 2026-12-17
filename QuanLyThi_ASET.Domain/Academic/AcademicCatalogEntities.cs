using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Academic;

/// <summary>
/// Academic Year ([Academic].[AcademicYears]) (SRS FR-ACA-001).
/// Hierarchy: AcademicYear -> Semester -> CourseOffering.
/// </summary>
public sealed class AcademicYear : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public bool IsCurrent { get; private set; }
    public bool IsActive { get; private set; } = true;

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private AcademicYear()
    {
    }

    public static AcademicYear Create(
        string code,
        string name,
        DateOnly startDate,
        DateOnly endDate,
        bool isCurrent,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        var cleanCode = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(code, "ACADEMIC_YEAR_CODE_REQUIRED", "Mã năm học không được để trống.").ToUpperInvariant(),
            32,
            "ACADEMIC_YEAR_CODE_TOO_LONG",
            "Mã năm học không vượt quá 32 ký tự.");

        var cleanName = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "ACADEMIC_YEAR_NAME_REQUIRED", "Tên năm học không được để trống."),
            150,
            "ACADEMIC_YEAR_NAME_TOO_LONG",
            "Tên năm học không vượt quá 150 ký tự.");

        Guard.Ensure(
            endDate > startDate,
            "ACADEMIC_YEAR_INVALID_DATES",
            "Ngày kết thúc năm học phải lớn hơn ngày bắt đầu.");

        var year = new AcademicYear
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            Code = cleanCode,
            Name = cleanName,
            StartDate = startDate,
            EndDate = endDate,
            IsCurrent = isCurrent,
            IsActive = true
        };

        year.MarkCreated(now, actor);
        return year;
    }

    public void Update(
        string name,
        DateOnly startDate,
        DateOnly endDate,
        bool isCurrent,
        bool isActive,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(endDate > startDate, "ACADEMIC_YEAR_INVALID_DATES", "Ngày kết thúc năm học phải lớn hơn ngày bắt đầu.");

        Name = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "ACADEMIC_YEAR_NAME_REQUIRED", "Tên năm học không được để trống."),
            150,
            "ACADEMIC_YEAR_NAME_TOO_LONG",
            "Tên năm học không vượt quá 150 ký tự.");
        StartDate = startDate;
        EndDate = endDate;
        IsCurrent = isCurrent;
        IsActive = isActive;
        MarkUpdated(now, actor);
    }

    public void ClearCurrentFlag(DateTimeOffset now, string? actor)
    {
        if (!IsCurrent)
        {
            return;
        }

        IsCurrent = false;
        MarkUpdated(now, actor);
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
        IsDeleted = true;
        IsActive = false;
        IsCurrent = false;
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
/// Semester belonging to an AcademicYear ([Academic].[Semesters]) (SRS FR-ACA-001).
/// </summary>
public sealed class Semester : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public Guid AcademicYearId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public int TermNumber { get; private set; } = 1;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public bool IsCurrent { get; private set; }
    public bool IsActive { get; private set; } = true;

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private Semester()
    {
    }

    public static Semester Create(
        Guid academicYearId,
        string code,
        string name,
        int termNumber,
        DateOnly startDate,
        DateOnly endDate,
        bool isCurrent,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        Guard.Ensure(academicYearId != Guid.Empty, "SEMESTER_YEAR_REQUIRED", "Học kỳ bắt buộc phải gắn với một Năm học.");
        Guard.Ensure(termNumber is >= 1 and <= 4, "SEMESTER_INVALID_TERM", "Thứ tự học kỳ trong năm phải từ 1 đến 4.");
        Guard.Ensure(endDate > startDate, "SEMESTER_INVALID_DATES", "Ngày kết thúc học kỳ phải lớn hơn ngày bắt đầu.");

        var cleanCode = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(code, "SEMESTER_CODE_REQUIRED", "Mã học kỳ không được để trống.").ToUpperInvariant(),
            40,
            "SEMESTER_CODE_TOO_LONG",
            "Mã học kỳ không vượt quá 40 ký tự.");

        var cleanName = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "SEMESTER_NAME_REQUIRED", "Tên học kỳ không được để trống."),
            150,
            "SEMESTER_NAME_TOO_LONG",
            "Tên học kỳ không vượt quá 150 ký tự.");

        var semester = new Semester
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            AcademicYearId = academicYearId,
            Code = cleanCode,
            Name = cleanName,
            TermNumber = termNumber,
            StartDate = startDate,
            EndDate = endDate,
            IsCurrent = isCurrent,
            IsActive = true
        };

        semester.MarkCreated(now, actor);
        return semester;
    }

    public void Update(
        string name,
        int termNumber,
        DateOnly startDate,
        DateOnly endDate,
        bool isCurrent,
        bool isActive,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(termNumber is >= 1 and <= 4, "SEMESTER_INVALID_TERM", "Thứ tự học kỳ phải từ 1 đến 4.");
        Guard.Ensure(endDate > startDate, "SEMESTER_INVALID_DATES", "Ngày kết thúc học kỳ phải lớn hơn ngày bắt đầu.");

        Name = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "SEMESTER_NAME_REQUIRED", "Tên học kỳ không được để trống."),
            150,
            "SEMESTER_NAME_TOO_LONG",
            "Tên học kỳ không vượt quá 150 ký tự.");
        TermNumber = termNumber;
        StartDate = startDate;
        EndDate = endDate;
        IsCurrent = isCurrent;
        IsActive = isActive;
        MarkUpdated(now, actor);
    }

    public void ClearCurrentFlag(DateTimeOffset now, string? actor)
    {
        if (!IsCurrent)
        {
            return;
        }

        IsCurrent = false;
        MarkUpdated(now, actor);
    }

    public void SoftDelete(DateTimeOffset timestamp, string? actor)
    {
        IsDeleted = true;
        IsActive = false;
        IsCurrent = false;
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
/// Subject catalog entry ([Academic].[Subjects]) (SRS FR-ACA-001, FR-DATA-009, SOURCE_REQUIREMENTS Section 3.2).
/// Strictly omits credits and lecture/practice hours as required by scope boundaries.
/// Includes DefaultHasPractice flag solely to select the 3-part vs 4-part BP formula (FR-GR-007).
/// </summary>
public sealed class Subject : AuditableEntity, ISoftDeletable, IConcurrencyTracked
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public Guid FacultyId { get; private set; }
    public bool DefaultHasPractice { get; private set; }
    public string? Description { get; private set; }
    public bool IsActive { get; private set; } = true;

    public bool IsDeleted { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }
    public string? DeletedBy { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private Subject()
    {
    }

    public static string GenerateCode(string facultyCode, int sequenceNumber)
    {
        var cleanFac = string.IsNullOrWhiteSpace(facultyCode)
            ? "MH"
            : facultyCode.Trim().ToUpperInvariant().Replace("K-", "", StringComparison.Ordinal);
        return $"{cleanFac}-{sequenceNumber:000}";
    }

    public static Subject Create(
        string code,
        string name,
        Guid facultyId,
        bool defaultHasPractice,
        string? description,
        DateTimeOffset now,
        string? actor,
        Guid? explicitId = null)
    {
        Guard.Ensure(facultyId != Guid.Empty, "SUBJECT_FACULTY_REQUIRED", "Môn học bắt buộc phải gắn với Khoa phụ trách.");

        var cleanCode = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(code, "SUBJECT_CODE_REQUIRED", "Mã môn học không được để trống.").ToUpperInvariant(),
            40,
            "SUBJECT_CODE_TOO_LONG",
            "Mã môn học không vượt quá 40 ký tự.");

        var cleanName = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "SUBJECT_NAME_REQUIRED", "Tên môn học không được để trống."),
            200,
            "SUBJECT_NAME_TOO_LONG",
            "Tên môn học không vượt quá 200 ký tự.");

        var subject = new Subject
        {
            Id = explicitId is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
            Code = cleanCode,
            Name = cleanName,
            FacultyId = facultyId,
            DefaultHasPractice = defaultHasPractice,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            IsActive = true
        };

        subject.MarkCreated(now, actor);
        return subject;
    }

    public void Update(
        string name,
        Guid facultyId,
        bool defaultHasPractice,
        string? description,
        bool isActive,
        DateTimeOffset now,
        string? actor)
    {
        Guard.Ensure(facultyId != Guid.Empty, "SUBJECT_FACULTY_REQUIRED", "Môn học bắt buộc phải gắn với Khoa phụ trách.");

        Name = Guard.AgainstExceedingLength(
            Guard.AgainstNullOrWhiteSpace(name, "SUBJECT_NAME_REQUIRED", "Tên môn học không được để trống."),
            200,
            "SUBJECT_NAME_TOO_LONG",
            "Tên môn học không vượt quá 200 ký tự.");
        FacultyId = facultyId;
        DefaultHasPractice = defaultHasPractice;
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
