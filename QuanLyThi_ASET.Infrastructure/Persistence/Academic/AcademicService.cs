using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

/// <summary>
/// Implements Academic Years, Semesters, Subjects, Course Offerings, Lecturer Assignments (1 Main + N Supporting),
/// Snapshot Rosters (isolated from subsequent class transfers), Roster Change Histories, and Lifecycle State Transitions
/// with strict Data Scope enforcement and atomic [Identity] DataScope synchronization.
/// </summary>
public sealed class AcademicService(
    AcademicDbContext academicDb,
    PersonnelDbContext personnelDb,
    IdentityDbContext identityDb,
    ICurrentUserService currentUser,
    IDataScopeService dataScopeService,
    IAuditService auditService,
    IBusinessClock clock) : IAcademicService
{
    // =========================================================================
    // 1. ACADEMIC YEARS & SEMESTERS
    // =========================================================================

    public async Task<IReadOnlyList<AcademicYearItemDto>> GetAcademicYearsAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = academicDb.AcademicYears.AsNoTracking();
        if (!includeInactive)
        {
            dbQuery = dbQuery.Where(y => y.IsActive);
        }

        var years = await dbQuery
            .OrderByDescending(y => y.StartDate)
            .ToListAsync(cancellationToken);

        var yearIds = years.Select(y => y.Id).ToList();
        var semesterCounts = await academicDb.Semesters
            .AsNoTracking()
            .Where(s => yearIds.Contains(s.AcademicYearId))
            .GroupBy(s => s.AcademicYearId)
            .Select(g => new { YearId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.YearId, x => x.Count, cancellationToken);

        return years.Select(y => new AcademicYearItemDto(
            y.Id,
            y.Code,
            y.Name,
            y.StartDate,
            y.EndDate,
            y.IsCurrent,
            y.IsActive,
            semesterCounts.GetValueOrDefault(y.Id, 0))).ToList();
    }

    public async Task<Guid> CreateAcademicYearAsync(
        CreateAcademicYearCommand command,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = command.Code.Trim().ToUpperInvariant();
        var duplicate = await academicDb.AcademicYears.AnyAsync(y => y.Code == cleanCode, cancellationToken);
        Guard.Ensure(!duplicate, "ACADEMIC_YEAR_CODE_EXISTS", $"Mã năm học '{cleanCode}' đã tồn tại.");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName;

        if (command.IsCurrent)
        {
            await ClearOtherCurrentAcademicYearsAsync(null, now, actor, cancellationToken);
        }

        var year = AcademicYear.Create(
            cleanCode,
            command.Name,
            command.StartDate,
            command.EndDate,
            command.IsCurrent,
            now,
            actor);

        academicDb.AcademicYears.Add(year);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "ACADEMIC_YEAR_CREATED",
            "AcademicYear",
            year.Id.ToString(),
            afterState: new { year.Code, year.Name, year.StartDate, year.EndDate, year.IsCurrent },
            cancellationToken: cancellationToken);

        return year.Id;
    }

    public async Task UpdateAcademicYearAsync(
        UpdateAcademicYearCommand command,
        CancellationToken cancellationToken = default)
    {
        var year = await academicDb.AcademicYears
            .FirstOrDefaultAsync(y => y.Id == command.AcademicYearId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Năm học cần cập nhật.");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName;

        if (command.IsCurrent)
        {
            await ClearOtherCurrentAcademicYearsAsync(year.Id, now, actor, cancellationToken);
        }

        var before = new { year.Name, year.StartDate, year.EndDate, year.IsCurrent, year.IsActive };
        year.Update(command.Name, command.StartDate, command.EndDate, command.IsCurrent, command.IsActive, now, actor);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "ACADEMIC_YEAR_UPDATED",
            "AcademicYear",
            year.Id.ToString(),
            beforeState: before,
            afterState: new { year.Name, year.StartDate, year.EndDate, year.IsCurrent, year.IsActive },
            cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<SemesterItemDto>> GetSemestersAsync(
        Guid? academicYearId,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var joined =
            from s in academicDb.Semesters.AsNoTracking()
            join y in academicDb.AcademicYears.AsNoTracking() on s.AcademicYearId equals y.Id
            select new { Semester = s, Year = y };

        if (academicYearId.HasValue)
        {
            joined = joined.Where(x => x.Semester.AcademicYearId == academicYearId.Value);
        }

        if (!includeInactive)
        {
            joined = joined.Where(x => x.Semester.IsActive && x.Year.IsActive);
        }

        var list = await joined
            .OrderByDescending(x => x.Year.StartDate)
            .ThenBy(x => x.Semester.TermNumber)
            .ToListAsync(cancellationToken);

        var semesterIds = list.Select(x => x.Semester.Id).ToList();
        var offeringCounts = await academicDb.CourseOfferings
            .AsNoTracking()
            .Where(o => semesterIds.Contains(o.SemesterId))
            .GroupBy(o => o.SemesterId)
            .Select(g => new { SemesterId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SemesterId, x => x.Count, cancellationToken);

        return list.Select(x => new SemesterItemDto(
            x.Semester.Id,
            x.Year.Id,
            x.Year.Code,
            x.Year.Name,
            x.Semester.Code,
            x.Semester.Name,
            x.Semester.TermNumber,
            x.Semester.StartDate,
            x.Semester.EndDate,
            x.Semester.IsCurrent,
            x.Semester.IsActive,
            offeringCounts.GetValueOrDefault(x.Semester.Id, 0))).ToList();
    }

    public async Task<Guid> CreateSemesterAsync(
        CreateSemesterCommand command,
        CancellationToken cancellationToken = default)
    {
        var year = await academicDb.AcademicYears
            .AsNoTracking()
            .FirstOrDefaultAsync(y => y.Id == command.AcademicYearId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Năm học được chọn.");

        var cleanCode = command.Code.Trim().ToUpperInvariant();
        var duplicate = await academicDb.Semesters.AnyAsync(s => s.Code == cleanCode, cancellationToken);
        Guard.Ensure(!duplicate, "SEMESTER_CODE_EXISTS", $"Mã học kỳ '{cleanCode}' đã tồn tại.");

        Guard.Ensure(
            command.StartDate >= year.StartDate && command.EndDate <= year.EndDate,
            "SEMESTER_OUTSIDE_ACADEMIC_YEAR",
            $"Thời gian của học kỳ phải nằm trong khoảng thời gian của năm học '{year.Code}' ({year.StartDate:dd/MM/yyyy} – {year.EndDate:dd/MM/yyyy}).");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName;

        if (command.IsCurrent)
        {
            await ClearOtherCurrentSemestersAsync(null, now, actor, cancellationToken);
        }

        var semester = Semester.Create(
            year.Id,
            cleanCode,
            command.Name,
            command.TermNumber,
            command.StartDate,
            command.EndDate,
            command.IsCurrent,
            now,
            actor);

        academicDb.Semesters.Add(semester);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "SEMESTER_CREATED",
            "Semester",
            semester.Id.ToString(),
            afterState: new { YearCode = year.Code, semester.Code, semester.Name, semester.TermNumber, semester.IsCurrent },
            cancellationToken: cancellationToken);

        return semester.Id;
    }

    public async Task UpdateSemesterAsync(
        UpdateSemesterCommand command,
        CancellationToken cancellationToken = default)
    {
        var semester = await academicDb.Semesters
            .FirstOrDefaultAsync(s => s.Id == command.SemesterId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học kỳ cần cập nhật.");

        var year = await academicDb.AcademicYears
            .AsNoTracking()
            .FirstAsync(y => y.Id == semester.AcademicYearId, cancellationToken);

        Guard.Ensure(
            command.StartDate >= year.StartDate && command.EndDate <= year.EndDate,
            "SEMESTER_OUTSIDE_ACADEMIC_YEAR",
            $"Thời gian học kỳ phải nằm trong năm học '{year.Code}'.");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName;

        if (command.IsCurrent)
        {
            await ClearOtherCurrentSemestersAsync(semester.Id, now, actor, cancellationToken);
        }

        var before = new { semester.Name, semester.TermNumber, semester.StartDate, semester.EndDate, semester.IsCurrent, semester.IsActive };
        semester.Update(command.Name, command.TermNumber, command.StartDate, command.EndDate, command.IsCurrent, command.IsActive, now, actor);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "SEMESTER_UPDATED",
            "Semester",
            semester.Id.ToString(),
            beforeState: before,
            afterState: new { semester.Name, semester.TermNumber, semester.StartDate, semester.EndDate, semester.IsCurrent, semester.IsActive },
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 2. SUBJECTS CATALOG
    // =========================================================================

    public async Task<PagedResult<SubjectItemDto>> GetSubjectsPagedAsync(
        GetSubjectsPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var dbQuery = academicDb.Subjects.AsNoTracking();

        // Data Scope filtering for Subjects
        var hasFullCatalogRead = scope.HasInstitutionWideAcademicRead
                                 || scope.HasInstitutionWideAcademicManage
                                 || scope.HasInstitutionWideStudentManage
                                 || currentUser.HasPermission(PermissionCatalog.Academic.ManageCatalog)
                                 || currentUser.HasPermission(PermissionCatalog.Academic.ManageCourseOfferings);

        if (!hasFullCatalogRead)
        {
            var visibleOfferings = await ApplyCourseOfferingReadScopeAsync(
                academicDb.CourseOfferings.AsNoTracking(),
                scope,
                cancellationToken);

            if (currentUser.Roles.Contains(SystemRoles.Faculty) && scope.FacultyIds.Count > 0)
            {
                var facIds = scope.FacultyIds.ToList();
                dbQuery = dbQuery.Where(s =>
                    facIds.Contains(s.FacultyId)
                    || visibleOfferings.Any(co => co.SubjectId == s.Id));
            }
            else
            {
                dbQuery = dbQuery.Where(s => visibleOfferings.Any(co => co.SubjectId == s.Id));
            }
        }

        if (query.FacultyIdFilter.HasValue)
        {
            dbQuery = dbQuery.Where(s => s.FacultyId == query.FacultyIdFilter.Value);
        }

        if (query.ActiveOnly == true)
        {
            dbQuery = dbQuery.Where(s => s.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            dbQuery = dbQuery.Where(s => s.Code.Contains(term) || s.Name.Contains(term));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var subjects = await dbQuery
            .OrderBy(s => s.Code)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        var subjectIds = subjects.Select(s => s.Id).ToList();
        var facultyIds = subjects.Select(s => s.FacultyId).Distinct().ToList();

        var faculties = await personnelDb.Faculties
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(f => facultyIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        var offeringCounts = await academicDb.CourseOfferings
            .AsNoTracking()
            .Where(o => subjectIds.Contains(o.SubjectId))
            .GroupBy(o => o.SubjectId)
            .Select(g => new { SubjectId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.SubjectId, x => x.Count, cancellationToken);

        var dtos = subjects.Select(s =>
        {
            faculties.TryGetValue(s.FacultyId, out var fac);
            return new SubjectItemDto(
                s.Id,
                s.Code,
                s.Name,
                s.FacultyId,
                fac?.Code ?? "—",
                fac?.Name ?? "—",
                s.DefaultHasPractice,
                s.Description,
                s.IsActive,
                offeringCounts.GetValueOrDefault(s.Id, 0));
        }).ToList();

        return new PagedResult<SubjectItemDto>(
            dtos,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }

    public async Task<Guid> CreateSubjectAsync(
        CreateSubjectCommand command,
        CancellationToken cancellationToken = default)
    {
        var faculty = await personnelDb.Faculties
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == command.FacultyId && f.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Khoa phụ trách môn học không tồn tại hoặc đã ngừng hoạt động.");

        string code;
        if (string.IsNullOrWhiteSpace(command.Code))
        {
            // FR-DATA-009: Auto-generate guaranteed unique Subject Code when left blank
            var existingInFaculty = await academicDb.Subjects
                .IgnoreQueryFilters()
                .CountAsync(s => s.FacultyId == faculty.Id, cancellationToken);

            int seq = existingInFaculty + 1;
            do
            {
                code = Subject.GenerateCode(faculty.Code, seq++);
            }
            while (await academicDb.Subjects.IgnoreQueryFilters().AnyAsync(s => s.Code == code && !s.IsDeleted, cancellationToken));
        }
        else
        {
            code = command.Code.Trim().ToUpperInvariant();
            var exists = await academicDb.Subjects.AnyAsync(s => s.Code == code, cancellationToken);
            Guard.Ensure(!exists, "SUBJECT_CODE_EXISTS", $"Mã môn học '{code}' đã tồn tại trong hệ thống.");
        }

        var subject = Subject.Create(
            code,
            command.Name,
            faculty.Id,
            command.DefaultHasPractice,
            command.Description,
            clock.BusinessNow,
            currentUser.UserName);

        academicDb.Subjects.Add(subject);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "SUBJECT_CREATED",
            "Subject",
            subject.Id.ToString(),
            afterState: new
            {
                subject.Code,
                subject.Name,
                FacultyCode = faculty.Code,
                subject.DefaultHasPractice
            },
            cancellationToken: cancellationToken);

        return subject.Id;
    }

    public async Task UpdateSubjectAsync(
        UpdateSubjectCommand command,
        CancellationToken cancellationToken = default)
    {
        var subject = await academicDb.Subjects
            .FirstOrDefaultAsync(s => s.Id == command.SubjectId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Môn học cần cập nhật.");

        var faculty = await personnelDb.Faculties
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == command.FacultyId && f.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Khoa phụ trách không tồn tại hoặc đã ngừng hoạt động.");

        var before = new { subject.Name, subject.FacultyId, subject.DefaultHasPractice, subject.Description, subject.IsActive };
        subject.Update(
            command.Name,
            faculty.Id,
            command.DefaultHasPractice,
            command.Description,
            command.IsActive,
            clock.BusinessNow,
            currentUser.UserName);

        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "SUBJECT_UPDATED",
            "Subject",
            subject.Id.ToString(),
            beforeState: before,
            afterState: new { subject.Name, subject.FacultyId, subject.DefaultHasPractice, subject.Description, subject.IsActive },
            cancellationToken: cancellationToken);
    }

    public async Task DeleteSubjectAsync(
        Guid subjectId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var subject = await academicDb.Subjects
            .FirstOrDefaultAsync(s => s.Id == subjectId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Môn học cần xóa.");

        var hasOfferings = await academicDb.CourseOfferings
            .IgnoreQueryFilters()
            .AnyAsync(o => o.SubjectId == subjectId && !o.IsDeleted, cancellationToken);

        Guard.Ensure(
            !hasOfferings,
            "SUBJECT_HAS_COURSE_OFFERINGS",
            "Không thể xóa Môn học đã từng mở Học phần. Vui lòng chuyển sang trạng thái Ngừng sử dụng.");

        subject.SoftDelete(clock.BusinessNow, currentUser.UserName);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "SUBJECT_SOFT_DELETED",
            "Subject",
            subject.Id.ToString(),
            beforeState: new { subject.Code, subject.Name },
            reason: reason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 3. COURSE OFFERINGS, LECTURERS & ROSTER SNAPSHOTS
    // =========================================================================

    public async Task<IReadOnlyList<ClassRosterCandidateDto>> PreviewClassCurrentRosterAsync(
        Guid classId,
        CancellationToken cancellationToken = default)
    {
        var exists = await personnelDb.Classes.AsNoTracking().AnyAsync(c => c.Id == classId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundAppException("Không tìm thấy Lớp được chọn.");
        }

        var members = await (
            from m in personnelDb.ClassMemberships.AsNoTracking()
            join st in personnelDb.Students.AsNoTracking() on m.StudentId equals st.Id
            where m.ClassId == classId && m.EndDate == null
            orderby st.GivenName, st.FamilyAndMiddleName, st.StudentCode
            select new
            {
                st.Id,
                st.StudentCode,
                st.FullName,
                st.Status
            })
            .ToListAsync(cancellationToken);

        return members
            .Select((m, idx) => new ClassRosterCandidateDto(
                OrderNumber: idx + 1,
                StudentId: m.Id,
                StudentCode: m.StudentCode,
                FullName: m.FullName,
                CurrentStatus: m.Status,
                RecommendedInclude: m.Status == StudentStatus.Studying))
            .ToList();
    }

    public async Task<PagedResult<CourseOfferingListItemDto>> GetCourseOfferingsPagedAsync(
        GetCourseOfferingsPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var dbQuery = await ApplyCourseOfferingReadScopeAsync(academicDb.CourseOfferings.AsNoTracking(), scope, cancellationToken);

        if (query.SemesterIdFilter.HasValue)
        {
            dbQuery = dbQuery.Where(o => o.SemesterId == query.SemesterIdFilter.Value);
        }

        if (query.AcademicYearIdFilter.HasValue)
        {
            var yearId = query.AcademicYearIdFilter.Value;
            dbQuery = dbQuery.Where(o => academicDb.Semesters.Any(s => s.Id == o.SemesterId && s.AcademicYearId == yearId));
        }

        if (query.SubjectIdFilter.HasValue)
        {
            dbQuery = dbQuery.Where(o => o.SubjectId == query.SubjectIdFilter.Value);
        }

        if (query.ClassIdFilter.HasValue)
        {
            dbQuery = dbQuery.Where(o => o.ClassId == query.ClassIdFilter.Value);
        }

        if (query.FacultyIdFilter.HasValue)
        {
            var facId = query.FacultyIdFilter.Value;
            dbQuery = dbQuery.Where(o => academicDb.Subjects.Any(sub => sub.Id == o.SubjectId && sub.FacultyId == facId));
        }

        if (query.StatusFilter.HasValue)
        {
            dbQuery = dbQuery.Where(o => o.Status == query.StatusFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            dbQuery = dbQuery.Where(o =>
                o.Code.Contains(term)
                || academicDb.Subjects.Any(s => s.Id == o.SubjectId && (s.Code.Contains(term) || s.Name.Contains(term))));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var offerings = await dbQuery
            .OrderByDescending(o => o.CreatedAt)
            .ThenBy(o => o.Code)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        var dtos = await BuildCourseOfferingListDtosAsync(offerings, cancellationToken);

        return new PagedResult<CourseOfferingListItemDto>(
            dtos,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }

    public async Task<CourseOfferingDetailDto> GetCourseOfferingDetailAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var scopedQuery = await ApplyCourseOfferingReadScopeAsync(academicDb.CourseOfferings.AsNoTracking(), scope, cancellationToken);
        var offering = await scopedQuery.FirstOrDefaultAsync(o => o.Id == courseOfferingId, cancellationToken);

        if (offering is null)
        {
            var exists = await academicDb.CourseOfferings.AsNoTracking().AnyAsync(o => o.Id == courseOfferingId, cancellationToken);
            if (exists)
            {
                throw new ForbiddenAccessException("Học phần này không nằm trong phạm vi dữ liệu được phân công của bạn.");
            }

            throw new NotFoundAppException("Không tìm thấy thông tin Học phần.");
        }

        var summaryDto = (await BuildCourseOfferingListDtosAsync([offering], cancellationToken)).Single();

        // Active Lecturers
        var lecturerAssignments = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => l.CourseOfferingId == offering.Id && l.IsActive)
            .OrderBy(l => l.Role)
            .ToListAsync(cancellationToken);

        var lecturerIds = lecturerAssignments.Select(x => x.LecturerId).ToList();
        var lecturerInfos = await (
            from l in personnelDb.Lecturers.AsNoTracking().IgnoreQueryFilters()
            join s in personnelDb.Staff.AsNoTracking().IgnoreQueryFilters() on l.StaffId equals s.Id
            join f in personnelDb.Faculties.AsNoTracking().IgnoreQueryFilters() on l.FacultyId equals f.Id
            where lecturerIds.Contains(l.Id)
            select new { l.Id, s.StaffCode, s.FullName, FacultyName = f.Name, l.AcademicTitle })
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var lecturerDtos = lecturerAssignments.Select(la =>
        {
            lecturerInfos.TryGetValue(la.LecturerId, out var info);
            return new CourseOfferingLecturerDto(
                la.Id,
                la.LecturerId,
                info?.StaffCode ?? "—",
                info?.FullName ?? "—",
                info?.FacultyName ?? "—",
                info?.AcademicTitle,
                la.Role,
                la.AssignedAt,
                la.AssignedBy);
        }).ToList();

        // Roster Snapshot Entries + live Student comparison (showing if student transferred PLATOON after snapshot!)
        var rosterRows = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(r => r.CourseOfferingId == offering.Id)
            .OrderBy(r => r.EnrollmentStatus)
            .ThenBy(r => r.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        var rosterStudentIds = rosterRows.Select(r => r.StudentId).ToList();
        var liveStudents = await (
            from st in personnelDb.Students.AsNoTracking().IgnoreQueryFilters()
            join pl in personnelDb.Classes.AsNoTracking().IgnoreQueryFilters() on st.CurrentPlatoonClassId equals pl.Id
            where rosterStudentIds.Contains(st.Id)
            select new { st.Id, st.CurrentPlatoonClassId, CurrentPlatoonCode = pl.Code, st.Status })
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var isStudentActor = currentUser.Roles.Contains(SystemRoles.Student)
                             && !scope.HasInstitutionWideAcademicRead
                             && !scope.HasInstitutionWideAcademicManage
                             && !scope.HasInstitutionWideStudentManage;
        Guid? selfStudentId = isStudentActor ? await ResolveCurrentStudentIdAsync(scope, cancellationToken) : null;

        var rosterDtos = rosterRows
            .Where(r => !isStudentActor || (selfStudentId.HasValue && r.StudentId == selfStudentId.Value))
            .Select(r =>
            {
                liveStudents.TryGetValue(r.StudentId, out var live);
                var currentPlatoonCode = live?.CurrentPlatoonCode ?? r.SnapshotClassCode;
                // Highlight if student's PLATOON changed after this CourseOffering captured its snapshot!
                var transferred = live is not null
                                  && r.SnapshotClassId != live.CurrentPlatoonClassId
                                  && summaryDto.ClassType == ClassType.Platoon;

                return new CourseOfferingRosterItemDto(
                    r.Id,
                    r.RosterOrderNumber,
                    r.StudentId,
                    r.SnapshotStudentCode,
                    r.SnapshotStudentFullName,
                    r.SnapshotClassId,
                    r.SnapshotClassCode,
                    currentPlatoonCode,
                    transferred,
                    live?.Status ?? StudentStatus.Studying,
                    r.EnrollmentStatus,
                    r.CompletionStatus,
                    r.AddedAt,
                    r.AddedBy,
                    r.RemovedAt,
                    r.RemovedBy,
                    r.LastChangeReason);
            })
            .ToList();

        var rosterHistories = isStudentActor
            ? []
            : await academicDb.CourseOfferingRosterHistories
                .AsNoTracking()
                .Where(h => h.CourseOfferingId == offering.Id)
                .OrderByDescending(h => h.PerformedAt)
                .Select(h => new CourseOfferingRosterHistoryItemDto(
                    h.Id,
                    h.StudentId,
                    h.ActionType,
                    h.ContentSummary,
                    h.Reason,
                    h.PerformedAt,
                    h.PerformedBy))
                .ToListAsync(cancellationToken);

        return new CourseOfferingDetailDto(
            Offering: summaryDto,
            Notes: offering.Notes,
            ActiveLecturers: lecturerDtos,
            RosterEntries: rosterDtos,
            RosterHistories: rosterHistories);
    }

    public async Task<Guid> OpenCourseOfferingAsync(
        OpenCourseOfferingCommand command,
        CancellationToken cancellationToken = default)
    {
        var semester = await academicDb.Semesters
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.SemesterId && s.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học kỳ đang hoạt động.");

        var subject = await academicDb.Subjects
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.SubjectId && s.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Môn học đang hoạt động.");

        var schoolClass = await personnelDb.Classes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == command.ClassId && c.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Lớp (PLATOON/CUSTOM) đang hoạt động.");

        var duplicateCombo = await academicDb.CourseOfferings
            .AnyAsync(o => o.SemesterId == semester.Id && o.SubjectId == subject.Id && o.ClassId == schoolClass.Id, cancellationToken);

        Guard.Ensure(
            !duplicateCombo,
            "OFFERING_ALREADY_EXISTS_FOR_CLASS",
            $"Môn '{subject.Name}' ({subject.Code}) đã được mở Học phần cho lớp '{schoolClass.Code}' trong học kỳ '{semester.Code}'.");

        var supportingIds = (command.SupportingLecturerIds ?? [])
            .Where(id => id != Guid.Empty && id != command.MainLecturerId)
            .Distinct()
            .ToList();

        var allRequestedLecturerIds = supportingIds.Prepend(command.MainLecturerId).ToList();
        var validLecturers = await personnelDb.Lecturers
            .AsNoTracking()
            .Where(l => allRequestedLecturerIds.Contains(l.Id) && l.IsActive)
            .Select(l => l.Id)
            .ToListAsync(cancellationToken);

        Guard.Ensure(
            validLecturers.Count == allRequestedLecturerIds.Count,
            "OFFERING_INVALID_LECTURER",
            "Một hoặc nhiều giảng viên được phân công không tồn tại hoặc đang tạm ngừng giảng dạy.");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        string code;
        if (string.IsNullOrWhiteSpace(command.Code))
        {
            code = CourseOffering.GenerateCode(subject.Code, semester.Code, schoolClass.Code);
            if (await academicDb.CourseOfferings.IgnoreQueryFilters().AnyAsync(o => o.Code == code && !o.IsDeleted, cancellationToken))
            {
                code = $"{code}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
            }
        }
        else
        {
            code = command.Code.Trim().ToUpperInvariant();
            var codeExists = await academicDb.CourseOfferings.AnyAsync(o => o.Code == code, cancellationToken);
            Guard.Ensure(!codeExists, "OFFERING_CODE_EXISTS", $"Mã học phần '{code}' đã tồn tại.");
        }

        var hasPractice = command.HasPracticeOverride ?? subject.DefaultHasPractice;
        var offering = CourseOffering.Create(
            code,
            semester.Id,
            subject.Id,
            schoolClass.Id,
            hasPractice,
            command.OpenImmediately,
            command.Notes,
            now,
            actor);

        academicDb.CourseOfferings.Add(offering);

        // Assign 1 Main Lecturer + N Supporting Lecturers
        academicDb.CourseOfferingLecturers.Add(CourseOfferingLecturer.Assign(
            offering.Id,
            command.MainLecturerId,
            LecturerAssignmentRole.Main,
            now,
            actor));

        foreach (var supId in supportingIds)
        {
            academicDb.CourseOfferingLecturers.Add(CourseOfferingLecturer.Assign(
                offering.Id,
                supId,
                LecturerAssignmentRole.Supporting,
                now,
                actor));
        }

        // Capture Roster Snapshot from active ClassMemberships (or QLĐT's confirmed student selection) (FR-ACA-004, FR-ACA-006)
        List<Student> selectedStudents;
        if (command.ConfirmedStudentIds is not null)
        {
            var confirmedIds = command.ConfirmedStudentIds.Distinct().ToList();
            selectedStudents = await personnelDb.Students
                .AsNoTracking()
                .Where(st => confirmedIds.Contains(st.Id))
                .OrderBy(st => st.GivenName)
                .ThenBy(st => st.FamilyAndMiddleName)
                .ThenBy(st => st.StudentCode)
                .ToListAsync(cancellationToken);
        }
        else
        {
            selectedStudents = await (
                from m in personnelDb.ClassMemberships.AsNoTracking()
                join st in personnelDb.Students.AsNoTracking() on m.StudentId equals st.Id
                where m.ClassId == schoolClass.Id
                      && m.EndDate == null
                      && st.Status == StudentStatus.Studying
                orderby st.GivenName, st.FamilyAndMiddleName, st.StudentCode
                select st)
                .ToListAsync(cancellationToken);
        }

        int orderNo = 1;
        foreach (var student in selectedStudents)
        {
            academicDb.CourseOfferingStudents.Add(CourseOfferingStudent.CreateSnapshotEntry(
                offering.Id,
                student.Id,
                student.StudentCode,
                student.FullName,
                student.GivenName,
                student.FamilyAndMiddleName,
                schoolClass.Id,
                schoolClass.Code,
                orderNo++,
                now,
                actor,
                "Snapshot danh sách học viên khi mở học phần"));
        }

        academicDb.CourseOfferingRosterHistories.Add(CourseOfferingRosterHistory.Record(
            offering.Id,
            studentId: null,
            RosterChangeActionType.SnapshotInitialized,
            $"Khởi tạo snapshot roster từ lớp '{schoolClass.Code}' với {selectedStudents.Count} học viên.",
            command.Notes,
            now,
            actor));

        await academicDb.SaveChangesAsync(cancellationToken);

        // Synchronize CourseOffering DataScope to assigned lecturers' Identity accounts
        await SyncCourseOfferingScopesToLecturersAsync(
            offering,
            subject.Name,
            schoolClass.Code,
            addedLecturerIds: allRequestedLecturerIds,
            removedLecturerIds: [],
            now,
            actor,
            "Phân công giảng dạy học phần",
            cancellationToken);

        await auditService.RecordAsync(
            "COURSE_OFFERING_OPENED",
            "CourseOffering",
            offering.Id.ToString(),
            afterState: new
            {
                offering.Code,
                SemesterCode = semester.Code,
                SubjectCode = subject.Code,
                ClassCode = schoolClass.Code,
                Status = offering.Status.ToString(),
                offering.HasPractice,
                MainLecturerId = command.MainLecturerId,
                SupportingLecturersCount = supportingIds.Count,
                SnapshotRosterCount = selectedStudents.Count
            },
            reason: command.Notes,
            cancellationToken: cancellationToken);

        return offering.Id;
    }

    public async Task UpdateCourseOfferingLecturersAsync(
        UpdateCourseOfferingLecturersCommand command,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        offering.EnsureLecturersEditable();

        var supportingIds = (command.SupportingLecturerIds ?? [])
            .Where(id => id != Guid.Empty && id != command.MainLecturerId)
            .Distinct()
            .ToList();

        var desiredAllIds = supportingIds.Prepend(command.MainLecturerId).ToList();
        var validCount = await personnelDb.Lecturers
            .AsNoTracking()
            .CountAsync(l => desiredAllIds.Contains(l.Id) && l.IsActive, cancellationToken);

        Guard.Ensure(
            validCount == desiredAllIds.Count,
            "OFFERING_INVALID_LECTURER",
            "Một hoặc nhiều giảng viên được chọn không tồn tại hoặc đang ngừng giảng dạy.");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        var activeAssignments = await academicDb.CourseOfferingLecturers
            .Where(l => l.CourseOfferingId == offering.Id && l.IsActive)
            .ToListAsync(cancellationToken);

        var oldIds = activeAssignments.Select(a => a.LecturerId).ToHashSet();
        var beforeState = activeAssignments
            .Select(a => new { a.LecturerId, Role = a.Role.ToString() })
            .ToList();

        // Deactivate any removed or role-changed assignments first (so filtered unique index UX_SingleMain stays satisfied!)
        bool removedAny = false;
        foreach (var existing in activeAssignments)
        {
            var expectedRole = existing.LecturerId == command.MainLecturerId
                ? LecturerAssignmentRole.Main
                : (supportingIds.Contains(existing.LecturerId) ? LecturerAssignmentRole.Supporting : (LecturerAssignmentRole?)null);

            if (expectedRole is null || expectedRole.Value != existing.Role)
            {
                existing.RemoveAssignment(now, actor, command.Reason);
                removedAny = true;
            }
        }

        if (removedAny)
        {
            await academicDb.SaveChangesAsync(cancellationToken);
        }

        var remainingActiveIds = activeAssignments
            .Where(a => a.IsActive)
            .Select(a => a.LecturerId)
            .ToHashSet();

        if (!remainingActiveIds.Contains(command.MainLecturerId))
        {
            academicDb.CourseOfferingLecturers.Add(CourseOfferingLecturer.Assign(
                offering.Id,
                command.MainLecturerId,
                LecturerAssignmentRole.Main,
                now,
                actor));
        }

        foreach (var supId in supportingIds.Where(id => !remainingActiveIds.Contains(id)))
        {
            academicDb.CourseOfferingLecturers.Add(CourseOfferingLecturer.Assign(
                offering.Id,
                supId,
                LecturerAssignmentRole.Supporting,
                now,
                actor));
        }

        offering.MarkUpdated(now, actor);
        await academicDb.SaveChangesAsync(cancellationToken);

        var subject = await academicDb.Subjects.AsNoTracking().FirstAsync(s => s.Id == offering.SubjectId, cancellationToken);
        var schoolClass = await personnelDb.Classes.AsNoTracking().IgnoreQueryFilters().FirstAsync(c => c.Id == offering.ClassId, cancellationToken);

        var desiredSet = desiredAllIds.ToHashSet();
        var newlyAdded = desiredSet.Except(oldIds).ToList();
        var newlyRemoved = oldIds.Except(desiredSet).ToList();

        await SyncCourseOfferingScopesToLecturersAsync(
            offering,
            subject.Name,
            schoolClass.Code,
            newlyAdded,
            newlyRemoved,
            now,
            actor,
            command.Reason,
            cancellationToken);

        await auditService.RecordAsync(
            "COURSE_OFFERING_LECTURERS_UPDATED",
            "CourseOffering",
            offering.Id.ToString(),
            beforeState: beforeState,
            afterState: new { MainLecturerId = command.MainLecturerId, SupportingLecturerIds = supportingIds },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    public async Task TransitionCourseOfferingStatusAsync(
        TransitionCourseOfferingStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        var activeMainCount = await academicDb.CourseOfferingLecturers
            .CountAsync(l => l.CourseOfferingId == offering.Id && l.IsActive && l.Role == LecturerAssignmentRole.Main, cancellationToken);

        var oldStatus = offering.Status;
        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        offering.TransitionTo(command.TargetStatus, activeMainCount, now, actor);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "COURSE_OFFERING_STATUS_TRANSITIONED",
            "CourseOffering",
            offering.Id.ToString(),
            beforeState: new { Status = oldStatus.ToString() },
            afterState: new { Status = offering.Status.ToString() },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    public async Task AddStudentToCourseRosterAsync(
        AddStudentToCourseRosterCommand command,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        offering.EnsureRosterEditable();

        var student = await personnelDb.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.StudentId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy hồ sơ học viên cần bổ sung.");

        var studentPlatoon = await personnelDb.Classes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstAsync(c => c.Id == student.CurrentPlatoonClassId, cancellationToken);

        var offeringClass = await personnelDb.Classes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstAsync(c => c.Id == offering.ClassId, cancellationToken);

        var existingEntry = await academicDb.CourseOfferingStudents
            .FirstOrDefaultAsync(r => r.CourseOfferingId == offering.Id && r.StudentId == student.Id, cancellationToken);

        var maxOrder = await academicDb.CourseOfferingStudents
            .Where(r => r.CourseOfferingId == offering.Id)
            .Select(r => (int?)r.RosterOrderNumber)
            .MaxAsync(cancellationToken) ?? 0;

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";
        RosterChangeActionType historyAction;

        if (existingEntry is not null)
        {
            Guard.Ensure(
                existingEntry.EnrollmentStatus == RosterEnrollmentStatus.Removed,
                "ROSTER_STUDENT_ALREADY_ACTIVE",
                $"Học viên '{student.FullName}' ({student.StudentCode}) đã có mặt trong danh sách học phần.");

            existingEntry.ReinstateToRoster(maxOrder + 1, now, actor, command.Reason);
            historyAction = RosterChangeActionType.StudentReinstated;
        }
        else
        {
            var snapshotClassId = offeringClass.Type == ClassType.Custom ? offeringClass.Id : studentPlatoon.Id;
            var snapshotClassCode = offeringClass.Type == ClassType.Custom ? offeringClass.Code : studentPlatoon.Code;

            academicDb.CourseOfferingStudents.Add(CourseOfferingStudent.CreateSnapshotEntry(
                offering.Id,
                student.Id,
                student.StudentCode,
                student.FullName,
                student.GivenName,
                student.FamilyAndMiddleName,
                snapshotClassId,
                snapshotClassCode,
                maxOrder + 1,
                now,
                actor,
                command.Reason));

            historyAction = RosterChangeActionType.StudentAdded;
        }

        var summaryText = $"{historyAction.ToVietnamese()}: {student.FullName} ({student.StudentCode}) vào học phần '{offering.Code}'.";
        academicDb.CourseOfferingRosterHistories.Add(CourseOfferingRosterHistory.Record(
            offering.Id,
            student.Id,
            historyAction,
            summaryText,
            command.Reason,
            now,
            actor));

        offering.MarkUpdated(now, actor);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "COURSE_ROSTER_STUDENT_ADDED",
            "CourseOffering",
            offering.Id.ToString(),
            afterState: new { offering.Code, student.StudentCode, student.FullName, Action = historyAction.ToString() },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    public async Task RemoveStudentFromCourseRosterAsync(
        RemoveStudentFromCourseRosterCommand command,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        offering.EnsureRosterEditable();

        var entry = await academicDb.CourseOfferingStudents
            .FirstOrDefaultAsync(r => r.CourseOfferingId == offering.Id && r.StudentId == command.StudentId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy học viên trong danh sách học phần.");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        entry.RemoveFromRoster(now, actor, command.Reason);

        var summaryText = $"Rút học viên {entry.SnapshotStudentFullName} ({entry.SnapshotStudentCode}) khỏi roster học phần '{offering.Code}'.";
        academicDb.CourseOfferingRosterHistories.Add(CourseOfferingRosterHistory.Record(
            offering.Id,
            entry.StudentId,
            RosterChangeActionType.StudentRemoved,
            summaryText,
            command.Reason,
            now,
            actor));

        offering.MarkUpdated(now, actor);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "COURSE_ROSTER_STUDENT_REMOVED",
            "CourseOffering",
            offering.Id.ToString(),
            beforeState: new { entry.SnapshotStudentCode, entry.SnapshotStudentFullName, EnrollmentStatus = "Active" },
            afterState: new { entry.SnapshotStudentCode, entry.SnapshotStudentFullName, EnrollmentStatus = "Removed" },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    public async Task UpdateStudentCompletionStatusAsync(
        UpdateStudentCourseCompletionStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        offering.EnsureNotClosed();

        var entry = await academicDb.CourseOfferingStudents
            .FirstOrDefaultAsync(r => r.CourseOfferingId == offering.Id && r.StudentId == command.StudentId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy học viên trong danh sách học phần.");

        var oldCompletion = entry.CompletionStatus;
        entry.UpdateCompletionStatus(command.NewCompletionStatus, command.Reason);
        offering.MarkUpdated(clock.BusinessNow, currentUser.UserName);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "COURSE_STUDENT_COMPLETION_UPDATED",
            "CourseOfferingStudent",
            entry.Id.ToString(),
            beforeState: new { CompletionStatus = oldCompletion.ToString() },
            afterState: new { CompletionStatus = entry.CompletionStatus.ToString() },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // PRIVATE DATA SCOPE & CROSS-SCHEMA HELPERS
    // =========================================================================

    private async Task<IQueryable<CourseOffering>> ApplyCourseOfferingReadScopeAsync(
        IQueryable<CourseOffering> query,
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        var canSeeAll = scope.HasInstitutionWideAcademicRead
                        || scope.HasInstitutionWideAcademicManage
                        || scope.HasInstitutionWideStudentManage
                        || currentUser.HasPermission(PermissionCatalog.Academic.ManageCourseOfferings)
                        || currentUser.HasPermission(PermissionCatalog.Academic.EditCourseRoster);

        if (canSeeAll)
        {
            return query;
        }

        // Build union of allowed predicates for multi-role actors (FR-IAM-003, FR-IAM-004)
        var allowedFacultyIds = scope.FacultyIds.ToList();
        var allowedClassIds = scope.HomeroomClassIds.ToList();
        var assignedOfferingIds = scope.AssignedCourseOfferingIds.ToHashSet();

        // Also resolve LecturerId directly from [Personnel].[Lecturers] linked to CurrentUser.UserId
        if (currentUser.UserId.HasValue && currentUser.Roles.Contains(SystemRoles.Lecturer))
        {
            var selfUserId = currentUser.UserId.Value;
            var myLecturerId = await (
                from l in personnelDb.Lecturers.AsNoTracking()
                join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
                where s.UserId == selfUserId
                select (Guid?)l.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (myLecturerId.HasValue)
            {
                var dbAssignedOfferings = await academicDb.CourseOfferingLecturers
                    .AsNoTracking()
                    .Where(cl => cl.LecturerId == myLecturerId.Value && cl.IsActive)
                    .Select(cl => cl.CourseOfferingId)
                    .ToListAsync(cancellationToken);

                foreach (var oid in dbAssignedOfferings)
                {
                    assignedOfferingIds.Add(oid);
                }
            }
        }

        Guid? selfStudentId = null;
        if (currentUser.Roles.Contains(SystemRoles.Student))
        {
            selfStudentId = await ResolveCurrentStudentIdAsync(scope, cancellationToken);
        }

        var hasFacultyScope = currentUser.Roles.Contains(SystemRoles.Faculty) && allowedFacultyIds.Count > 0;
        var hasHomeroomScope = currentUser.Roles.Contains(SystemRoles.HomeroomTeacher) && allowedClassIds.Count > 0;
        var hasLecturerScope = currentUser.Roles.Contains(SystemRoles.Lecturer) && assignedOfferingIds.Count > 0;
        var hasStudentScope = selfStudentId.HasValue;

        if (!hasFacultyScope && !hasHomeroomScope && !hasLecturerScope && !hasStudentScope)
        {
            return query.Where(_ => false);
        }

        var offeringIdList = assignedOfferingIds.ToList();
        var stuId = selfStudentId ?? Guid.Empty;

        return query.Where(o =>
            (hasFacultyScope && academicDb.Subjects.Any(sub => sub.Id == o.SubjectId && allowedFacultyIds.Contains(sub.FacultyId)))
            || (hasHomeroomScope && allowedClassIds.Contains(o.ClassId))
            || (hasLecturerScope && offeringIdList.Contains(o.Id))
            || (hasStudentScope && academicDb.CourseOfferingStudents.Any(cos =>
                cos.CourseOfferingId == o.Id
                && cos.StudentId == stuId
                && cos.EnrollmentStatus == RosterEnrollmentStatus.Active)));
    }

    private async Task<Guid?> ResolveCurrentStudentIdAsync(
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return null;
        }

        var selfUserId = currentUser.UserId.Value;
        var linkedStudentId = await personnelDb.Students
            .AsNoTracking()
            .Where(s => s.UserId == selfUserId)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return linkedStudentId ?? scope.SelfStudentId;
    }

    private async Task<IReadOnlyList<CourseOfferingListItemDto>> BuildCourseOfferingListDtosAsync(
        IReadOnlyList<CourseOffering> offerings,
        CancellationToken cancellationToken)
    {
        if (offerings.Count == 0)
        {
            return [];
        }

        var offeringIds = offerings.Select(o => o.Id).ToList();
        var semesterIds = offerings.Select(o => o.SemesterId).Distinct().ToList();
        var subjectIds = offerings.Select(o => o.SubjectId).Distinct().ToList();
        var classIds = offerings.Select(o => o.ClassId).Distinct().ToList();

        var semesters = await (
            from s in academicDb.Semesters.AsNoTracking().IgnoreQueryFilters()
            join y in academicDb.AcademicYears.AsNoTracking().IgnoreQueryFilters() on s.AcademicYearId equals y.Id
            where semesterIds.Contains(s.Id)
            select new { s.Id, s.Code, s.Name, YearCode = y.Code })
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var subjects = await academicDb.Subjects
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(s => subjectIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var facultyIds = subjects.Values.Select(s => s.FacultyId).Distinct().ToList();
        var faculties = await personnelDb.Faculties
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(f => facultyIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        var classes = await personnelDb.Classes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(c => classIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var activeLecturers = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => offeringIds.Contains(l.CourseOfferingId) && l.IsActive)
            .ToListAsync(cancellationToken);

        var mainLecturerIds = activeLecturers
            .Where(l => l.Role == LecturerAssignmentRole.Main)
            .Select(l => l.LecturerId)
            .Distinct()
            .ToList();

        var lecturerNames = await (
            from l in personnelDb.Lecturers.AsNoTracking().IgnoreQueryFilters()
            join s in personnelDb.Staff.AsNoTracking().IgnoreQueryFilters() on l.StaffId equals s.Id
            where mainLecturerIds.Contains(l.Id)
            select new { l.Id, s.FullName })
            .ToDictionaryAsync(x => x.Id, x => x.FullName, cancellationToken);

        var rosterStats = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(r => offeringIds.Contains(r.CourseOfferingId) && r.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .GroupBy(r => r.CourseOfferingId)
            .Select(g => new
            {
                CourseOfferingId = g.Key,
                ActiveCount = g.Count(),
                DebtCount = g.Count(x => x.CompletionStatus == StudentCourseCompletionStatus.IncompleteDebt)
            })
            .ToDictionaryAsync(x => x.CourseOfferingId, cancellationToken);

        var lecturersByCourse = activeLecturers.ToLookup(x => x.CourseOfferingId);

        return offerings.Select(o =>
        {
            semesters.TryGetValue(o.SemesterId, out var sem);
            subjects.TryGetValue(o.SubjectId, out var sub);
            Faculty? fac = null;
            if (sub is not null)
            {
                faculties.TryGetValue(sub.FacultyId, out fac);
            }
            classes.TryGetValue(o.ClassId, out var cls);

            var courseLecs = lecturersByCourse[o.Id].ToList();
            var mainLec = courseLecs.FirstOrDefault(l => l.Role == LecturerAssignmentRole.Main);
            var supCount = courseLecs.Count(l => l.Role == LecturerAssignmentRole.Supporting);
            string? mainLecName = mainLec is not null && lecturerNames.TryGetValue(mainLec.LecturerId, out var nm) ? nm : null;
            rosterStats.TryGetValue(o.Id, out var stats);

            return new CourseOfferingListItemDto(
                o.Id,
                o.Code,
                o.SemesterId,
                sem?.Code ?? "—",
                sem?.Name ?? "—",
                sem?.YearCode ?? "—",
                o.SubjectId,
                sub?.Code ?? "—",
                sub?.Name ?? "—",
                sub?.FacultyId ?? Guid.Empty,
                fac?.Name ?? "—",
                o.ClassId,
                cls?.Code ?? "—",
                cls?.Name ?? "—",
                cls?.Type ?? ClassType.Platoon,
                o.HasPractice,
                o.Status,
                mainLec?.LecturerId,
                mainLecName,
                supCount,
                stats?.ActiveCount ?? 0,
                stats?.DebtCount ?? 0,
                o.OpenedAt);
        }).ToList();
    }

    private async Task SyncCourseOfferingScopesToLecturersAsync(
        CourseOffering offering,
        string subjectName,
        string classCode,
        IReadOnlyCollection<Guid> addedLecturerIds,
        IReadOnlyCollection<Guid> removedLecturerIds,
        DateTimeOffset now,
        string actor,
        string reason,
        CancellationToken cancellationToken)
    {
        var allLecturerIds = addedLecturerIds.Concat(removedLecturerIds).Distinct().ToList();
        if (allLecturerIds.Count == 0)
        {
            return;
        }

        var lecturerUserMap = await (
            from l in personnelDb.Lecturers.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
            where allLecturerIds.Contains(l.Id) && s.UserId != null
            select new { l.Id, UserId = s.UserId!.Value })
            .ToDictionaryAsync(x => x.Id, x => x.UserId, cancellationToken);

        if (lecturerUserMap.Count == 0)
        {
            return;
        }

        bool changed = false;

        foreach (var addedLecId in addedLecturerIds)
        {
            if (!lecturerUserMap.TryGetValue(addedLecId, out var userId))
            {
                continue;
            }

            var alreadyActive = await identityDb.UserDataScopes
                .AnyAsync(s => s.UserId == userId
                               && s.IsActive
                               && s.ScopeType == DataScopeType.CourseOffering
                               && s.TargetEntityId == offering.Id,
                    cancellationToken);

            if (!alreadyActive)
            {
                identityDb.UserDataScopes.Add(UserDataScope.Grant(
                    userId,
                    DataScopeType.CourseOffering,
                    offering.Id,
                    offering.Code,
                    $"{subjectName} ({classCode})",
                    now,
                    actor));
                changed = true;
            }
        }

        foreach (var removedLecId in removedLecturerIds)
        {
            if (!lecturerUserMap.TryGetValue(removedLecId, out var userId))
            {
                continue;
            }

            var scopesToRevoke = await identityDb.UserDataScopes
                .Where(s => s.UserId == userId
                            && s.IsActive
                            && s.ScopeType == DataScopeType.CourseOffering
                            && s.TargetEntityId == offering.Id)
                .ToListAsync(cancellationToken);

            foreach (var sc in scopesToRevoke)
            {
                sc.Revoke(now, actor, reason);
                changed = true;
            }
        }

        if (changed)
        {
            await identityDb.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task ClearOtherCurrentAcademicYearsAsync(
        Guid? keepId,
        DateTimeOffset now,
        string? actor,
        CancellationToken cancellationToken)
    {
        var currentYears = await academicDb.AcademicYears
            .Where(y => y.IsCurrent && (!keepId.HasValue || y.Id != keepId.Value))
            .ToListAsync(cancellationToken);

        foreach (var y in currentYears)
        {
            y.ClearCurrentFlag(now, actor);
        }
    }

    private async Task ClearOtherCurrentSemestersAsync(
        Guid? keepId,
        DateTimeOffset now,
        string? actor,
        CancellationToken cancellationToken)
    {
        var currentSemesters = await academicDb.Semesters
            .Where(s => s.IsCurrent && (!keepId.HasValue || s.Id != keepId.Value))
            .ToListAsync(cancellationToken);

        foreach (var s in currentSemesters)
        {
            s.ClearCurrentFlag(now, actor);
        }
    }
}
