using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

/// <summary>
/// Implements all Personnel, Academic Organization (Faculties, Staff, Lecturers), Student Profiles/Statuses,
/// Unified Classes (PLATOON/CUSTOM), Memberships, and Homeroom Assignments with strict Server-side Data Scope
/// and atomic Cross-DbContext synchronization with [Identity] and [Audit].
/// </summary>
public sealed class PersonnelService(
    PersonnelDbContext personnelDb,
    IdentityDbContext identityDb,
    AcademicDbContext academicDb,
    ICurrentUserService currentUser,
    IDataScopeService dataScopeService,
    IAuditService auditService,
    IBusinessClock clock) : IPersonnelService
{
    // =========================================================================
    // 1. FACULTIES, STAFF & LECTURERS
    // =========================================================================

    public async Task<IReadOnlyList<FacultyItemDto>> GetFacultiesAsync(
        string? searchTerm,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var dbQuery = personnelDb.Faculties.AsNoTracking();

        if (!includeInactive)
        {
            dbQuery = dbQuery.Where(f => f.IsActive);
        }

        // Faculty role without institution-wide view sees only their assigned FacultyIds
        var hasInstitutionFacultyRead = scope.HasInstitutionWideAcademicRead
                                        || scope.HasInstitutionWideAcademicManage
                                        || scope.HasInstitutionWideStudentManage
                                        || currentUser.HasPermission(PermissionCatalog.Personnel.ManageFaculties);

        if (!hasInstitutionFacultyRead && scope.FacultyIds.Count > 0)
        {
            var allowedFaculties = scope.FacultyIds.ToList();
            dbQuery = dbQuery.Where(f => allowedFaculties.Contains(f.Id));
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            dbQuery = dbQuery.Where(f => f.Code.Contains(term) || f.Name.Contains(term));
        }

        var faculties = await dbQuery
            .OrderBy(f => f.Code)
            .ToListAsync(cancellationToken);

        var facultyIds = faculties.Select(f => f.Id).ToList();
        var lecturerCounts = await personnelDb.Lecturers
            .AsNoTracking()
            .Where(l => facultyIds.Contains(l.FacultyId) && l.IsActive)
            .GroupBy(l => l.FacultyId)
            .Select(g => new { FacultyId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.FacultyId, x => x.Count, cancellationToken);

        return faculties.Select(f => new FacultyItemDto(
            f.Id,
            f.Code,
            f.Name,
            f.Description,
            f.IsActive,
            lecturerCounts.GetValueOrDefault(f.Id, 0))).ToList();
    }

    public async Task<Guid> CreateFacultyAsync(CreateFacultyCommand command, CancellationToken cancellationToken = default)
    {
        var cleanCode = command.Code.Trim().ToUpperInvariant();
        var exists = await personnelDb.Faculties.AnyAsync(f => f.Code == cleanCode, cancellationToken);
        Guard.Ensure(!exists, "FACULTY_CODE_EXISTS", $"Mã khoa '{cleanCode}' đã tồn tại trong hệ thống.");

        var faculty = Faculty.Create(
            cleanCode,
            command.Name,
            command.Description,
            clock.BusinessNow,
            currentUser.UserName);

        personnelDb.Faculties.Add(faculty);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "FACULTY_CREATED",
            "Faculty",
            faculty.Id.ToString(),
            afterState: new { faculty.Code, faculty.Name, faculty.Description },
            reason: "Tạo mới danh mục Khoa",
            cancellationToken: cancellationToken);

        return faculty.Id;
    }

    public async Task UpdateFacultyAsync(UpdateFacultyCommand command, CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (!currentUser.HasPermission(PermissionCatalog.Personnel.ManageFaculties))
        {
            // Faculty Head may only edit their own Faculty
            if (!scope.FacultyIds.Contains(command.FacultyId))
            {
                throw new ForbiddenAccessException("Bạn chỉ được cập nhật thông tin Khoa thuộc phạm vi quản lý của mình.");
            }
        }

        var faculty = await personnelDb.Faculties
            .FirstOrDefaultAsync(f => f.Id == command.FacultyId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Khoa cần cập nhật.");

        var before = new { faculty.Name, faculty.Description, faculty.IsActive };
        faculty.Update(command.Name, command.Description, command.IsActive, clock.BusinessNow, currentUser.UserName);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "FACULTY_UPDATED",
            "Faculty",
            faculty.Id.ToString(),
            beforeState: before,
            afterState: new { faculty.Name, faculty.Description, faculty.IsActive },
            cancellationToken: cancellationToken);
    }

    public async Task DeleteFacultyAsync(Guid facultyId, string reason, CancellationToken cancellationToken = default)
    {
        var faculty = await personnelDb.Faculties
            .FirstOrDefaultAsync(f => f.Id == facultyId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Khoa cần xóa.");

        var hasLecturers = await personnelDb.Lecturers
            .IgnoreQueryFilters()
            .AnyAsync(l => l.FacultyId == facultyId && !l.IsDeleted, cancellationToken);

        Guard.Ensure(
            !hasLecturers,
            "FACULTY_HAS_LECTURERS",
            "Không thể xóa Khoa đang có giảng viên trực thuộc. Vui lòng chuyển sang trạng thái Ngừng sử dụng.");

        faculty.SoftDelete(clock.BusinessNow, currentUser.UserName);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "FACULTY_SOFT_DELETED",
            "Faculty",
            faculty.Id.ToString(),
            beforeState: new { faculty.Code, faculty.Name },
            reason: reason,
            cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<StaffLookupItemDto>> GetStaffListAsync(
        string? searchTerm,
        bool activeOnly,
        CancellationToken cancellationToken = default)
    {
        var dbQuery = personnelDb.Staff.AsNoTracking();
        if (activeOnly)
        {
            dbQuery = dbQuery.Where(s => s.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            dbQuery = dbQuery.Where(s =>
                s.StaffCode.Contains(term)
                || s.FullName.Contains(term)
                || s.UnitName.Contains(term));
        }

        return await dbQuery
            .OrderBy(s => s.GivenName)
            .ThenBy(s => s.FamilyAndMiddleName)
            .ThenBy(s => s.StaffCode)
            .Take(200)
            .Select(s => new StaffLookupItemDto(
                s.Id,
                s.StaffCode,
                s.FullName,
                s.UnitName,
                s.PositionTitle,
                s.FacultyId,
                s.UserId,
                s.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<Guid> CreateStaffProfileAsync(
        CreateStaffProfileCommand command,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = command.StaffCode.Trim().ToUpperInvariant();
        var duplicate = await personnelDb.Staff.AnyAsync(s => s.StaffCode == cleanCode, cancellationToken);
        Guard.Ensure(!duplicate, "STAFF_CODE_EXISTS", $"Mã cán bộ '{cleanCode}' đã tồn tại.");

        if (command.UserId.HasValue)
        {
            await EnsureUserAccountAvailableForStaffAsync(command.UserId.Value, excludeStaffId: null, cancellationToken);
        }

        var staff = Staff.Create(
            cleanCode,
            command.FullName,
            command.Gender,
            command.DateOfBirth,
            command.Email,
            command.PhoneNumber,
            command.UnitName,
            command.PositionTitle,
            facultyId: null,
            command.UserId,
            clock.BusinessNow,
            currentUser.UserName);

        personnelDb.Staff.Add(staff);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "STAFF_PROFILE_CREATED",
            "Staff",
            staff.Id.ToString(),
            afterState: new { staff.StaffCode, staff.FullName, staff.UnitName, staff.PositionTitle, staff.UserId },
            cancellationToken: cancellationToken);

        return staff.Id;
    }

    public async Task<PagedResult<LecturerItemDto>> GetLecturersPagedAsync(
        GetLecturersPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);

        var joinedQuery =
            from l in personnelDb.Lecturers.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
            join f in personnelDb.Faculties.AsNoTracking() on l.FacultyId equals f.Id
            select new { Lecturer = l, Staff = s, Faculty = f };

        // Enforce Server-side Data Scope for Lecturers
        var canSeeAllFaculties = scope.HasInstitutionWideAcademicRead
                                 || scope.HasInstitutionWideAcademicManage
                                 || currentUser.HasPermission(PermissionCatalog.Personnel.ManageFaculties);

        if (!canSeeAllFaculties)
        {
            if (currentUser.HasPermission(PermissionCatalog.Personnel.ManageFacultyLecturers) && scope.FacultyIds.Count > 0)
            {
                var allowedFaculties = scope.FacultyIds.ToList();
                joinedQuery = joinedQuery.Where(x => allowedFaculties.Contains(x.Lecturer.FacultyId));
            }
            else if (currentUser.UserId.HasValue)
            {
                // Lecturer viewing their own profile (04_RBAC_PERMISSION_MATRIX L47: Giảng viên -> Hồ sơ mình)
                var selfUserId = currentUser.UserId.Value;
                joinedQuery = joinedQuery.Where(x => x.Staff.UserId == selfUserId);
            }
            else
            {
                throw new ForbiddenAccessException();
            }
        }

        if (query.FacultyIdFilter.HasValue)
        {
            joinedQuery = joinedQuery.Where(x => x.Lecturer.FacultyId == query.FacultyIdFilter.Value);
        }

        if (query.ActiveOnly == true)
        {
            joinedQuery = joinedQuery.Where(x => x.Lecturer.IsActive && x.Staff.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            joinedQuery = joinedQuery.Where(x =>
                x.Staff.StaffCode.Contains(term)
                || x.Staff.FullName.Contains(term)
                || (x.Staff.Email != null && x.Staff.Email.Contains(term))
                || x.Faculty.Code.Contains(term)
                || x.Faculty.Name.Contains(term));
        }

        var totalCount = await joinedQuery.CountAsync(cancellationToken);

        var items = await joinedQuery
            .OrderBy(x => x.Faculty.Code)
            .ThenBy(x => x.Staff.GivenName)
            .ThenBy(x => x.Staff.FamilyAndMiddleName)
            .ThenBy(x => x.Staff.StaffCode)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .Select(x => new LecturerItemDto(
                x.Lecturer.Id,
                x.Staff.Id,
                x.Staff.StaffCode,
                x.Staff.FullName,
                x.Staff.Gender,
                x.Staff.DateOfBirth,
                x.Staff.Email,
                x.Staff.PhoneNumber,
                x.Faculty.Id,
                x.Faculty.Code,
                x.Faculty.Name,
                x.Staff.PositionTitle,
                x.Lecturer.AcademicTitle,
                x.Lecturer.Specialization,
                x.Staff.UserId,
                x.Lecturer.IsActive))
            .ToListAsync(cancellationToken);

        return new PagedResult<LecturerItemDto>(
            items,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }

    public async Task<Guid> CreateLecturerAsync(CreateLecturerCommand command, CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        EnforceFacultyWriteScope(scope, command.FacultyId);

        var faculty = await personnelDb.Faculties
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == command.FacultyId && f.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Khoa được chọn không tồn tại hoặc đã ngừng hoạt động.");

        var cleanCode = command.StaffCode.Trim().ToUpperInvariant();
        var codeExists = await personnelDb.Staff.AnyAsync(s => s.StaffCode == cleanCode, cancellationToken);
        Guard.Ensure(!codeExists, "STAFF_CODE_EXISTS", $"Mã giảng viên/cán bộ '{cleanCode}' đã tồn tại.");

        if (command.UserId.HasValue)
        {
            await EnsureUserAccountAvailableForStaffAsync(command.UserId.Value, excludeStaffId: null, cancellationToken);
            await EnforceLecturerAccountLinkAuthorityAsync(command.UserId.Value, scope, cancellationToken);
        }

        var now = clock.BusinessNow;
        var actor = currentUser.UserName;

        var staff = Staff.Create(
            cleanCode,
            command.FullName,
            command.Gender,
            command.DateOfBirth,
            command.Email,
            command.PhoneNumber,
            faculty.Name,
            command.PositionTitle ?? "Giảng viên",
            faculty.Id,
            command.UserId,
            now,
            actor);

        var lecturer = Lecturer.Create(
            staff.Id,
            faculty.Id,
            command.AcademicTitle,
            command.Specialization,
            now,
            actor);

        personnelDb.Staff.Add(staff);
        personnelDb.Lecturers.Add(lecturer);
        await personnelDb.SaveChangesAsync(cancellationToken);

        if (command.UserId.HasValue)
        {
            await SyncLecturerIdentityScopeAsync(command.UserId.Value, faculty, now, actor, cancellationToken);
        }

        await auditService.RecordAsync(
            "LECTURER_CREATED",
            "Lecturer",
            lecturer.Id.ToString(),
            afterState: new
            {
                staff.StaffCode,
                staff.FullName,
                FacultyCode = faculty.Code,
                lecturer.AcademicTitle,
                lecturer.Specialization,
                staff.UserId
            },
            cancellationToken: cancellationToken);

        return lecturer.Id;
    }

    public async Task UpdateLecturerAsync(UpdateLecturerCommand command, CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);

        var lecturer = await personnelDb.Lecturers
            .FirstOrDefaultAsync(l => l.Id == command.LecturerId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy hồ sơ giảng viên cần cập nhật.");

        // Actor must have write scope over BOTH existing FacultyId and target FacultyId!
        EnforceFacultyWriteScope(scope, lecturer.FacultyId);
        EnforceFacultyWriteScope(scope, command.FacultyId);

        var staff = await personnelDb.Staff
            .FirstOrDefaultAsync(s => s.Id == lecturer.StaffId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy hồ sơ cán bộ gắn với giảng viên.");

        var faculty = await personnelDb.Faculties
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == command.FacultyId && f.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Khoa chuyển đến không tồn tại hoặc đã ngừng hoạt động.");

        if (command.UserId.HasValue)
        {
            await EnsureUserAccountAvailableForStaffAsync(command.UserId.Value, excludeStaffId: staff.Id, cancellationToken);
        }

        // The account follows the profile only when the link or the Faculty changes, and only if the actor may manage it.
        // Any other edit leaves the account alone, so Khoa can still edit lecturers who also hold other roles.
        var accountNeedsFacultySync = command.UserId.HasValue
                                      && (command.UserId != staff.UserId || faculty.Id != lecturer.FacultyId);
        if (accountNeedsFacultySync)
        {
            await EnforceLecturerAccountLinkAuthorityAsync(command.UserId!.Value, scope, cancellationToken);
        }

        var before = new
        {
            staff.FullName,
            lecturer.FacultyId,
            lecturer.AcademicTitle,
            lecturer.Specialization,
            lecturer.IsActive,
            staff.UserId
        };

        var now = clock.BusinessNow;
        var actor = currentUser.UserName;

        staff.UpdateProfile(
            command.FullName,
            command.Gender,
            command.DateOfBirth,
            command.Email,
            command.PhoneNumber,
            faculty.Name,
            command.PositionTitle,
            faculty.Id,
            command.UserId,
            command.IsActive,
            now,
            actor);

        lecturer.Update(
            faculty.Id,
            command.AcademicTitle,
            command.Specialization,
            command.IsActive,
            now,
            actor);

        await personnelDb.SaveChangesAsync(cancellationToken);

        if (accountNeedsFacultySync)
        {
            await SyncLecturerIdentityScopeAsync(command.UserId!.Value, faculty, now, actor, cancellationToken);
        }

        await auditService.RecordAsync(
            "LECTURER_UPDATED",
            "Lecturer",
            lecturer.Id.ToString(),
            beforeState: before,
            afterState: new
            {
                staff.FullName,
                lecturer.FacultyId,
                lecturer.AcademicTitle,
                lecturer.Specialization,
                lecturer.IsActive,
                staff.UserId
            },
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 2. CLASSES (PLATOON / CUSTOM), MEMBERSHIPS & HOMEROOM ASSIGNMENTS
    // =========================================================================

    public async Task<PagedResult<SchoolClassListItemDto>> GetClassesPagedAsync(
        GetClassesPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var dbQuery = ApplyClassReadScope(personnelDb.Classes.AsNoTracking(), scope);

        if (query.TypeFilter.HasValue)
        {
            dbQuery = dbQuery.Where(c => c.Type == query.TypeFilter.Value);
        }

        if (query.ActiveOnly == true)
        {
            dbQuery = dbQuery.Where(c => c.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            dbQuery = dbQuery.Where(c =>
                c.Code.Contains(term)
                || c.Name.Contains(term)
                || (c.CohortName != null && c.CohortName.Contains(term)));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var classes = await dbQuery
            .OrderBy(c => c.Type)
            .ThenBy(c => c.Code)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        var items = await BuildClassListItemDtosAsync(classes, cancellationToken);

        return new PagedResult<SchoolClassListItemDto>(
            items,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }

    public async Task<SchoolClassDetailDto> GetClassDetailAsync(
        Guid classId,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var schoolClass = await ApplyClassReadScope(personnelDb.Classes.AsNoTracking(), scope)
            .FirstOrDefaultAsync(c => c.Id == classId, cancellationToken);

        if (schoolClass is null)
        {
            var exists = await personnelDb.Classes.AsNoTracking().AnyAsync(c => c.Id == classId, cancellationToken);
            if (exists)
            {
                throw new ForbiddenAccessException("Lớp này không nằm trong phạm vi dữ liệu bạn được giao phụ trách.");
            }

            throw new NotFoundAppException("Không tìm thấy thông tin lớp.");
        }

        var summaryDto = (await BuildClassListItemDtosAsync([schoolClass], cancellationToken)).Single();

        var memberships = await (
            from m in personnelDb.ClassMemberships.AsNoTracking()
            join st in personnelDb.Students.AsNoTracking() on m.StudentId equals st.Id
            where m.ClassId == classId
            orderby m.EndDate == null descending, st.GivenName, st.FamilyAndMiddleName, st.StudentCode
            select new ClassMemberHistoryItemDto(
                m.Id,
                st.Id,
                st.StudentCode,
                st.FullName,
                st.Status,
                schoolClass.Id,
                schoolClass.Code,
                schoolClass.Name,
                m.ClassType,
                m.StartDate,
                m.EndDate,
                m.CreatedBy,
                m.EndedBy,
                m.Reason,
                m.EndReason))
            .ToListAsync(cancellationToken);

        var homeroomHistory = await (
            from h in personnelDb.HomeroomAssignments.AsNoTracking()
            join sf in personnelDb.Staff.AsNoTracking() on h.StaffId equals sf.Id
            where h.ClassId == classId
            orderby h.EndAt == null descending, h.StartAt descending
            select new HomeroomHistoryItemDto(
                h.Id,
                h.ClassId,
                sf.Id,
                sf.StaffCode,
                sf.FullName,
                h.StartAt,
                h.EndAt,
                h.AssignedBy,
                h.EndedBy,
                h.Reason,
                h.EndReason))
            .ToListAsync(cancellationToken);

        return new SchoolClassDetailDto(
            ClassInfo: summaryDto,
            ActiveMembers: memberships.Where(m => m.EndDate is null).ToList(),
            MembershipHistory: memberships,
            HomeroomHistory: homeroomHistory);
    }

    public async Task<Guid> CreateClassAsync(CreateClassCommand command, CancellationToken cancellationToken = default)
    {
        var now = clock.BusinessNow;
        string code;

        if (string.IsNullOrWhiteSpace(command.Code))
        {
            // FR-DATA-009: Auto-generate guaranteed unique class code when left empty
            var currentCount = await personnelDb.Classes
                .IgnoreQueryFilters()
                .CountAsync(c => c.Type == command.Type, cancellationToken);

            int seq = currentCount + 1;
            do
            {
                code = SchoolClass.GenerateCode(command.Type, now, seq++);
            }
            while (await personnelDb.Classes.IgnoreQueryFilters().AnyAsync(c => c.Code == code && !c.IsDeleted, cancellationToken));
        }
        else
        {
            code = command.Code.Trim().ToUpperInvariant();
            var exists = await personnelDb.Classes.AnyAsync(c => c.Code == code, cancellationToken);
            Guard.Ensure(!exists, "CLASS_CODE_EXISTS", $"Mã lớp '{code}' đã tồn tại trong hệ thống.");
        }

        var schoolClass = SchoolClass.Create(
            code,
            command.Name,
            command.Type,
            command.CohortName,
            command.Description,
            now,
            currentUser.UserName);

        personnelDb.Classes.Add(schoolClass);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "CLASS_CREATED",
            "SchoolClass",
            schoolClass.Id.ToString(),
            afterState: new { schoolClass.Code, schoolClass.Name, Type = schoolClass.Type.ToString(), schoolClass.CohortName },
            cancellationToken: cancellationToken);

        return schoolClass.Id;
    }

    public async Task UpdateClassAsync(UpdateClassCommand command, CancellationToken cancellationToken = default)
    {
        var schoolClass = await personnelDb.Classes
            .FirstOrDefaultAsync(c => c.Id == command.ClassId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy lớp cần cập nhật.");

        var before = new { schoolClass.Name, schoolClass.CohortName, schoolClass.Description, schoolClass.IsActive };
        schoolClass.Update(command.Name, command.CohortName, command.Description, command.IsActive, clock.BusinessNow, currentUser.UserName);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "CLASS_UPDATED",
            "SchoolClass",
            schoolClass.Id.ToString(),
            beforeState: before,
            afterState: new { schoolClass.Name, schoolClass.CohortName, schoolClass.Description, schoolClass.IsActive },
            cancellationToken: cancellationToken);
    }

    public async Task DeleteClassAsync(Guid classId, string reason, CancellationToken cancellationToken = default)
    {
        var schoolClass = await personnelDb.Classes
            .FirstOrDefaultAsync(c => c.Id == classId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy lớp cần xóa.");

        var hasAnyMemberships = await personnelDb.ClassMemberships
            .AnyAsync(m => m.ClassId == classId && m.EndDate == null, cancellationToken);

        Guard.Ensure(
            !hasAnyMemberships,
            "CLASS_HAS_ACTIVE_STUDENTS",
            "Không thể xóa lớp đang có học viên theo học. Vui lòng chuyển lớp hoặc chuyển trạng thái Ngừng hoạt động.");

        schoolClass.SoftDelete(clock.BusinessNow, currentUser.UserName);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "CLASS_SOFT_DELETED",
            "SchoolClass",
            schoolClass.Id.ToString(),
            beforeState: new { schoolClass.Code, schoolClass.Name, Type = schoolClass.Type.ToString() },
            reason: reason,
            cancellationToken: cancellationToken);
    }

    public async Task<Guid> AddStudentToCustomClassAsync(
        AddStudentToCustomClassCommand command,
        CancellationToken cancellationToken = default)
    {
        var customClass = await personnelDb.Classes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == command.ClassId && c.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy lớp hoặc lớp đã ngừng hoạt động.");

        Guard.Ensure(
            customClass.Type == ClassType.Custom,
            "MEMBERSHIP_NOT_CUSTOM_CLASS",
            "Thao tác thêm thành viên lớp chuyên đề chỉ áp dụng cho lớp loại CUSTOM. Để đổi lớp PLATOON, vui lòng dùng chức năng Chuyển lớp quản lý.");

        var student = await personnelDb.Students
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.StudentId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy học viên.");

        var alreadyActive = await personnelDb.ClassMemberships
            .AnyAsync(m => m.ClassId == customClass.Id && m.StudentId == student.Id && m.EndDate == null, cancellationToken);

        Guard.Ensure(
            !alreadyActive,
            "MEMBERSHIP_ALREADY_ACTIVE",
            $"Học viên '{student.FullName}' ({student.StudentCode}) đang là thành viên hiệu lực của lớp '{customClass.Code}'.");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        var membership = ClassMembership.Enroll(
            student.Id,
            customClass.Id,
            ClassType.Custom,
            now,
            actor,
            command.Reason ?? "Bổ sung vào lớp chuyên đề/giảng dạy");

        personnelDb.ClassMemberships.Add(membership);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "CUSTOM_CLASS_MEMBER_ADDED",
            "ClassMembership",
            membership.Id.ToString(),
            afterState: new { customClass.Code, student.StudentCode, student.FullName },
            reason: command.Reason,
            cancellationToken: cancellationToken);

        return membership.Id;
    }

    public async Task EndCustomClassMembershipAsync(
        EndCustomClassMembershipCommand command,
        CancellationToken cancellationToken = default)
    {
        var membership = await personnelDb.ClassMemberships
            .FirstOrDefaultAsync(m => m.Id == command.MembershipId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy bản ghi thành viên lớp.");

        Guard.Ensure(
            membership.ClassType == ClassType.Custom,
            "PLATOON_CANNOT_BE_ENDED_WITHOUT_TRANSFER",
            "Không thể rút học viên khỏi lớp quản lý (PLATOON) mà không chuyển sang PLATOON khác (mỗi học viên phải có đúng 1 PLATOON hiệu lực theo FR-DATA-006).");

        membership.EndMembership(clock.BusinessNow, currentUser.UserName ?? "system", command.Reason);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "CUSTOM_CLASS_MEMBER_ENDED",
            "ClassMembership",
            membership.Id.ToString(),
            afterState: new { membership.ClassId, membership.StudentId, membership.EndDate },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    public async Task<Guid> AssignHomeroomTeacherAsync(
        AssignHomeroomTeacherCommand command,
        CancellationToken cancellationToken = default)
    {
        var schoolClass = await personnelDb.Classes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == command.ClassId && c.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy lớp cần phân công chủ nhiệm.");

        var newStaff = await personnelDb.Staff
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.StaffId && s.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy cán bộ chủ nhiệm hoặc cán bộ đã ngừng công tác.");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        var existingAssignments = await personnelDb.HomeroomAssignments
            .Where(h => h.ClassId == schoolClass.Id)
            .ToListAsync(cancellationToken);

        var currentActive = existingAssignments.FirstOrDefault(h => h.EndAt is null);
        Guid? previousStaffId = null;

        if (currentActive is not null)
        {
            Guard.Ensure(
                currentActive.StaffId != newStaff.Id,
                "HOMEROOM_SAME_STAFF_ALREADY_ACTIVE",
                $"Cán bộ '{newStaff.FullName}' đang là chủ nhiệm đương nhiệm của lớp '{schoolClass.Code}'.");

            previousStaffId = currentActive.StaffId;
            currentActive.EndAssignment(now, actor, $"Thay đổi phân công chủ nhiệm: {command.Reason}");
        }

        // Verify zero time-interval overlap across historical assignments (FR-DATA-008)
        HomeroomAssignment.EnsureNoTimeOverlap(existingAssignments, now);

        var assignment = HomeroomAssignment.Assign(
            schoolClass.Id,
            newStaff.Id,
            now,
            actor,
            command.Reason);

        personnelDb.HomeroomAssignments.Add(assignment);
        await personnelDb.SaveChangesAsync(cancellationToken);

        // Synchronize Identity UserRoles + UserDataScopes atomically inside the shared SQL transaction
        if (previousStaffId.HasValue)
        {
            await RevokeHomeroomClassScopeFromStaffAccountAsync(previousStaffId.Value, schoolClass.Id, now, actor, command.Reason, cancellationToken);
        }

        if (newStaff.UserId.HasValue)
        {
            await GrantHomeroomRoleAndClassScopeToUserAsync(newStaff.UserId.Value, schoolClass, now, actor, cancellationToken);
        }

        await auditService.RecordAsync(
            "HOMEROOM_TEACHER_ASSIGNED",
            "HomeroomAssignment",
            assignment.Id.ToString(),
            beforeState: new { PreviousStaffId = previousStaffId },
            afterState: new
            {
                ClassCode = schoolClass.Code,
                NewStaffCode = newStaff.StaffCode,
                NewStaffName = newStaff.FullName,
                assignment.StartAt
            },
            reason: command.Reason,
            cancellationToken: cancellationToken);

        return assignment.Id;
    }

    public async Task EndHomeroomAssignmentAsync(
        EndHomeroomAssignmentCommand command,
        CancellationToken cancellationToken = default)
    {
        var active = await personnelDb.HomeroomAssignments
            .FirstOrDefaultAsync(h => h.ClassId == command.ClassId && h.EndAt == null, cancellationToken)
            ?? throw new NotFoundAppException("Lớp này hiện không có phân công chủ nhiệm đang hiệu lực.");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        active.EndAssignment(now, actor, command.Reason);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await RevokeHomeroomClassScopeFromStaffAccountAsync(active.StaffId, active.ClassId, now, actor, command.Reason, cancellationToken);

        await auditService.RecordAsync(
            "HOMEROOM_ASSIGNMENT_ENDED",
            "HomeroomAssignment",
            active.Id.ToString(),
            afterState: new { active.ClassId, active.StaffId, active.EndAt },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 3. STUDENTS, STATUS HISTORY & PLATOON TRANSFERS
    // =========================================================================

    public async Task<PagedResult<StudentListItemDto>> GetStudentsPagedAsync(
        GetStudentsPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var dbQuery = await ApplyStudentReadScopeAsync(personnelDb.Students.AsNoTracking(), scope, cancellationToken);

        if (query.StatusFilter.HasValue)
        {
            dbQuery = dbQuery.Where(s => s.Status == query.StatusFilter.Value);
        }

        if (query.ClassIdFilter.HasValue)
        {
            var filterClassId = query.ClassIdFilter.Value;
            dbQuery = dbQuery.Where(s =>
                s.CurrentPlatoonClassId == filterClassId
                || personnelDb.ClassMemberships.Any(m =>
                    m.StudentId == s.Id && m.ClassId == filterClassId && m.EndDate == null));
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            dbQuery = dbQuery.Where(s =>
                s.StudentCode.Contains(term)
                || s.FullName.Contains(term)
                || s.Hometown.Contains(term)
                || (s.Email != null && s.Email.Contains(term))
                || (s.PhoneNumber != null && s.PhoneNumber.Contains(term)));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var students = await dbQuery
            .OrderBy(s => s.GivenName)
            .ThenBy(s => s.FamilyAndMiddleName)
            .ThenBy(s => s.StudentCode)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        var dtos = await BuildStudentListItemDtosAsync(students, cancellationToken);

        return new PagedResult<StudentListItemDto>(
            dtos,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }

    public async Task<StudentDetailDto> GetStudentDetailAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var scopedStudents = await ApplyStudentReadScopeAsync(personnelDb.Students.AsNoTracking(), scope, cancellationToken);
        var student = await scopedStudents.FirstOrDefaultAsync(s => s.Id == studentId, cancellationToken);

        if (student is null)
        {
            var exists = await personnelDb.Students.AsNoTracking().AnyAsync(s => s.Id == studentId, cancellationToken);
            if (exists)
            {
                throw new ForbiddenAccessException("Hồ sơ học viên này nằm ngoài phạm vi lớp/quyền hạn được giao.");
            }

            throw new NotFoundAppException("Không tìm thấy hồ sơ học viên.");
        }

        var profileDto = (await BuildStudentListItemDtosAsync([student], cancellationToken)).Single();

        var statusHistories = await personnelDb.StudentStatusHistories
            .AsNoTracking()
            .Where(h => h.StudentId == studentId)
            .OrderByDescending(h => h.ChangedAt)
            .Select(h => new StudentStatusHistoryItemDto(
                h.Id,
                h.PreviousStatus,
                h.NewStatus,
                h.EffectiveDate,
                h.Reason,
                h.ChangedAt,
                h.ChangedBy))
            .ToListAsync(cancellationToken);

        var memberships = await (
            from m in personnelDb.ClassMemberships.AsNoTracking()
            join c in personnelDb.Classes.AsNoTracking() on m.ClassId equals c.Id
            where m.StudentId == studentId
            orderby m.EndDate == null descending, m.StartDate descending
            select new ClassMemberHistoryItemDto(
                m.Id,
                student.Id,
                student.StudentCode,
                student.FullName,
                student.Status,
                c.Id,
                c.Code,
                c.Name,
                m.ClassType,
                m.StartDate,
                m.EndDate,
                m.CreatedBy,
                m.EndedBy,
                m.Reason,
                m.EndReason))
            .ToListAsync(cancellationToken);

        return new StudentDetailDto(
            Profile: profileDto,
            StatusHistories: statusHistories,
            ClassMemberships: memberships);
    }

    public async Task<Guid> CreateStudentAsync(CreateStudentCommand command, CancellationToken cancellationToken = default)
    {
        var cleanCode = command.StudentCode.Trim().ToUpperInvariant();
        var duplicate = await personnelDb.Students.AnyAsync(s => s.StudentCode == cleanCode, cancellationToken);
        Guard.Ensure(!duplicate, "STUDENT_CODE_EXISTS", $"Mã học viên '{cleanCode}' đã tồn tại.");

        var platoon = await personnelDb.Classes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == command.InitialPlatoonClassId && c.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy lớp quản lý (PLATOON) được chọn.");

        Guard.Ensure(
            platoon.Type == ClassType.Platoon,
            "STUDENT_INITIAL_CLASS_MUST_BE_PLATOON",
            "Lớp quản lý chính của học viên bắt buộc phải thuộc loại PLATOON (Trung đội / Lớp quản lý) (FR-DATA-006).");

        if (command.UserId.HasValue)
        {
            await EnsureUserAccountAvailableForStudentAsync(command.UserId.Value, excludeStudentId: null, cancellationToken);
        }

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        var student = Student.Create(
            cleanCode,
            command.FullName,
            command.DateOfBirth,
            command.Gender,
            command.Hometown,
            command.PhoneNumber,
            command.Email,
            platoon.Id,
            StudentStatus.Studying,
            command.UserId,
            now,
            actor);

        var initialMembership = ClassMembership.Enroll(
            student.Id,
            platoon.Id,
            ClassType.Platoon,
            now,
            actor,
            "Phân lớp quản lý khi tiếp nhận hồ sơ học viên");

        var initialStatusHistory = StudentStatusHistory.Create(
            student.Id,
            previousStatus: null,
            StudentStatus.Studying,
            DateOnly.FromDateTime(now.DateTime),
            "Khởi tạo hồ sơ học viên mới",
            now,
            actor);

        personnelDb.Students.Add(student);
        personnelDb.ClassMemberships.Add(initialMembership);
        personnelDb.StudentStatusHistories.Add(initialStatusHistory);
        await personnelDb.SaveChangesAsync(cancellationToken);

        if (command.UserId.HasValue)
        {
            await SyncStudentIdentityScopeAsync(command.UserId.Value, student, platoon, now, actor, cancellationToken);
        }

        await auditService.RecordAsync(
            "STUDENT_CREATED",
            "Student",
            student.Id.ToString(),
            afterState: new
            {
                student.StudentCode,
                student.FullName,
                PlatoonCode = platoon.Code,
                Status = student.Status.ToString(),
                student.UserId
            },
            cancellationToken: cancellationToken);

        return student.Id;
    }

    public async Task UpdateStudentProfileAsync(
        UpdateStudentProfileCommand command,
        CancellationToken cancellationToken = default)
    {
        var student = await personnelDb.Students
            .FirstOrDefaultAsync(s => s.Id == command.StudentId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy hồ sơ học viên cần cập nhật.");

        if (command.UserId.HasValue)
        {
            await EnsureUserAccountAvailableForStudentAsync(command.UserId.Value, excludeStudentId: student.Id, cancellationToken);
        }

        var before = new
        {
            student.FullName,
            student.DateOfBirth,
            Gender = student.Gender.ToString(),
            student.Hometown,
            student.PhoneNumber,
            student.Email,
            student.UserId
        };

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        student.UpdateProfile(
            command.FullName,
            command.DateOfBirth,
            command.Gender,
            command.Hometown,
            command.PhoneNumber,
            command.Email,
            command.UserId,
            now,
            actor);

        await personnelDb.SaveChangesAsync(cancellationToken);

        if (command.UserId.HasValue)
        {
            var platoon = await personnelDb.Classes.AsNoTracking()
                .FirstAsync(c => c.Id == student.CurrentPlatoonClassId, cancellationToken);
            await SyncStudentIdentityScopeAsync(command.UserId.Value, student, platoon, now, actor, cancellationToken);
        }

        await auditService.RecordAsync(
            "STUDENT_PROFILE_UPDATED",
            "Student",
            student.Id.ToString(),
            beforeState: before,
            afterState: new
            {
                student.FullName,
                student.DateOfBirth,
                Gender = student.Gender.ToString(),
                student.Hometown,
                student.PhoneNumber,
                student.Email,
                student.UserId
            },
            cancellationToken: cancellationToken);
    }

    public async Task ChangeStudentStatusAsync(
        ChangeStudentStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        var student = await personnelDb.Students
            .FirstOrDefaultAsync(s => s.Id == command.StudentId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy hồ sơ học viên.");

        var oldStatus = student.Status;
        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        var history = student.ChangeStatus(
            command.NewStatus,
            command.EffectiveDate,
            command.Reason,
            now,
            actor);

        personnelDb.StudentStatusHistories.Add(history);
        await personnelDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "STUDENT_STATUS_CHANGED",
            "Student",
            student.Id.ToString(),
            beforeState: new { Status = oldStatus.ToString() },
            afterState: new { Status = student.Status.ToString(), EffectiveDate = command.EffectiveDate.ToString("yyyy-MM-dd") },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    public async Task TransferStudentPlatoonAsync(
        TransferStudentPlatoonCommand command,
        CancellationToken cancellationToken = default)
    {
        var student = await personnelDb.Students
            .FirstOrDefaultAsync(s => s.Id == command.StudentId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy hồ sơ học viên.");

        var newPlatoon = await personnelDb.Classes
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == command.NewPlatoonClassId && c.IsActive, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy lớp quản lý (PLATOON) chuyển đến.");

        Guard.Ensure(
            newPlatoon.Type == ClassType.Platoon,
            "TRANSFER_TARGET_MUST_BE_PLATOON",
            "Chức năng chuyển lớp quản lý chỉ áp dụng cho lớp loại PLATOON.");

        Guard.Ensure(
            student.CurrentPlatoonClassId != newPlatoon.Id,
            "TRANSFER_SAME_PLATOON",
            $"Học viên hiện đã thuộc lớp '{newPlatoon.Code}'.");

        var oldPlatoon = await personnelDb.Classes
            .AsNoTracking()
            .FirstAsync(c => c.Id == student.CurrentPlatoonClassId, cancellationToken);

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        var currentActiveMembership = await personnelDb.ClassMemberships
            .FirstOrDefaultAsync(
                m => m.StudentId == student.Id && m.ClassType == ClassType.Platoon && m.EndDate == null,
                cancellationToken);

        if (currentActiveMembership is not null)
        {
            currentActiveMembership.EndMembership(now, actor, command.Reason);
            // Save ending the old PLATOON first so the filtered unique index [ClassType]='Platoon' AND [EndDate] IS NULL allows inserting the new active PLATOON!
            await personnelDb.SaveChangesAsync(cancellationToken);
        }

        var newMembership = ClassMembership.Enroll(
            student.Id,
            newPlatoon.Id,
            ClassType.Platoon,
            now,
            actor,
            command.Reason);

        student.ApplyPlatoonTransfer(newPlatoon.Id, now, actor);
        personnelDb.ClassMemberships.Add(newMembership);
        await personnelDb.SaveChangesAsync(cancellationToken);

        if (student.UserId.HasValue)
        {
            await SyncStudentIdentityScopeAsync(student.UserId.Value, student, newPlatoon, now, actor, cancellationToken);
        }

        await auditService.RecordAsync(
            "STUDENT_PLATOON_TRANSFERRED",
            "Student",
            student.Id.ToString(),
            beforeState: new { PlatoonId = oldPlatoon.Id, PlatoonCode = oldPlatoon.Code },
            afterState: new { PlatoonId = newPlatoon.Id, PlatoonCode = newPlatoon.Code },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // PRIVATE DATA SCOPE & CROSS-SCHEMA HELPERS
    // =========================================================================

    private void EnforceFacultyWriteScope(UserDataScopeContext scope, Guid targetFacultyId)
    {
        if (currentUser.HasPermission(PermissionCatalog.Personnel.ManageFaculties))
        {
            return;
        }

        if (currentUser.HasPermission(PermissionCatalog.Personnel.ManageFacultyLecturers)
            && scope.FacultyIds.Contains(targetFacultyId))
        {
            return;
        }

        throw new ForbiddenAccessException(
            "Bạn chỉ được phép tạo hoặc cập nhật giảng viên thuộc đúng Khoa mình quản lý.");
    }

    /// <summary>
    /// Linking an account to a lecturer profile, or moving a linked profile, also moves the account into the profile's
    /// Faculty (SyncLecturerIdentityScopeAsync), so an actor without ManageFaculties may only do it with an account
    /// they already manage (AccountDelegationPolicy.CanManageAccount).
    /// </summary>
    private async Task EnforceLecturerAccountLinkAuthorityAsync(
        Guid userId,
        UserDataScopeContext actorScope,
        CancellationToken cancellationToken)
    {
        if (currentUser.HasPermission(PermissionCatalog.Personnel.ManageFaculties))
        {
            return;
        }

        var targetCategory = await identityDb.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.Category)
            .SingleAsync(cancellationToken);

        var targetRoles = await (
            from ur in identityDb.UserRoles.AsNoTracking()
            join r in identityDb.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where ur.UserId == userId
            select r.Name!)
            .ToListAsync(cancellationToken);

        var targetScopes = await identityDb.UserDataScopes
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.IsActive && s.TargetEntityId != null)
            .Select(s => new { s.ScopeType, TargetId = s.TargetEntityId!.Value })
            .ToListAsync(cancellationToken);

        var canManage = AccountDelegationPolicy.CanManageAccount(
            actorPermissions: currentUser.Permissions,
            actorFacultyIds: actorScope.FacultyIds,
            actorHomeroomClassIds: actorScope.HomeroomClassIds,
            actorHasInstitutionStudentScope: actorScope.HasInstitutionWideStudentManage,
            targetCategory: targetCategory,
            targetRoles: targetRoles.ToHashSet(StringComparer.OrdinalIgnoreCase),
            targetFacultyIds: targetScopes.Where(s => s.ScopeType == DataScopeType.Faculty).Select(s => s.TargetId).ToHashSet(),
            targetClassIds: targetScopes.Where(s => s.ScopeType == DataScopeType.Class).Select(s => s.TargetId).ToHashSet());

        if (!canManage)
        {
            throw new ForbiddenAccessException(
                "Bạn chỉ được liên kết hoặc chuyển khoa cho tài khoản mình có quyền quản lý (với Khoa: giảng viên của khoa mình, không kiêm vai trò khác).");
        }
    }

    private IQueryable<SchoolClass> ApplyClassReadScope(
        IQueryable<SchoolClass> query,
        UserDataScopeContext scope)
    {
        var canSeeAll = scope.HasInstitutionWideAcademicRead
                        || scope.HasInstitutionWideAcademicManage
                        || scope.HasInstitutionWideStudentManage
                        || currentUser.HasPermission(PermissionCatalog.Personnel.ManageClasses)
                        || currentUser.HasPermission(PermissionCatalog.Personnel.ManageHomeroom);

        if (canSeeAll)
        {
            return query;
        }

        if (currentUser.HasPermission(PermissionCatalog.Personnel.ViewClasses) && scope.HomeroomClassIds.Count > 0)
        {
            var classIds = scope.HomeroomClassIds.ToList();
            return query.Where(c => classIds.Contains(c.Id));
        }

        throw new ForbiddenAccessException();
    }

    private async Task<IQueryable<Student>> ApplyStudentReadScopeAsync(
        IQueryable<Student> query,
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        var canSeeAll = scope.HasInstitutionWideAcademicRead
                        || scope.HasInstitutionWideAcademicManage
                        || scope.HasInstitutionWideStudentManage
                        || currentUser.HasPermission(PermissionCatalog.Personnel.ManageStudents);

        if (canSeeAll)
        {
            return query;
        }

        // Students also hold ViewStudents and a Class scope, so only the CHU_NHIEM role opens a whole class.
        var hasHomeroomScope = currentUser.Roles.Contains(SystemRoles.HomeroomTeacher)
                               && currentUser.HasPermission(PermissionCatalog.Personnel.ViewStudents)
                               && scope.HomeroomClassIds.Count > 0;

        // Lecturer sees students enrolled in their assigned Course Offerings (04_RBAC_PERMISSION_MATRIX L45)
        List<Guid> taughtStudentIds = [];
        if (currentUser.HasPermission(PermissionCatalog.Personnel.ViewStudents)
            && currentUser.Roles.Contains(SystemRoles.Lecturer))
        {
            var assignedOfferingIds = scope.AssignedCourseOfferingIds.ToHashSet();
            if (currentUser.UserId.HasValue)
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
                    var dbCourseIds = await academicDb.CourseOfferingLecturers
                        .AsNoTracking()
                        .Where(cl => cl.LecturerId == myLecturerId.Value && cl.IsActive)
                        .Select(cl => cl.CourseOfferingId)
                        .ToListAsync(cancellationToken);

                    foreach (var cid in dbCourseIds)
                    {
                        assignedOfferingIds.Add(cid);
                    }
                }
            }

            if (assignedOfferingIds.Count > 0)
            {
                var courseIds = assignedOfferingIds.ToList();
                taughtStudentIds = await academicDb.CourseOfferingStudents
                    .AsNoTracking()
                    .Where(cos => courseIds.Contains(cos.CourseOfferingId)
                                  && cos.EnrollmentStatus == Domain.Academic.RosterEnrollmentStatus.Active)
                    .Select(cos => cos.StudentId)
                    .Distinct()
                    .ToListAsync(cancellationToken);
            }
        }

        var hasLecturerStudentScope = currentUser.Roles.Contains(SystemRoles.Lecturer)
                                      && currentUser.HasPermission(PermissionCatalog.Personnel.ViewStudents);
        var hasSelfStudentScope = currentUser.Roles.Contains(SystemRoles.Student) && currentUser.UserId.HasValue;

        if (!hasHomeroomScope && !hasLecturerStudentScope && !hasSelfStudentScope)
        {
            throw new ForbiddenAccessException("Bạn không có quyền truy cập danh sách hồ sơ học viên.");
        }

        var classIds = scope.HomeroomClassIds.ToList();
        var actorUserId = currentUser.UserId ?? Guid.Empty;
        var selfStudentId = scope.SelfStudentId ?? Guid.Empty;

        return query.Where(s =>
            (hasHomeroomScope && (
                classIds.Contains(s.CurrentPlatoonClassId)
                || personnelDb.ClassMemberships.Any(m =>
                    m.StudentId == s.Id && classIds.Contains(m.ClassId) && m.EndDate == null)))
            || (hasLecturerStudentScope && taughtStudentIds.Contains(s.Id))
            || (hasSelfStudentScope && (s.UserId == actorUserId || (selfStudentId != Guid.Empty && s.Id == selfStudentId))));
    }

    private async Task<IReadOnlyList<SchoolClassListItemDto>> BuildClassListItemDtosAsync(
        IReadOnlyList<SchoolClass> classes,
        CancellationToken cancellationToken)
    {
        if (classes.Count == 0)
        {
            return [];
        }

        var classIds = classes.Select(c => c.Id).ToList();

        var activeCounts = await personnelDb.ClassMemberships
            .AsNoTracking()
            .Where(m => classIds.Contains(m.ClassId) && m.EndDate == null)
            .GroupBy(m => m.ClassId)
            .Select(g => new { ClassId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ClassId, x => x.Count, cancellationToken);

        var activeHomerooms = await (
            from h in personnelDb.HomeroomAssignments.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on h.StaffId equals s.Id
            where classIds.Contains(h.ClassId) && h.EndAt == null
            select new { h.ClassId, StaffId = s.Id, s.StaffCode, s.FullName, h.StartAt })
            .ToDictionaryAsync(x => x.ClassId, cancellationToken);

        return classes.Select(c =>
        {
            activeHomerooms.TryGetValue(c.Id, out var hr);
            return new SchoolClassListItemDto(
                c.Id,
                c.Code,
                c.Name,
                c.Type,
                c.CohortName,
                c.Description,
                c.IsActive,
                activeCounts.GetValueOrDefault(c.Id, 0),
                hr?.StaffId,
                hr?.StaffCode,
                hr?.FullName,
                hr?.StartAt);
        }).ToList();
    }

    private async Task<IReadOnlyList<StudentListItemDto>> BuildStudentListItemDtosAsync(
        IReadOnlyList<Student> students,
        CancellationToken cancellationToken)
    {
        if (students.Count == 0)
        {
            return [];
        }

        var studentIds = students.Select(s => s.Id).ToList();
        var platoonIds = students.Select(s => s.CurrentPlatoonClassId).Distinct().ToList();

        var platoons = await personnelDb.Classes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(c => platoonIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var customMemberships = await (
            from m in personnelDb.ClassMemberships.AsNoTracking()
            join c in personnelDb.Classes.AsNoTracking() on m.ClassId equals c.Id
            where studentIds.Contains(m.StudentId) && m.ClassType == ClassType.Custom && m.EndDate == null
            orderby c.Code
            select new { m.StudentId, c.Code })
            .ToListAsync(cancellationToken);

        var customLookup = customMemberships.ToLookup(x => x.StudentId, x => x.Code);

        return students.Select(s =>
        {
            platoons.TryGetValue(s.CurrentPlatoonClassId, out var platoon);
            return new StudentListItemDto(
                s.Id,
                s.StudentCode,
                s.FullName,
                s.DateOfBirth,
                s.Gender,
                s.Hometown,
                s.PhoneNumber,
                s.Email,
                s.CurrentPlatoonClassId,
                platoon?.Code ?? "—",
                platoon?.Name ?? "—",
                customLookup[s.Id].ToList(),
                s.Status,
                s.UserId);
        }).ToList();
    }

    private async Task EnsureUserAccountAvailableForStaffAsync(
        Guid userId,
        Guid? excludeStaffId,
        CancellationToken cancellationToken)
    {
        var user = await identityDb.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
                   ?? throw new NotFoundAppException("Không tìm thấy tài khoản đăng nhập được chọn để liên kết.");

        Guard.Ensure(
            user.Category != AccountCategory.Student,
            "STAFF_CANNOT_LINK_STUDENT_ACCOUNT",
            "Không thể liên kết hồ sơ Cán bộ/Giảng viên với tài khoản thuộc nhóm Học viên.");

        var alreadyLinked = await personnelDb.Staff
            .AnyAsync(s => s.UserId == userId && (!excludeStaffId.HasValue || s.Id != excludeStaffId.Value), cancellationToken);

        Guard.Ensure(!alreadyLinked, "USER_ALREADY_LINKED_TO_STAFF", "Tài khoản này đã được liên kết với một hồ sơ cán bộ khác.");
    }

    private async Task EnsureUserAccountAvailableForStudentAsync(
        Guid userId,
        Guid? excludeStudentId,
        CancellationToken cancellationToken)
    {
        var user = await identityDb.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
                   ?? throw new NotFoundAppException("Không tìm thấy tài khoản học viên để liên kết.");

        Guard.Ensure(
            user.Category == AccountCategory.Student,
            "STUDENT_MUST_LINK_STUDENT_ACCOUNT",
            "Hồ sơ học viên chỉ được liên kết với tài khoản đăng nhập thuộc nhóm Học viên.");

        var alreadyLinked = await personnelDb.Students
            .AnyAsync(s => s.UserId == userId && (!excludeStudentId.HasValue || s.Id != excludeStudentId.Value), cancellationToken);

        Guard.Ensure(!alreadyLinked, "USER_ALREADY_LINKED_TO_STUDENT", "Tài khoản này đã được liên kết với một học viên khác.");
    }

    private async Task SyncLecturerIdentityScopeAsync(
        Guid userId,
        Faculty faculty,
        DateTimeOffset now,
        string? actor,
        CancellationToken cancellationToken)
    {
        var user = await identityDb.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return;
        }

        user.UnitOrClassCode = faculty.Code;
        user.UnitOrClassName = faculty.Name;
        user.UpdatedAt = now;
        user.UpdatedBy = actor;

        var activeFacultyScopes = await identityDb.UserDataScopes
            .Where(s => s.UserId == userId && s.IsActive && s.ScopeType == DataScopeType.Faculty)
            .ToListAsync(cancellationToken);

        foreach (var oldScope in activeFacultyScopes.Where(s => s.TargetEntityId != faculty.Id))
        {
            oldScope.Revoke(now, actor, "Đồng bộ Khoa của giảng viên");
        }

        if (!activeFacultyScopes.Any(s => s.TargetEntityId == faculty.Id))
        {
            identityDb.UserDataScopes.Add(UserDataScope.Grant(
                userId,
                DataScopeType.Faculty,
                faculty.Id,
                faculty.Code,
                faculty.Name,
                now,
                actor));
        }

        await identityDb.SaveChangesAsync(cancellationToken);
    }

    private async Task SyncStudentIdentityScopeAsync(
        Guid userId,
        Student student,
        SchoolClass platoon,
        DateTimeOffset now,
        string? actor,
        CancellationToken cancellationToken)
    {
        var user = await identityDb.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return;
        }

        user.OrganizationCode = student.StudentCode;
        user.UnitOrClassCode = platoon.Code;
        user.UnitOrClassName = platoon.Name;
        user.UpdatedAt = now;
        user.UpdatedBy = actor;

        var oldClassScopes = await identityDb.UserDataScopes
            .Where(s => s.UserId == userId && s.IsActive && (s.ScopeType == DataScopeType.Class || s.ScopeType == DataScopeType.Self))
            .ToListAsync(cancellationToken);

        foreach (var old in oldClassScopes)
        {
            if (old.ScopeType == DataScopeType.Class && old.TargetEntityId != platoon.Id)
            {
                old.Revoke(now, actor, "Đồng bộ chuyển lớp PLATOON của học viên");
            }
        }

        if (!oldClassScopes.Any(s => s.IsActive && s.ScopeType == DataScopeType.Class && s.TargetEntityId == platoon.Id))
        {
            identityDb.UserDataScopes.Add(UserDataScope.Grant(
                userId,
                DataScopeType.Class,
                platoon.Id,
                platoon.Code,
                platoon.Name,
                now,
                actor));
        }

        if (!oldClassScopes.Any(s => s.IsActive && s.ScopeType == DataScopeType.Self && s.TargetEntityId == student.Id))
        {
            identityDb.UserDataScopes.Add(UserDataScope.Grant(
                userId,
                DataScopeType.Self,
                student.Id,
                student.StudentCode,
                student.FullName,
                now,
                actor));
        }

        await identityDb.SaveChangesAsync(cancellationToken);
    }

    private async Task GrantHomeroomRoleAndClassScopeToUserAsync(
        Guid userId,
        SchoolClass schoolClass,
        DateTimeOffset now,
        string actor,
        CancellationToken cancellationToken)
    {
        var homeroomRole = await identityDb.Roles
            .FirstOrDefaultAsync(r => r.NormalizedName == SystemRoles.HomeroomTeacher, cancellationToken);

        if (homeroomRole is not null)
        {
            var hasRole = await identityDb.UserRoles
                .AnyAsync(ur => ur.UserId == userId && ur.RoleId == homeroomRole.Id, cancellationToken);

            if (!hasRole)
            {
                identityDb.UserRoles.Add(new IdentityUserRole<Guid>
                {
                    UserId = userId,
                    RoleId = homeroomRole.Id
                });
            }
        }

        var hasClassScope = await identityDb.UserDataScopes
            .AnyAsync(s => s.UserId == userId
                           && s.IsActive
                           && s.ScopeType == DataScopeType.Class
                           && s.TargetEntityId == schoolClass.Id,
                cancellationToken);

        if (!hasClassScope)
        {
            identityDb.UserDataScopes.Add(UserDataScope.Grant(
                userId,
                DataScopeType.Class,
                schoolClass.Id,
                schoolClass.Code,
                schoolClass.Name,
                now,
                actor));
        }

        await identityDb.SaveChangesAsync(cancellationToken);
    }

    private async Task RevokeHomeroomClassScopeFromStaffAccountAsync(
        Guid staffId,
        Guid classId,
        DateTimeOffset now,
        string actor,
        string reason,
        CancellationToken cancellationToken)
    {
        var staffUserId = await personnelDb.Staff
            .AsNoTracking()
            .Where(s => s.Id == staffId)
            .Select(s => s.UserId)
            .FirstOrDefaultAsync(cancellationToken);

        if (!staffUserId.HasValue)
        {
            return;
        }

        var matchingScopes = await identityDb.UserDataScopes
            .Where(s => s.UserId == staffUserId.Value
                        && s.IsActive
                        && s.ScopeType == DataScopeType.Class
                        && s.TargetEntityId == classId)
            .ToListAsync(cancellationToken);

        foreach (var sc in matchingScopes)
        {
            sc.Revoke(now, actor, reason);
        }

        await identityDb.SaveChangesAsync(cancellationToken);
    }
}
