using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Examination;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Examination;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Notification;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Examination;

public sealed class ExaminationService(
    ExaminationDbContext examinationDb,
    AcademicDbContext academicDb,
    PersonnelDbContext personnelDb,
    IdentityDbContext identityDb,
    NotificationDbContext notificationDb,
    AuditDbContext auditDb,
    IEligibilityApprovedCandidateProvider approvedCandidateProvider,
    IComponentGradeReadProvider componentGradeReadProvider,
    ICurrentUserService currentUser,
    IDataScopeService dataScopeService,
    IBusinessClock clock,
    IAuditService auditService,
    ICorrelationContext correlationContext) : IExaminationService
{
    private const string DefaultInstitutionName = "HỌC VIỆN KỸ THUẬT VÀ CÔNG NGHỆ AN NINH";

    private static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        WriteIndented = false
    };

    // =========================================================================
    // 1. OVERVIEW KPIs, EXAM ROOMS CATALOG & STAFFING / OFFERING LOOKUPS
    // =========================================================================

    public async Task<ExamOverviewKpiDto> GetOverviewAsync(
        Guid? semesterIdFilter,
        Guid? facultyIdFilter,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (IsStudentOnlyViewer(scope))
        {
            var myItems = await GetMyStudentExamScheduleAsync(semesterIdFilter, cancellationToken);
            int activeMyCount = myItems.Count(i => i.EligibilityStatus == ExamCandidateStatus.EligibleActive);
            int removedMyCount = myItems.Count(i => i.EligibilityStatus == ExamCandidateStatus.RemovedIneligible);
            int distinctExams = myItems.Select(i => i.ExamId).Distinct().Count();

            return new ExamOverviewKpiDto(
                IsStudentSelfView: true,
                IsInvigilatorPrimaryView: false,
                TotalExamsCount: distinctExams,
                DraftExamsCount: 0,
                PublishedOrInProgressExamsCount: distinctExams,
                TotalActiveRoomsCount: 0,
                TotalScheduledSubjectExamsCount: myItems.Count(i => i.SessionDate.HasValue),
                TotalActiveCandidatesCount: activeMyCount,
                TotalRemovedIneligibleCandidatesCount: removedMyCount);
        }

        bool isInvigilatorPrimary = IsInvigilatorOnlyViewer();
        var visibleAccess = await ResolveStaffExamVisibilityAsync(scope, semesterIdFilter, facultyIdFilter, cancellationToken);

        int activeCatalogRooms = await examinationDb.ExamRooms
            .AsNoTracking()
            .CountAsync(r => r.IsActive, cancellationToken);

        if (visibleAccess.VisibleExamIds.Count == 0)
        {
            return new ExamOverviewKpiDto(false, isInvigilatorPrimary, 0, 0, 0, activeCatalogRooms, 0, 0, 0);
        }

        var exams = await examinationDb.Exams
            .AsNoTracking()
            .Where(e => visibleAccess.VisibleExamIds.Contains(e.Id))
            .Select(e => new { e.Id, e.Status, e.IsCancelled })
            .ToListAsync(cancellationToken);

        var subjectExamsQuery = examinationDb.SubjectExams
            .AsNoTracking()
            .Where(se => visibleAccess.VisibleExamIds.Contains(se.ExamId));

        if (!visibleAccess.CanSeeAllInExam)
        {
            subjectExamsQuery = subjectExamsQuery.Where(se => visibleAccess.VisibleSubjectExamIds.Contains(se.Id));
        }

        var subjectExams = await subjectExamsQuery
            .Select(se => new { se.Id, se.ActiveCandidateCount, se.RemovedCandidateCount })
            .ToListAsync(cancellationToken);

        var seIds = subjectExams.Select(x => x.Id).ToList();
        int scheduledCount = seIds.Count == 0
            ? 0
            : await examinationDb.ExamSessions.AsNoTracking().CountAsync(s => seIds.Contains(s.SubjectExamId), cancellationToken);

        return new ExamOverviewKpiDto(
            IsStudentSelfView: false,
            IsInvigilatorPrimaryView: isInvigilatorPrimary,
            TotalExamsCount: exams.Count,
            DraftExamsCount: exams.Count(e => !e.IsCancelled && e.Status == ExamStatus.Draft),
            PublishedOrInProgressExamsCount: exams.Count(e => !e.IsCancelled && e.Status is ExamStatus.Published or ExamStatus.InProgress),
            TotalActiveRoomsCount: activeCatalogRooms,
            TotalScheduledSubjectExamsCount: scheduledCount,
            TotalActiveCandidatesCount: subjectExams.Sum(x => x.ActiveCandidateCount),
            TotalRemovedIneligibleCandidatesCount: subjectExams.Sum(x => x.RemovedCandidateCount));
    }

    public async Task<IReadOnlyList<ExamRoomItemDto>> GetExamRoomsAsync(
        bool onlyActive,
        string? searchTerm,
        CancellationToken cancellationToken = default)
    {
        var query = examinationDb.ExamRooms.AsNoTracking();
        if (onlyActive)
        {
            query = query.Where(r => r.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var term = searchTerm.Trim();
            query = query.Where(r =>
                r.Code.Contains(term)
                || r.Name.Contains(term)
                || r.BuildingOrLocation.Contains(term));
        }

        var rooms = await query
            .OrderByDescending(r => r.IsActive)
            .ThenBy(r => r.Code)
            .ToListAsync(cancellationToken);

        if (rooms.Count == 0)
        {
            return [];
        }

        var roomIds = rooms.Select(r => r.Id).ToList();
        var usageCounts = await (
            from sr in examinationDb.SessionRooms.AsNoTracking()
            join ex in examinationDb.Exams.AsNoTracking() on sr.ExamId equals ex.Id
            where roomIds.Contains(sr.ExamRoomId) && !ex.IsCancelled
            group sr by sr.ExamRoomId into g
            select new { ExamRoomId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ExamRoomId, x => x.Count, cancellationToken);

        return rooms.Select(r => new ExamRoomItemDto(
            Id: r.Id,
            Code: r.Code,
            Name: r.Name,
            BuildingOrLocation: r.BuildingOrLocation,
            Capacity: r.Capacity,
            IsActive: r.IsActive,
            Notes: r.Notes,
            ActiveSessionAllocationsCount: usageCounts.GetValueOrDefault(r.Id, 0))).ToList();
    }

    public async Task<ExamStaffingLookupsDto> GetStaffingLookupsAsync(
        Guid? facultyIdForOralLecturers,
        CancellationToken cancellationToken = default)
    {
        var staffRows = await personnelDb.Staff
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.GivenName)
            .ThenBy(s => s.FamilyAndMiddleName)
            .ThenBy(s => s.StaffCode)
            .ToListAsync(cancellationToken);

        var staffOptions = staffRows.Select(s => new StaffInvigilatorOptionDto(
            StaffId: s.Id,
            StaffCode: s.StaffCode,
            FullName: s.FullName,
            UnitName: s.UnitName,
            PositionTitle: s.PositionTitle,
            HasLinkedAccount: s.UserId.HasValue,
            DisplayLabel: $"{s.StaffCode} – {s.FullName} ({s.UnitName})")).ToList();

        var lecturersQuery =
            from l in personnelDb.Lecturers.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
            join f in personnelDb.Faculties.AsNoTracking() on l.FacultyId equals f.Id
            where l.IsActive && s.IsActive
            select new
            {
                LecturerId = l.Id,
                StaffId = s.Id,
                FacultyId = f.Id,
                FacultyCode = f.Code,
                FacultyName = f.Name,
                s.StaffCode,
                s.FullName,
                s.GivenName,
                s.FamilyAndMiddleName
            };

        if (facultyIdForOralLecturers.HasValue)
        {
            var facId = facultyIdForOralLecturers.Value;
            lecturersQuery = lecturersQuery.Where(x => x.FacultyId == facId);
        }

        var lecRows = await lecturersQuery
            .OrderBy(x => x.FacultyCode)
            .ThenBy(x => x.GivenName)
            .ThenBy(x => x.FamilyAndMiddleName)
            .ToListAsync(cancellationToken);

        var lecOptions = lecRows.Select(x => new FacultyOralLecturerOptionDto(
            LecturerId: x.LecturerId,
            StaffId: x.StaffId,
            FacultyId: x.FacultyId,
            FacultyCode: x.FacultyCode,
            FacultyName: x.FacultyName,
            StaffCode: x.StaffCode,
            FullName: x.FullName,
            DisplayLabel: $"{x.StaffCode} – {x.FullName} ({x.FacultyName})")).ToList();

        return new ExamStaffingLookupsDto(staffOptions, lecOptions);
    }

    public async Task<IReadOnlyList<EligibleCourseOfferingForExamOptionDto>> GetApprovedOfferingsForExamAsync(
        Guid semesterId,
        Guid? excludeExamId,
        CancellationToken cancellationToken = default)
    {
        var offerings = await (
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            where co.SemesterId == semesterId
                  && co.Status != CourseOfferingStatus.Draft
                  && co.Status != CourseOfferingStatus.Closed
            orderby sub.Code, co.Code
            select new { Offering = co, Subject = sub })
            .ToListAsync(cancellationToken);

        if (offerings.Count == 0)
        {
            return [];
        }

        HashSet<Guid> alreadyAddedOfferingIds = [];
        if (excludeExamId.HasValue)
        {
            alreadyAddedOfferingIds = (await examinationDb.SubjectExams
                .AsNoTracking()
                .Where(se => se.ExamId == excludeExamId.Value)
                .Select(se => se.CourseOfferingId)
                .ToListAsync(cancellationToken))
                .ToHashSet();
        }

        var classIds = offerings.Select(x => x.Offering.ClassId).Distinct().ToList();
        var facIds = offerings.Select(x => x.Subject.FacultyId).Distinct().ToList();

        var classesMap = await personnelDb.Classes.AsNoTracking().Where(c => classIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
        var facultiesMap = await personnelDb.Faculties.AsNoTracking().Where(f => facIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);

        var result = new List<EligibleCourseOfferingForExamOptionDto>();
        foreach (var item in offerings)
        {
            if (alreadyAddedOfferingIds.Contains(item.Offering.Id))
            {
                continue;
            }

            var approvedPkg = await approvedCandidateProvider.GetLatestApprovedCandidatesForCourseOfferingAsync(
                item.Offering.Id,
                cancellationToken);

            if (approvedPkg is null || approvedPkg.EligibleCandidates.Count == 0)
            {
                continue;
            }

            classesMap.TryGetValue(item.Offering.ClassId, out var cls);
            facultiesMap.TryGetValue(item.Subject.FacultyId, out var fac);
            var clsCode = cls?.Code ?? approvedPkg.ClassCode;
            var clsName = cls?.Name ?? clsCode;
            var clsType = cls?.Type ?? ClassType.Platoon;
            var facName = fac?.Name ?? "—";

            result.Add(new EligibleCourseOfferingForExamOptionDto(
                CourseOfferingId: item.Offering.Id,
                CourseOfferingCode: item.Offering.Code,
                SubjectId: item.Subject.Id,
                SubjectCode: item.Subject.Code,
                SubjectName: item.Subject.Name,
                FacultyId: item.Subject.FacultyId,
                FacultyName: facName,
                ClassId: item.Offering.ClassId,
                ClassCode: clsCode,
                ClassName: clsName,
                ClassType: clsType,
                ApprovalSnapshotId: approvedPkg.ApprovalSnapshotId,
                ApprovalVersionNumber: approvedPkg.VersionNumber,
                ApprovalDocumentCode: approvedPkg.DocumentCode,
                EligibleCandidatesCount: approvedPkg.EligibleCandidates.Count,
                ApprovedAt: approvedPkg.ApprovedAt,
                ApprovedByFullName: approvedPkg.ApprovedByFullName,
                DisplayLabel: $"{item.Offering.Code} – {item.Subject.Name} (Lớp {clsCode} · {approvedPkg.EligibleCandidates.Count} thí sinh đủ ĐK · Biên bản v{approvedPkg.VersionNumber})"));
        }

        return result;
    }

    // =========================================================================
    // 2. PAGED EXAMS, EXAM DETAIL, CONFLICT CHECKS, SELF-VIEWS & EXCEL/PDF EXPORT
    // =========================================================================

    public async Task<PagedResult<ExamListItemDto>> GetExamsPagedAsync(
        GetExamsPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (IsStudentOnlyViewer(scope))
        {
            throw new ForbiddenAccessException(
                "Tài khoản Học viên chỉ tra cứu lịch thi, phòng thi và Số báo danh (SBD) cá nhân của chính mình (FR-IAM-004).");
        }

        var visibleAccess = await ResolveStaffExamVisibilityAsync(scope, query.SemesterIdFilter, query.FacultyIdFilter, cancellationToken);
        if (visibleAccess.VisibleExamIds.Count == 0)
        {
            return new PagedResult<ExamListItemDto>([], 0, query.NormalizedPageIndex, query.NormalizedPageSize);
        }

        var dbQuery = examinationDb.Exams
            .AsNoTracking()
            .Where(e => visibleAccess.VisibleExamIds.Contains(e.Id));

        if (query.ExamTypeFilter.HasValue)
        {
            dbQuery = dbQuery.Where(e => e.ExamType == query.ExamTypeFilter.Value);
        }

        if (query.StatusFilter.HasValue)
        {
            dbQuery = dbQuery.Where(e => e.Status == query.StatusFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            dbQuery = dbQuery.Where(e =>
                e.Code.Contains(term)
                || e.Name.Contains(term)
                || (e.Description != null && e.Description.Contains(term)));
        }

        int totalCount = await dbQuery.CountAsync(cancellationToken);
        var exams = await dbQuery
            .OrderByDescending(e => e.StartDate)
            .ThenByDescending(e => e.CreatedAt)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        if (exams.Count == 0)
        {
            return new PagedResult<ExamListItemDto>([], totalCount, query.NormalizedPageIndex, query.NormalizedPageSize);
        }

        var examIds = exams.Select(e => e.Id).ToList();
        var semIds = exams.Select(e => e.SemesterId).Distinct().ToList();

        var semestersMap = await (
            from sem in academicDb.Semesters.AsNoTracking()
            join yr in academicDb.AcademicYears.AsNoTracking() on sem.AcademicYearId equals yr.Id
            where semIds.Contains(sem.Id)
            select new { sem.Id, sem.Code, sem.Name, YearCode = yr.Code })
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var subjectExams = await examinationDb.SubjectExams
            .AsNoTracking()
            .Where(se => examIds.Contains(se.ExamId))
            .ToListAsync(cancellationToken);

        if (!visibleAccess.CanSeeAllInExam)
        {
            subjectExams = subjectExams.Where(se => visibleAccess.VisibleSubjectExamIds.Contains(se.Id)).ToList();
        }

        var seIds = subjectExams.Select(x => x.Id).ToList();
        var sessions = seIds.Count == 0
            ? []
            : await examinationDb.ExamSessions.AsNoTracking().Where(s => seIds.Contains(s.SubjectExamId)).ToListAsync(cancellationToken);

        var sessionRooms = seIds.Count == 0
            ? []
            : await examinationDb.SessionRooms.AsNoTracking().Where(sr => seIds.Contains(sr.SubjectExamId)).ToListAsync(cancellationToken);

        if (visibleAccess.RestrictToSpecificSessionRooms)
        {
            sessionRooms = sessionRooms.Where(sr => visibleAccess.VisibleSessionRoomIds.Contains(sr.Id)).ToList();
        }

        var seByExam = subjectExams.ToLookup(x => x.ExamId);
        var sesByExam = sessions.ToLookup(x => x.ExamId);
        var roomsByExam = sessionRooms.ToLookup(x => x.ExamId);
        bool canManage = currentUser.HasPermission(PermissionCatalog.Examination.ManageExams);

        var items = exams.Select(e =>
        {
            semestersMap.TryGetValue(e.SemesterId, out var sem);
            var subList = seByExam[e.Id].ToList();

            return new ExamListItemDto(
                Id: e.Id,
                Code: e.Code,
                Name: e.Name,
                AcademicYearCode: sem?.YearCode ?? "—",
                SemesterId: e.SemesterId,
                SemesterCode: sem?.Code ?? "—",
                SemesterName: sem?.Name ?? "—",
                ExamType: e.ExamType,
                Status: e.Status,
                IsCancelled: e.IsCancelled,
                StartDate: e.StartDate,
                EndDate: e.EndDate,
                SubjectExamsCount: subList.Count,
                ScheduledSessionsCount: sesByExam[e.Id].Count(),
                AllocatedRoomsCount: roomsByExam[e.Id].Count(),
                ActiveCandidatesCount: subList.Sum(x => x.ActiveCandidateCount),
                RemovedCandidatesCount: subList.Sum(x => x.RemovedCandidateCount),
                PublishedAt: e.PublishedAt,
                PublishedByFullName: e.PublishedByFullName,
                Description: e.Description,
                CanCurrentUserManage: canManage && !e.IsCancelled && e.Status is not ExamStatus.Completed and not ExamStatus.Locked);
        }).ToList();

        return new PagedResult<ExamListItemDto>(items, totalCount, query.NormalizedPageIndex, query.NormalizedPageSize);
    }

    public async Task<ExamDetailDto> GetExamDetailAsync(
        Guid examId,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (IsStudentOnlyViewer(scope))
        {
            throw new ForbiddenAccessException(
                "Tài khoản Học viên chỉ được phép xem lịch thi, phòng thi và Số báo danh của cá nhân mình.");
        }

        var exam = await examinationDb.Exams
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == examId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Kỳ thi.");

        var visibleAccess = await ResolveStaffExamVisibilityAsync(scope, null, null, cancellationToken);
        if (!visibleAccess.VisibleExamIds.Contains(exam.Id))
        {
            throw new ForbiddenAccessException("Kỳ thi này nằm ngoài phạm vi đơn vị / phân công coi thi của bạn.");
        }

        var semInfo = await (
            from sem in academicDb.Semesters.AsNoTracking().IgnoreQueryFilters()
            join yr in academicDb.AcademicYears.AsNoTracking().IgnoreQueryFilters() on sem.AcademicYearId equals yr.Id
            where sem.Id == exam.SemesterId
            select new
            {
                SemesterCode = sem.Code,
                SemesterName = sem.Name,
                YearId = yr.Id,
                YearCode = yr.Code,
                YearName = yr.Name
            })
            .FirstOrDefaultAsync(cancellationToken);

        var subjectExams = await examinationDb.SubjectExams
            .AsNoTracking()
            .Where(se => se.ExamId == exam.Id)
            .OrderBy(se => se.CreatedAt)
            .ToListAsync(cancellationToken);

        if (!visibleAccess.CanSeeAllInExam)
        {
            subjectExams = subjectExams.Where(se => visibleAccess.VisibleSubjectExamIds.Contains(se.Id)).ToList();
        }

        var seIds = subjectExams.Select(se => se.Id).ToList();
        var offeringIds = subjectExams.Select(se => se.CourseOfferingId).Distinct().ToList();
        var subjectIds = subjectExams.Select(se => se.SubjectId).Distinct().ToList();
        var facultyIds = subjectExams.Select(se => se.FacultyId).Distinct().ToList();
        var classIds = subjectExams.Select(se => se.ClassId).Distinct().ToList();

        var offeringsMap = offeringIds.Count == 0
            ? new Dictionary<Guid, CourseOffering>()
            : await academicDb.CourseOfferings.AsNoTracking().IgnoreQueryFilters().Where(o => offeringIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, cancellationToken);

        var subjectsMap = subjectIds.Count == 0
            ? new Dictionary<Guid, Subject>()
            : await academicDb.Subjects.AsNoTracking().IgnoreQueryFilters().Where(s => subjectIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken);

        var facultiesMap = facultyIds.Count == 0
            ? new Dictionary<Guid, Faculty>()
            : await personnelDb.Faculties.AsNoTracking().IgnoreQueryFilters().Where(f => facultyIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);

        var classesMap = classIds.Count == 0
            ? new Dictionary<Guid, SchoolClass>()
            : await personnelDb.Classes.AsNoTracking().IgnoreQueryFilters().Where(c => classIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);

        var sessions = seIds.Count == 0
            ? []
            : await examinationDb.ExamSessions.AsNoTracking().Where(s => seIds.Contains(s.SubjectExamId)).ToListAsync(cancellationToken);
        var sessionBySubjectExam = sessions.ToDictionary(s => s.SubjectExamId);

        var sessionRooms = seIds.Count == 0
            ? []
            : await examinationDb.SessionRooms
                .AsNoTracking()
                .Where(sr => seIds.Contains(sr.SubjectExamId))
                .OrderBy(sr => sr.RoomOrderNumber)
                .ToListAsync(cancellationToken);

        if (visibleAccess.RestrictToSpecificSessionRooms)
        {
            sessionRooms = sessionRooms.Where(sr => visibleAccess.VisibleSessionRoomIds.Contains(sr.Id)).ToList();
        }

        var physicalRoomIds = sessionRooms.Select(sr => sr.ExamRoomId).Distinct().ToList();
        var physicalRoomsMap = physicalRoomIds.Count == 0
            ? new Dictionary<Guid, ExamRoom>()
            : await examinationDb.ExamRooms.AsNoTracking().IgnoreQueryFilters().Where(r => physicalRoomIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, cancellationToken);

        var srIds = sessionRooms.Select(sr => sr.Id).ToList();
        var activeInvigilators = srIds.Count == 0
            ? []
            : await examinationDb.InvigilatorAssignments
                .AsNoTracking()
                .Where(ia => srIds.Contains(ia.SessionRoomId) && ia.IsActive)
                .OrderBy(ia => ia.SlotNumber)
                .ToListAsync(cancellationToken);
        var invigByRoom = activeInvigilators.ToLookup(ia => ia.SessionRoomId);

        var activeOralLecturers = srIds.Count == 0
            ? []
            : await examinationDb.RequiredLecturerAssignments
                .AsNoTracking()
                .Where(rl => srIds.Contains(rl.SessionRoomId) && rl.IsActive)
                .ToListAsync(cancellationToken);
        var oralByRoom = activeOralLecturers.ToLookup(rl => rl.SessionRoomId);

        var candidates = seIds.Count == 0
            ? []
            : await examinationDb.ExamCandidates
                .AsNoTracking()
                .Where(c => seIds.Contains(c.SubjectExamId))
                .OrderBy(c => c.CandidateOrderNumber)
                .ToListAsync(cancellationToken);

        if (visibleAccess.RestrictToSpecificSessionRooms)
        {
            var allowedRoomSet = visibleAccess.VisibleSessionRoomIds;
            candidates = candidates
                .Where(c => (c.SessionRoomId.HasValue && allowedRoomSet.Contains(c.SessionRoomId.Value))
                            || (c.PreviousSessionRoomId.HasValue && allowedRoomSet.Contains(c.PreviousSessionRoomId.Value)))
                .ToList();
        }

        var roomsBySubjectExam = sessionRooms.ToLookup(sr => sr.SubjectExamId);
        var sessionRoomsMap = sessionRooms.ToDictionary(sr => sr.Id);
        var candidatesBySubjectExam = candidates.ToLookup(c => c.SubjectExamId);

        int requiredInvigPerRoom = await LoadRequiredInvigilatorsPerRoomAsync(cancellationToken);
        var publishIssues = new List<string>();
        var subjectExamDtos = new List<SubjectExamDetailDto>(subjectExams.Count);

        foreach (var se in subjectExams)
        {
            offeringsMap.TryGetValue(se.CourseOfferingId, out var off);
            subjectsMap.TryGetValue(se.SubjectId, out var sub);
            facultiesMap.TryGetValue(se.FacultyId, out var fac);
            classesMap.TryGetValue(se.ClassId, out var cls);
            sessionBySubjectExam.TryGetValue(se.Id, out var session);

            var seRooms = roomsBySubjectExam[se.Id].ToList();
            var seCandidates = candidatesBySubjectExam[se.Id].ToList();
            var activeSeCandidates = seCandidates.Where(c => c.EligibilityStatus == ExamCandidateStatus.EligibleActive).ToList();

            var roomDtos = new List<SessionRoomDetailDto>(seRooms.Count);
            foreach (var sr in seRooms)
            {
                physicalRoomsMap.TryGetValue(sr.ExamRoomId, out var physRoom);
                var roomInvigs = invigByRoom[sr.Id].ToList();
                var inv1 = roomInvigs.FirstOrDefault(x => x.SlotNumber == 1);
                var inv2 = roomInvigs.FirstOrDefault(x => x.SlotNumber == 2);
                var roomOrals = oralByRoom[sr.Id]
                    .Select(o => new OralLecturerAssignedDto(o.LecturerId, o.StaffId, o.SnapshotStaffCode, o.SnapshotLecturerFullName))
                    .ToList();

                var activeInRoom = activeSeCandidates.Where(c => c.SessionRoomId == sr.Id).OrderBy(c => c.CandidateOrderNumber).ToList();
                bool invigOk = roomInvigs.Count == requiredInvigPerRoom && inv1 is not null && inv2 is not null && inv1.StaffId != inv2.StaffId;
                bool oralOk = !se.RequiresFacultyLecturerPresence || roomOrals.Count >= 1;

                roomDtos.Add(new SessionRoomDetailDto(
                    Id: sr.Id,
                    ExamRoomId: sr.ExamRoomId,
                    RoomOrderNumber: sr.RoomOrderNumber,
                    RoomCode: sr.SnapshotRoomCode,
                    RoomName: sr.SnapshotRoomName,
                    BuildingOrLocation: physRoom?.BuildingOrLocation ?? "—",
                    RoomCapacity: sr.RoomCapacitySnapshot,
                    AssignedCandidateCount: sr.AssignedCandidateCount,
                    ClassId: sr.ClassId,
                    ClassCode: cls?.Code ?? "—",
                    FirstSbd: activeInRoom.FirstOrDefault()?.CandidateNumberSbd,
                    LastSbd: activeInRoom.LastOrDefault()?.CandidateNumberSbd,
                    Invigilator1StaffId: inv1?.StaffId,
                    Invigilator1Display: inv1 is null ? null : $"{inv1.SnapshotStaffCode} – {inv1.SnapshotStaffFullName}",
                    Invigilator2StaffId: inv2?.StaffId,
                    Invigilator2Display: inv2 is null ? null : $"{inv2.SnapshotStaffCode} – {inv2.SnapshotStaffFullName}",
                    RequiredOralLecturers: roomOrals,
                    IsStaffingComplete: invigOk && oralOk));
            }

            var candidateDtos = seCandidates.Select(c => new ExamCandidateItemDto(
                Id: c.Id,
                StudentId: c.StudentId,
                StudentCode: c.SnapshotStudentCode,
                StudentFullName: c.SnapshotStudentFullName,
                ClassCode: c.SnapshotClassCode,
                RosterOrderNumber: c.RosterOrderNumber,
                CandidateOrderNumber: c.CandidateOrderNumber,
                CandidateNumberSbd: c.CandidateNumberSbd,
                ComponentGradeBp: c.SnapshotComponentGradeBp,
                SessionRoomId: c.SessionRoomId,
                AssignedRoomCode: c.SessionRoomId.HasValue && sessionRoomsMap.TryGetValue(c.SessionRoomId.Value, out var r)
                    ? r.SnapshotRoomCode
                    : (!se.RequiresPhysicalRoom && c.EligibilityStatus == ExamCandidateStatus.EligibleActive ? "Nộp tiểu luận (không dùng phòng)" : null),
                PreviousRoomCode: c.PreviousSessionRoomCode,
                EligibilityStatus: c.EligibilityStatus,
                RemovedAt: c.RemovedAt,
                RemovalReason: c.RemovalReason,
                RemovalDetectionSource: c.RemovalDetectionSource)).ToList();

            string subLabel = $"{sub?.Code ?? "—"} (Lớp {cls?.Code ?? "—"})";
            var seMissingReasons = new List<string>();
            if (activeSeCandidates.Count == 0)
            {
                seMissingReasons.Add("chưa có thí sinh đủ điều kiện đang hiệu lực");
            }
            if (session is null)
            {
                seMissingReasons.Add("chưa ấn định ngày giờ ca thi");
            }
            else if (se.RequiresPhysicalRoom)
            {
                if (roomDtos.Count == 0 || activeSeCandidates.Any(c => !c.SessionRoomId.HasValue))
                {
                    seMissingReasons.Add("chưa phân phòng thi cho toàn bộ thí sinh");
                }
                else
                {
                    var understaffedRooms = roomDtos.Where(r => !r.IsStaffingComplete).Select(r => r.RoomCode).ToList();
                    if (understaffedRooms.Count > 0)
                    {
                        seMissingReasons.Add(se.RequiresFacultyLecturerPresence
                            ? $"phòng {string.Join(", ", understaffedRooms)} chưa phân công đủ 2 cán bộ coi thi và ít nhất 1 giảng viên Khoa dự vấn đáp"
                            : $"phòng {string.Join(", ", understaffedRooms)} chưa phân công đủ 2 cán bộ coi thi");
                    }
                }
            }

            IReadOnlyList<string> timetableWarnings = [];
            if (session is not null)
            {
                var roomNormalizedKeys = seRooms
                    .Select(sr => physicalRoomsMap.TryGetValue(sr.ExamRoomId, out var pr) ? pr.NormalizedLocationKey : ExamRoom.NormalizeRoomKey(sr.SnapshotRoomCode))
                    .Where(k => !string.IsNullOrEmpty(k))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var oralLecIds = seRooms.SelectMany(sr => oralByRoom[sr.Id]).Select(x => x.LecturerId).Distinct().ToList();
                timetableWarnings = await BuildTimetableAdvisoryWarningsAsync(
                    se.ClassId,
                    cls?.Code ?? "—",
                    session.SessionDate,
                    roomNormalizedKeys,
                    oralLecIds,
                    cancellationToken);
            }

            bool isReady = seMissingReasons.Count == 0;
            string readinessMsg = isReady
                ? "Đã đủ ca thi, phòng thi, SBD và nhân sự coi thi"
                : $"Chưa sẵn sàng: {string.Join("; ", seMissingReasons)}";

            if (!isReady)
            {
                publishIssues.Add($"Môn {subLabel}: {string.Join("; ", seMissingReasons)}.");
            }

            subjectExamDtos.Add(new SubjectExamDetailDto(
                Id: se.Id,
                ExamId: se.ExamId,
                CourseOfferingId: se.CourseOfferingId,
                CourseOfferingCode: off?.Code ?? "—",
                SubjectId: se.SubjectId,
                SubjectCode: sub?.Code ?? "—",
                SubjectName: sub?.Name ?? "—",
                FacultyId: se.FacultyId,
                FacultyCode: fac?.Code ?? "—",
                FacultyName: fac?.Name ?? "—",
                ClassId: se.ClassId,
                ClassCode: cls?.Code ?? "—",
                ClassName: cls?.Name ?? "—",
                ClassType: cls?.Type ?? ClassType.Platoon,
                ExamFormat: se.ExamFormat,
                DurationMinutes: se.DurationMinutes,
                RequiresPhysicalRoom: se.RequiresPhysicalRoom,
                RequiresFacultyLecturerPresence: se.RequiresFacultyLecturerPresence,
                SourceApprovalSnapshotId: se.SourceApprovalSnapshotId,
                SourceApprovalVersionNumber: se.SourceApprovalVersionNumber,
                SourceApprovalDocumentCode: se.SourceApprovalDocumentCode,
                ActiveCandidateCount: activeSeCandidates.Count,
                RemovedCandidateCount: seCandidates.Count - activeSeCandidates.Count,
                Notes: se.Notes,
                SessionId: session?.Id,
                SessionDate: session?.SessionDate,
                StartTime: session?.StartTime,
                EndTime: session?.EndTime,
                SessionNotes: session?.Notes,
                Rooms: roomDtos,
                Candidates: candidateDtos,
                TimetableAdvisoryWarnings: timetableWarnings,
                IsReadyForPublish: isReady,
                ReadinessMessage: readinessMsg));
        }

        if (subjectExams.Count == 0)
        {
            publishIssues.Add("Kỳ thi chưa có môn học phần nào được đưa vào tổ chức thi.");
        }

        var histories = await examinationDb.ExamScheduleChangeHistories
            .AsNoTracking()
            .Where(h => h.ExamId == exam.Id)
            .OrderByDescending(h => h.ChangedAt)
            .Take(150)
            .ToListAsync(cancellationToken);

        var subjectExamById = subjectExamDtos.ToDictionary(x => x.Id);
        var candidateCodeByStudentId = candidates
            .GroupBy(c => c.StudentId)
            .ToDictionary(g => g.Key, g => g.First().SnapshotStudentCode);

        var historyDtos = histories
            .Where(h => visibleAccess.CanSeeAllInExam || !h.SubjectExamId.HasValue || subjectExamById.ContainsKey(h.SubjectExamId.Value))
            .Select(h =>
            {
                SubjectExamDetailDto? seDto = h.SubjectExamId.HasValue && subjectExamById.TryGetValue(h.SubjectExamId.Value, out var found) ? found : null;
                string? stuCode = h.StudentId.HasValue && candidateCodeByStudentId.TryGetValue(h.StudentId.Value, out var sc) ? sc : null;

                return new ExamScheduleHistoryItemDto(
                    Id: h.Id,
                    ChangeType: h.ChangeType,
                    SubjectDisplay: seDto is null ? null : $"{seDto.SubjectCode} – {seDto.SubjectName}",
                    ClassCode: seDto?.ClassCode,
                    StudentCode: stuCode,
                    Reason: h.Reason,
                    BeforeSnapshotJson: h.BeforeSnapshotJson,
                    AfterSnapshotJson: h.AfterSnapshotJson,
                    ActorFullName: h.ActorFullName,
                    ChangedAt: h.ChangedAt);
            })
            .ToList();

        bool canManage = currentUser.HasPermission(PermissionCatalog.Examination.ManageExams)
                         && !exam.IsCancelled
                         && exam.Status is not ExamStatus.Completed and not ExamStatus.Locked;

        bool canPublish = canManage
                          && exam.Status == ExamStatus.Draft
                          && publishIssues.Count == 0;

        return new ExamDetailDto(
            Id: exam.Id,
            Code: exam.Code,
            Name: exam.Name,
            AcademicYearId: semInfo?.YearId ?? exam.AcademicYearId,
            AcademicYearCode: semInfo?.YearCode ?? "—",
            AcademicYearName: semInfo?.YearName ?? "—",
            SemesterId: exam.SemesterId,
            SemesterCode: semInfo?.SemesterCode ?? "—",
            SemesterName: semInfo?.SemesterName ?? "—",
            ExamType: exam.ExamType,
            Status: exam.Status,
            IsCancelled: exam.IsCancelled,
            CancellationReason: exam.CancellationReason,
            StartDate: exam.StartDate,
            EndDate: exam.EndDate,
            Description: exam.Description,
            PublishedAt: exam.PublishedAt,
            PublishedByFullName: exam.PublishedByFullName,
            StartedInProgressAt: exam.StartedInProgressAt,
            CanCurrentUserManage: canManage,
            CanCurrentUserPublish: canPublish,
            PublishBlockingIssues: publishIssues,
            SubjectExams: subjectExamDtos,
            ChangeHistories: historyDtos);
    }

    public async Task<ExamScheduleCheckResultDto> CheckSessionScheduleAsync(
        CheckExamSessionScheduleQuery query,
        CancellationToken cancellationToken = default)
    {
        var subjectExam = await examinationDb.SubjectExams
            .AsNoTracking()
            .FirstOrDefaultAsync(se => se.Id == query.SubjectExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Môn thi.");

        var activeCandidateStudentIds = await examinationDb.ExamCandidates
            .AsNoTracking()
            .Where(c => c.SubjectExamId == subjectExam.Id && c.EligibilityStatus == ExamCandidateStatus.EligibleActive)
            .Select(c => c.StudentId)
            .ToListAsync(cancellationToken);

        var selectedRoomIds = (query.SelectedExamRoomIds ?? []).Distinct().ToList();
        var rooms = selectedRoomIds.Count == 0
            ? []
            : await examinationDb.ExamRooms.AsNoTracking().Where(r => selectedRoomIds.Contains(r.Id)).ToListAsync(cancellationToken);

        var blocking = await DetectSessionAndRoomConflictsAsync(
            excludeSubjectExamId: subjectExam.Id,
            sessionDate: query.SessionDate,
            startTime: query.StartTime,
            endTime: query.EndTime,
            requestedExamRoomIds: selectedRoomIds,
            activeCandidateStudentIds: activeCandidateStudentIds,
            requestedStaffDutyIds: [],
            cancellationToken: cancellationToken);

        var cls = await personnelDb.Classes.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == subjectExam.ClassId, cancellationToken);
        var roomKeys = rooms.Select(r => r.NormalizedLocationKey).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var advisories = await BuildTimetableAdvisoryWarningsAsync(
            subjectExam.ClassId,
            cls?.Code ?? "—",
            query.SessionDate,
            roomKeys,
            oralLecturerIds: [],
            cancellationToken);

        return new ExamScheduleCheckResultDto(blocking, advisories);
    }

    public async Task<IReadOnlyList<StudentSelfExamScheduleItemDto>> GetMyStudentExamScheduleAsync(
        Guid? semesterIdFilter,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var selfStudentId = await ResolveCurrentStudentIdAsync(actorId, scope, cancellationToken);

        if (!selfStudentId.HasValue)
        {
            return [];
        }

        // Students ONLY see officially published / in-progress / completed / locked non-cancelled exams (FR-EX-001, Section 5.12)
        var rowsQuery =
            from c in examinationDb.ExamCandidates.AsNoTracking()
            join se in examinationDb.SubjectExams.AsNoTracking() on c.SubjectExamId equals se.Id
            join ex in examinationDb.Exams.AsNoTracking() on se.ExamId equals ex.Id
            where c.StudentId == selfStudentId.Value
                  && !ex.IsCancelled
                  && ex.Status != ExamStatus.Draft
            select new
            {
                Exam = ex,
                SubjectExam = se,
                Candidate = c
            };

        if (semesterIdFilter.HasValue)
        {
            var semId = semesterIdFilter.Value;
            rowsQuery = rowsQuery.Where(x => x.Exam.SemesterId == semId);
        }

        var rows = await rowsQuery.ToListAsync(cancellationToken);
        if (rows.Count == 0)
        {
            return [];
        }

        var seIds = rows.Select(x => x.SubjectExam.Id).Distinct().ToList();
        var semIds = rows.Select(x => x.Exam.SemesterId).Distinct().ToList();
        var offeringIds = rows.Select(x => x.SubjectExam.CourseOfferingId).Distinct().ToList();
        var subjectIds = rows.Select(x => x.SubjectExam.SubjectId).Distinct().ToList();
        var srIds = rows.Where(x => x.Candidate.SessionRoomId.HasValue).Select(x => x.Candidate.SessionRoomId!.Value).Distinct().ToList();

        var semestersMap = await academicDb.Semesters.AsNoTracking().IgnoreQueryFilters().Where(s => semIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken);
        var offeringsMap = await academicDb.CourseOfferings.AsNoTracking().IgnoreQueryFilters().Where(o => offeringIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, cancellationToken);
        var subjectsMap = await academicDb.Subjects.AsNoTracking().IgnoreQueryFilters().Where(s => subjectIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken);
        var sessionsMap = await examinationDb.ExamSessions.AsNoTracking().Where(s => seIds.Contains(s.SubjectExamId)).ToDictionaryAsync(s => s.SubjectExamId, cancellationToken);

        var sessionRoomsMap = srIds.Count == 0
            ? new Dictionary<Guid, SessionRoom>()
            : await examinationDb.SessionRooms.AsNoTracking().Where(sr => srIds.Contains(sr.Id)).ToDictionaryAsync(sr => sr.Id, cancellationToken);

        var examRoomIds = sessionRoomsMap.Values.Select(sr => sr.ExamRoomId).Distinct().ToList();
        var examRoomsMap = examRoomIds.Count == 0
            ? new Dictionary<Guid, ExamRoom>()
            : await examinationDb.ExamRooms.AsNoTracking().IgnoreQueryFilters().Where(r => examRoomIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, cancellationToken);

        return rows
            .OrderBy(x => sessionsMap.TryGetValue(x.SubjectExam.Id, out var ses) ? ses.SessionDate : x.Exam.StartDate)
            .ThenBy(x => sessionsMap.TryGetValue(x.SubjectExam.Id, out var ses) ? ses.StartTime : TimeOnly.MinValue)
            .Select(x =>
            {
                semestersMap.TryGetValue(x.Exam.SemesterId, out var sem);
                offeringsMap.TryGetValue(x.SubjectExam.CourseOfferingId, out var off);
                subjectsMap.TryGetValue(x.SubjectExam.SubjectId, out var sub);
                sessionsMap.TryGetValue(x.SubjectExam.Id, out var ses);

                string roomDisplay;
                string? location = null;
                if (x.Candidate.EligibilityStatus == ExamCandidateStatus.RemovedIneligible)
                {
                    roomDisplay = string.IsNullOrWhiteSpace(x.Candidate.PreviousSessionRoomCode)
                        ? "Đã rút khỏi danh sách thi"
                        : $"Đã rút khỏi phòng {x.Candidate.PreviousSessionRoomCode}";
                }
                else if (!x.SubjectExam.RequiresPhysicalRoom)
                {
                    roomDisplay = "Nộp tiểu luận (Không dùng phòng thi)";
                }
                else if (x.Candidate.SessionRoomId.HasValue && sessionRoomsMap.TryGetValue(x.Candidate.SessionRoomId.Value, out var sr))
                {
                    examRoomsMap.TryGetValue(sr.ExamRoomId, out var phys);
                    roomDisplay = $"{sr.SnapshotRoomCode} – {sr.SnapshotRoomName}";
                    location = phys?.BuildingOrLocation;
                }
                else
                {
                    roomDisplay = "Đang cập nhật phòng";
                }

                return new StudentSelfExamScheduleItemDto(
                    ExamId: x.Exam.Id,
                    ExamCode: x.Exam.Code,
                    ExamName: x.Exam.Name,
                    ExamType: x.Exam.ExamType,
                    ExamStatus: x.Exam.Status,
                    SemesterCode: sem?.Code ?? "—",
                    SemesterName: sem?.Name ?? "—",
                    CourseOfferingCode: off?.Code ?? "—",
                    SubjectCode: sub?.Code ?? "—",
                    SubjectName: sub?.Name ?? "—",
                    ExamFormat: x.SubjectExam.ExamFormat,
                    DurationMinutes: x.SubjectExam.DurationMinutes,
                    SessionDate: ses?.SessionDate,
                    StartTime: ses?.StartTime,
                    EndTime: ses?.EndTime,
                    RoomDisplay: roomDisplay,
                    BuildingOrLocation: location,
                    CandidateNumberSbd: x.Candidate.CandidateNumberSbd,
                    EligibilityStatus: x.Candidate.EligibilityStatus,
                    RemovalReason: x.Candidate.RemovalReason);
            })
            .ToList();
    }

    public async Task<IReadOnlyList<StaffAssignedExamDutyItemDto>> GetMyAssignedExamDutiesAsync(
        Guid? semesterIdFilter,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var staffId = await ResolveCurrentStaffIdAsync(actorId, scope, cancellationToken);

        if (!staffId.HasValue && scope.InvigilatorSessionRoomIds.Count == 0)
        {
            return [];
        }

        var invigDuties = staffId.HasValue
            ? await examinationDb.InvigilatorAssignments
                .AsNoTracking()
                .Where(ia => ia.StaffId == staffId.Value && ia.IsActive)
                .Select(ia => new { ia.SessionRoomId, RoleLabel = $"Cán bộ coi thi số {ia.SlotNumber}" })
                .ToListAsync(cancellationToken)
            : [];

        var oralDuties = staffId.HasValue
            ? await examinationDb.RequiredLecturerAssignments
                .AsNoTracking()
                .Where(rl => rl.StaffId == staffId.Value && rl.IsActive)
                .Select(rl => new { rl.SessionRoomId, RoleLabel = "Giảng viên chuyên môn dự thi vấn đáp" })
                .ToListAsync(cancellationToken)
            : [];

        var dutyByRoom = new Dictionary<Guid, string>();
        foreach (var d in invigDuties)
        {
            dutyByRoom[d.SessionRoomId] = d.RoleLabel;
        }
        foreach (var o in oralDuties)
        {
            dutyByRoom[o.SessionRoomId] = dutyByRoom.TryGetValue(o.SessionRoomId, out var prev)
                ? $"{prev} + {o.RoleLabel}"
                : o.RoleLabel;
        }
        foreach (var scopedRoomId in scope.InvigilatorSessionRoomIds)
        {
            dutyByRoom.TryAdd(scopedRoomId, "Cán bộ coi thi theo phạm vi phân quyền");
        }

        if (dutyByRoom.Count == 0)
        {
            return [];
        }

        var roomIds = dutyByRoom.Keys.ToList();
        var rowsQuery =
            from sr in examinationDb.SessionRooms.AsNoTracking()
            join ses in examinationDb.ExamSessions.AsNoTracking() on sr.ExamSessionId equals ses.Id
            join se in examinationDb.SubjectExams.AsNoTracking() on sr.SubjectExamId equals se.Id
            join ex in examinationDb.Exams.AsNoTracking() on sr.ExamId equals ex.Id
            join er in examinationDb.ExamRooms.AsNoTracking().IgnoreQueryFilters() on sr.ExamRoomId equals er.Id
            where roomIds.Contains(sr.Id)
                  && !ex.IsCancelled
                  && ex.Status != ExamStatus.Draft
            select new
            {
                Exam = ex,
                SubjectExam = se,
                Session = ses,
                SessionRoom = sr,
                ExamRoom = er
            };

        if (semesterIdFilter.HasValue)
        {
            var semId = semesterIdFilter.Value;
            rowsQuery = rowsQuery.Where(x => x.Exam.SemesterId == semId);
        }

        var rows = await rowsQuery
            .OrderBy(x => x.Session.SessionDate)
            .ThenBy(x => x.Session.StartTime)
            .ThenBy(x => x.SessionRoom.SnapshotRoomCode)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return [];
        }

        var subjectIds = rows.Select(x => x.SubjectExam.SubjectId).Distinct().ToList();
        var classIds = rows.Select(x => x.SubjectExam.ClassId).Distinct().ToList();

        var subjectsMap = await academicDb.Subjects.AsNoTracking().IgnoreQueryFilters().Where(s => subjectIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken);
        var classesMap = await personnelDb.Classes.AsNoTracking().IgnoreQueryFilters().Where(c => classIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);

        return rows.Select(x =>
        {
            subjectsMap.TryGetValue(x.SubjectExam.SubjectId, out var sub);
            classesMap.TryGetValue(x.SubjectExam.ClassId, out var cls);

            return new StaffAssignedExamDutyItemDto(
                ExamId: x.Exam.Id,
                ExamCode: x.Exam.Code,
                ExamName: x.Exam.Name,
                ExamStatus: x.Exam.Status,
                SubjectExamId: x.SubjectExam.Id,
                SubjectCode: sub?.Code ?? "—",
                SubjectName: sub?.Name ?? "—",
                ExamFormat: x.SubjectExam.ExamFormat,
                ClassCode: cls?.Code ?? "—",
                SessionDate: x.Session.SessionDate,
                StartTime: x.Session.StartTime,
                EndTime: x.Session.EndTime,
                SessionRoomId: x.SessionRoom.Id,
                RoomCode: x.SessionRoom.SnapshotRoomCode,
                RoomName: x.SessionRoom.SnapshotRoomName,
                BuildingOrLocation: x.ExamRoom.BuildingOrLocation,
                AssignedCandidateCount: x.SessionRoom.AssignedCandidateCount,
                DutyRoleLabel: dutyByRoom[x.SessionRoom.Id]);
        }).ToList();
    }

    public async Task<ExportedExamFileDto> ExportExamScheduleOrRoomRosterAsync(
        ExportExamScheduleOrRoomRosterQuery query,
        CancellationToken cancellationToken = default)
    {
        var detail = await GetExamDetailAsync(query.ExamId, cancellationToken);

        var filteredSubjects = query.SubjectExamId.HasValue
            ? detail.SubjectExams.Where(s => s.Id == query.SubjectExamId.Value).ToList()
            : detail.SubjectExams.ToList();

        if (filteredSubjects.Count == 0)
        {
            throw new NotFoundAppException("Không tìm thấy dữ liệu môn thi / phòng thi trong phạm vi được phép kết xuất.");
        }

        var sections = new List<ExamExportRoomSheetModel>();
        foreach (var se in filteredSubjects)
        {
            if (se.RequiresPhysicalRoom && se.Rooms.Count > 0)
            {
                var targetRooms = query.SessionRoomId.HasValue
                    ? se.Rooms.Where(r => r.Id == query.SessionRoomId.Value).ToList()
                    : se.Rooms.ToList();

                foreach (var room in targetRooms)
                {
                    var roomCandidates = se.Candidates
                        .Where(c => c.SessionRoomId == room.Id
                                    || (c.EligibilityStatus == ExamCandidateStatus.RemovedIneligible && c.PreviousRoomCode == room.RoomCode))
                        .OrderBy(c => c.CandidateOrderNumber)
                        .Select((c, idx) => new ExamExportCandidateRowModel(
                            OrderIndex: idx + 1,
                            CandidateNumberSbd: c.CandidateNumberSbd,
                            StudentCode: c.StudentCode,
                            StudentFullName: c.StudentFullName,
                            ClassCode: c.ClassCode,
                            ComponentGradeBp: c.ComponentGradeBp,
                            EligibilityStatus: c.EligibilityStatus,
                            NoteOrRemovalReason: c.RemovalReason))
                        .ToList();

                    string invigSummary = string.Join(" | ", new[] { room.Invigilator1Display, room.Invigilator2Display }.Where(s => !string.IsNullOrWhiteSpace(s)));
                    if (string.IsNullOrWhiteSpace(invigSummary))
                    {
                        invigSummary = "Chưa phân công đủ";
                    }

                    string? oralSummary = room.RequiredOralLecturers.Count > 0
                        ? string.Join(", ", room.RequiredOralLecturers.Select(o => $"{o.StaffCode} – {o.FullName}"))
                        : null;

                    sections.Add(new ExamExportRoomSheetModel(
                        SubjectCode: se.SubjectCode,
                        SubjectName: se.SubjectName,
                        CourseOfferingCode: se.CourseOfferingCode,
                        FacultyName: se.FacultyName,
                        ClassCode: se.ClassCode,
                        ClassName: se.ClassName,
                        ExamFormat: se.ExamFormat,
                        DurationMinutes: se.DurationMinutes,
                        SessionDate: se.SessionDate,
                        StartTime: se.StartTime,
                        EndTime: se.EndTime,
                        RoomCodeOrEssayLabel: room.RoomCode,
                        RoomNameAndLocation: $"{room.RoomName} ({room.BuildingOrLocation})",
                        RoomCapacity: room.RoomCapacity,
                        InvigilatorsSummary: invigSummary,
                        RequiredOralLecturersSummary: oralSummary,
                        Candidates: roomCandidates));
                }
            }
            else if (!query.SessionRoomId.HasValue)
            {
                var allCandidates = se.Candidates
                    .OrderBy(c => c.CandidateOrderNumber)
                    .Select((c, idx) => new ExamExportCandidateRowModel(
                        OrderIndex: idx + 1,
                        CandidateNumberSbd: c.CandidateNumberSbd,
                        StudentCode: c.StudentCode,
                        StudentFullName: c.StudentFullName,
                        ClassCode: c.ClassCode,
                        ComponentGradeBp: c.ComponentGradeBp,
                        EligibilityStatus: c.EligibilityStatus,
                        NoteOrRemovalReason: c.RemovalReason))
                    .ToList();

                sections.Add(new ExamExportRoomSheetModel(
                    SubjectCode: se.SubjectCode,
                    SubjectName: se.SubjectName,
                    CourseOfferingCode: se.CourseOfferingCode,
                    FacultyName: se.FacultyName,
                    ClassCode: se.ClassCode,
                    ClassName: se.ClassName,
                    ExamFormat: se.ExamFormat,
                    DurationMinutes: se.DurationMinutes,
                    SessionDate: se.SessionDate,
                    StartTime: se.StartTime,
                    EndTime: se.EndTime,
                    RoomCodeOrEssayLabel: se.RequiresPhysicalRoom ? "Chưa phân phòng" : "Nộp tiểu luận (Không phòng)",
                    RoomNameAndLocation: "—",
                    RoomCapacity: null,
                    InvigilatorsSummary: "Không áp dụng",
                    RequiredOralLecturersSummary: null,
                    Candidates: allCandidates));
            }
        }

        if (sections.Count == 0)
        {
            throw new NotFoundAppException("Không tìm thấy phòng thi được chọn trong phạm vi được phép xuất.");
        }

        var exportDoc = new ExamExportDocumentModel(
            InstitutionName: DefaultInstitutionName,
            ExamCode: detail.Code,
            ExamName: detail.Name,
            ExamType: detail.ExamType,
            ExamStatus: detail.Status,
            AcademicYearName: detail.AcademicYearName,
            SemesterName: detail.SemesterName,
            StartDate: detail.StartDate,
            EndDate: detail.EndDate,
            Sections: sections);

        var now = clock.BusinessNow;
        var exportedBy = currentUser.FullName ?? currentUser.UserName ?? "system";
        var stamp = now.ToString("yyyyMMdd_HHmm");

        byte[] bytes;
        string fileName;
        string contentType;

        if (query.Format == ExamExportFormat.ExcelXlsx)
        {
            bytes = ExaminationReportExporter.BuildExcelWorkbook(exportDoc, now, exportedBy);
            fileName = $"LichThi_{detail.Code}_{stamp}.xlsx";
            contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        }
        else
        {
            bytes = ExaminationReportExporter.BuildPdfDocument(exportDoc, now, exportedBy);
            fileName = $"LichThi_{detail.Code}_{stamp}.pdf";
            contentType = "application/pdf";
        }

        await auditService.RecordAsync(
            "EXAM_SCHEDULE_REPORT_EXPORTED",
            "Exam",
            detail.Id.ToString(),
            afterState: new
            {
                detail.Code,
                query.SubjectExamId,
                query.SessionRoomId,
                Format = query.Format.ToString(),
                SectionsCount = sections.Count
            },
            reason: $"Kết xuất lịch thi / danh sách phòng thi ({query.Format})",
            cancellationToken: cancellationToken);

        return new ExportedExamFileDto(fileName, contentType, bytes);
    }

    // =========================================================================
    // 3. MUTATING COMMANDS: ROOMS, EXAMS, SUBJECT EXAMS & SEQUENTIAL ALLOCATION
    // =========================================================================

    public async Task<Guid> CreateExamRoomAsync(
        CreateExamRoomCommand command,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = command.Code.Trim().ToUpperInvariant();
        bool duplicate = await examinationDb.ExamRooms.AnyAsync(r => r.Code == cleanCode, cancellationToken);
        Guard.Ensure(!duplicate, "EXAM_ROOM_CODE_DUPLICATE", $"Mã phòng thi '{cleanCode}' đã tồn tại trong danh mục (FR-EX-007).");

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "qldt";

        var room = ExamRoom.Create(
            cleanCode,
            command.Name,
            command.BuildingOrLocation,
            command.Capacity,
            command.Notes,
            now,
            actor);

        examinationDb.ExamRooms.Add(room);
        await examinationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "EXAM_ROOM_CREATED",
            "ExamRoom",
            room.Id.ToString(),
            afterState: new { room.Code, room.Name, room.BuildingOrLocation, room.Capacity },
            reason: "Tạo phòng thi mới trong danh mục cố định",
            cancellationToken: cancellationToken);

        return room.Id;
    }

    public async Task UpdateExamRoomAsync(
        UpdateExamRoomCommand command,
        CancellationToken cancellationToken = default)
    {
        var room = await examinationDb.ExamRooms
            .FirstOrDefaultAsync(r => r.Id == command.ExamRoomId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy phòng thi.");

        // Ensure shrinking capacity never violates already-allocated active sessions!
        int maxAllocatedInRoom = await (
            from sr in examinationDb.SessionRooms.AsNoTracking()
            join ex in examinationDb.Exams.AsNoTracking() on sr.ExamId equals ex.Id
            where sr.ExamRoomId == room.Id && !ex.IsCancelled && ex.Status != ExamStatus.Completed && ex.Status != ExamStatus.Locked
            select (int?)sr.AssignedCandidateCount)
            .MaxAsync(cancellationToken) ?? 0;

        Guard.Ensure(
            command.Capacity >= maxAllocatedInRoom,
            "EXAM_ROOM_CAPACITY_BELOW_EXISTING_ALLOCATION",
            $"Không thể giảm sức chứa phòng '{room.Code}' xuống {command.Capacity} chỗ vì phòng đang có ca thi xếp {maxAllocatedInRoom} thí sinh (FR-EX-008).");

        var before = new { room.Name, room.BuildingOrLocation, room.Capacity, room.IsActive, room.Notes };
        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "qldt";

        room.Update(command.Name, command.BuildingOrLocation, command.Capacity, command.IsActive, command.Notes, now, actor);
        await examinationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "EXAM_ROOM_UPDATED",
            "ExamRoom",
            room.Id.ToString(),
            beforeState: before,
            afterState: new { room.Name, room.BuildingOrLocation, room.Capacity, room.IsActive, room.Notes },
            reason: "Cập nhật thông tin / trạng thái phòng thi",
            cancellationToken: cancellationToken);
    }

    public async Task<Guid> CreateExamAsync(
        CreateExamCommand command,
        CancellationToken cancellationToken = default)
    {
        var cleanCode = command.Code.Trim().ToUpperInvariant();
        bool duplicate = await examinationDb.Exams.AnyAsync(e => e.Code == cleanCode, cancellationToken);
        Guard.Ensure(!duplicate, "EXAM_CODE_DUPLICATE", $"Mã kỳ thi '{cleanCode}' đã tồn tại.");

        var semester = await academicDb.Semesters
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.SemesterId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học kỳ được chọn.");

        var now = clock.BusinessNow;
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;

        var exam = Exam.Create(
            cleanCode,
            command.Name,
            semester.AcademicYearId,
            semester.Id,
            command.ExamType,
            command.StartDate,
            command.EndDate,
            command.Description,
            now,
            actorUserName);

        examinationDb.Exams.Add(exam);
        examinationDb.ExamScheduleChangeHistories.Add(ExamScheduleChangeHistory.Record(
            examId: exam.Id,
            subjectExamId: null,
            examSessionId: null,
            sessionRoomId: null,
            studentId: null,
            changeType: ExamScheduleChangeType.ExamCreated,
            beforeSnapshotJson: null,
            afterSnapshotJson: JsonSerializer.Serialize(new { exam.Code, exam.Name, ExamType = exam.ExamType.ToString(), exam.StartDate, exam.EndDate }, SnapshotJsonOptions),
            reason: $"Khởi tạo kỳ thi {exam.Code} ({exam.ExamType.ToVietnamese()})",
            actorUserId: currentUser.UserId,
            actorUserName: actorUserName,
            actorFullName: actorFullName,
            changedAt: now));

        await examinationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "EXAM_CREATED",
            "Exam",
            exam.Id.ToString(),
            afterState: new { exam.Code, exam.Name, ExamType = exam.ExamType.ToString(), exam.StartDate, exam.EndDate },
            reason: command.Description ?? "Khởi tạo đợt thi học phần",
            cancellationToken: cancellationToken);

        return exam.Id;
    }

    public async Task UpdateExamHeaderAsync(
        UpdateExamHeaderCommand command,
        CancellationToken cancellationToken = default)
    {
        var exam = await examinationDb.Exams
            .FirstOrDefaultAsync(e => e.Id == command.ExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Kỳ thi.");

        // Ensure existing sessions still lie inside [StartDate, EndDate]
        var sessionDates = await examinationDb.ExamSessions
            .AsNoTracking()
            .Where(s => s.ExamId == exam.Id)
            .Select(s => s.SessionDate)
            .ToListAsync(cancellationToken);

        foreach (var d in sessionDates)
        {
            Guard.Ensure(
                d >= command.StartDate && d <= command.EndDate,
                "EXAM_DATE_SHRUNK_OUTSIDE_SESSIONS",
                $"Không thể thu hẹp khung ngày kỳ thi vì đang có ca thi được xếp vào ngày {d:dd/MM/yyyy}.");
        }

        var before = new { exam.Name, exam.StartDate, exam.EndDate, exam.Description };
        var now = clock.BusinessNow;
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;
        bool wasPublishedOrInProgress = exam.Status != ExamStatus.Draft;

        exam.UpdateHeader(command.Name, command.StartDate, command.EndDate, command.Description, command.PostPublishReason, now, actorUserName);

        if (wasPublishedOrInProgress)
        {
            examinationDb.ExamScheduleChangeHistories.Add(ExamScheduleChangeHistory.Record(
                exam.Id, null, null, null, null,
                ExamScheduleChangeType.PostPublishScheduleAdjusted,
                JsonSerializer.Serialize(before, SnapshotJsonOptions),
                JsonSerializer.Serialize(new { exam.Name, exam.StartDate, exam.EndDate, exam.Description }, SnapshotJsonOptions),
                command.PostPublishReason!,
                currentUser.UserId, actorUserName, actorFullName, now));
        }

        await examinationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "EXAM_HEADER_UPDATED",
            "Exam",
            exam.Id.ToString(),
            beforeState: before,
            afterState: new { exam.Name, exam.StartDate, exam.EndDate, exam.Description },
            reason: command.PostPublishReason ?? "Cập nhật thông tin chung kỳ thi",
            cancellationToken: cancellationToken);
    }

    public async Task CancelExamAsync(
        CancelExamCommand command,
        CancellationToken cancellationToken = default)
    {
        var exam = await examinationDb.Exams
            .FirstOrDefaultAsync(e => e.Id == command.ExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Kỳ thi.");

        var actorId = RequireActorUserId();
        var now = clock.BusinessNow;
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;
        var beforeStatus = exam.Status;

        exam.Cancel(actorId, command.Reason, now, actorUserName);

        // Revoke active invigilator & oral lecturer assignments for this cancelled exam and revoke their SessionRoom scopes
        var activeInvigs = await examinationDb.InvigilatorAssignments
            .Where(ia => ia.ExamId == exam.Id && ia.IsActive)
            .ToListAsync(cancellationToken);

        var revokedPairs = new List<(Guid StaffId, Guid SessionRoomId)>(activeInvigs.Count);
        foreach (var ia in activeInvigs)
        {
            ia.Revoke(now, actorUserName, $"Hủy kỳ thi {exam.Code}: {command.Reason}");
            revokedPairs.Add((ia.StaffId, ia.SessionRoomId));
        }

        var activeOrals = await examinationDb.RequiredLecturerAssignments
            .Where(rl => rl.ExamId == exam.Id && rl.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var rl in activeOrals)
        {
            rl.Revoke(now, actorUserName);
        }

        examinationDb.ExamScheduleChangeHistories.Add(ExamScheduleChangeHistory.Record(
            exam.Id, null, null, null, null,
            ExamScheduleChangeType.ExamCancelled,
            JsonSerializer.Serialize(new { Status = beforeStatus.ToString(), IsCancelled = false }, SnapshotJsonOptions),
            JsonSerializer.Serialize(new { Status = exam.Status.ToString(), IsCancelled = true }, SnapshotJsonOptions),
            command.Reason,
            actorId, actorUserName, actorFullName, now));

        await examinationDb.SaveChangesAsync(cancellationToken);

        if (revokedPairs.Count > 0)
        {
            await SyncInvigilatorAccountScopesAsync([], revokedPairs, $"Hủy kỳ thi {exam.Code}", now, actorUserName, cancellationToken);
        }

        if (beforeStatus != ExamStatus.Draft)
        {
            notificationDb.OutboxMessages.Add(OutboxMessage.Create(
                "EXAM_CANCELLED",
                JsonSerializer.Serialize(new { ExamId = exam.Id, exam.Code, exam.Name, Reason = command.Reason, CancelledAt = now }),
                now,
                idempotencyKey: $"EXAM_CANCELLED_{exam.Id}",
                correlationId: correlationContext.CorrelationId));
            await notificationDb.SaveChangesAsync(cancellationToken);
        }

        await auditService.RecordAsync(
            "EXAM_CANCELLED",
            "Exam",
            exam.Id.ToString(),
            beforeState: new { Status = beforeStatus.ToString() },
            afterState: new { exam.IsCancelled, exam.CancellationReason },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    public async Task<Guid> AddSubjectExamAsync(
        AddSubjectExamCommand command,
        CancellationToken cancellationToken = default)
    {
        var exam = await examinationDb.Exams
            .FirstOrDefaultAsync(e => e.Id == command.ExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Kỳ thi.");

        exam.EnsureNotCancelledOrLocked();
        Guard.Ensure(
            exam.Status == ExamStatus.Draft,
            "SUBJECT_EXAM_ADD_REQUIRES_DRAFT",
            "Chỉ được thêm môn học phần mới khi kỳ thi đang ở trạng thái Bản nháp.");

        bool alreadyInExam = await examinationDb.SubjectExams
            .AnyAsync(se => se.ExamId == exam.Id && se.CourseOfferingId == command.CourseOfferingId, cancellationToken);

        Guard.Ensure(
            !alreadyInExam,
            "SUBJECT_EXAM_ALREADY_EXISTS_IN_EXAM",
            "Lớp học phần này đã được đưa vào kỳ thi hiện tại. Quy tắc cứng: Một lớp không được chia thành nhiều ca cho cùng môn trong cùng kỳ thi (FR-EX-006, SRS Mục 4 #3).");

        var offering = await academicDb.CourseOfferings
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Lớp học phần.");

        var subject = await academicDb.Subjects
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == offering.SubjectId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Môn học.");

        var schoolClass = await personnelDb.Classes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.Id == offering.ClassId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Lớp của học phần.");

        // Build candidate seed inputs strictly from Homeroom-approved ApprovalSnapshot (EndOfCourse)
        // or verified single-class eligible students (Retake/Improvement/Supplementary) — ZERO manual eligibility bypass (FR-EX-015..016)!
        var approvedPkg = await approvedCandidateProvider.GetLatestApprovedCandidatesForCourseOfferingAsync(
            offering.Id,
            cancellationToken);

        Guard.Ensure(
            approvedPkg is not null && approvedPkg.EligibleCandidates.Count > 0,
            "EXAM_MISSING_HOMEROOM_APPROVED_SNAPSHOT",
            $"Lớp học phần '{offering.Code}' chưa có Biên bản xét tư cách dự thi được Chủ nhiệm lớp phê duyệt chốt (hoặc không có học viên nào đủ điều kiện). Phòng QLĐT chỉ tổ chức thi từ biên bản đã được Chủ nhiệm phê duyệt (FR-ELG-010, FR-EX-015).");

        var approvedByStudentId = approvedPkg!.EligibleCandidates.ToDictionary(c => c.StudentId);
        List<ApprovedExamCandidateItemDto> selectedApprovedCandidates;
        ExamCandidateSourceType sourceType;

        if (exam.ExamType == ExamType.EndOfCourse)
        {
            selectedApprovedCandidates = approvedPkg.EligibleCandidates.ToList();
            sourceType = ExamCandidateSourceType.HomeroomApprovalSnapshot;
        }
        else
        {
            sourceType = exam.ExamType == ExamType.Supplementary
                ? ExamCandidateSourceType.SupplementaryExcusedAbsenceList
                : ExamCandidateSourceType.ApprovedRetakeOrImprovementRegistration;

            if (command.ExplicitRetakeOrSupplementaryStudentIds is { Count: > 0 })
            {
                selectedApprovedCandidates = new List<ApprovedExamCandidateItemDto>(command.ExplicitRetakeOrSupplementaryStudentIds.Count);
                foreach (var sid in command.ExplicitRetakeOrSupplementaryStudentIds.Distinct())
                {
                    Guard.Ensure(
                        approvedByStudentId.TryGetValue(sid, out var approvedItem),
                        "EXAM_CANDIDATE_NOT_ELIGIBLE_NO_BYPASS",
                        "Có học viên được chọn không đạt điều kiện tư cách dự thi của học phần này. Hệ thống cấm bỏ qua điều kiện dự thi bằng ngoại lệ thủ công (FR-EX-016, SRS Mục 4 #5).");

                    selectedApprovedCandidates.Add(approvedItem!);
                }
            }
            else
            {
                selectedApprovedCandidates = approvedPkg.EligibleCandidates.ToList();
            }
        }

        // FR-EX-017: Check live student status & confirmed BP at candidate list creation time!
        var candidateStudentIds = selectedApprovedCandidates.Select(c => c.StudentId).ToList();
        var liveStudentsMap = await personnelDb.Students
            .AsNoTracking()
            .Where(s => candidateStudentIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var liveConfirmedGrades = await componentGradeReadProvider.GetComponentGradesForCourseOfferingAsync(
            offering.Id,
            cancellationToken);

        decimal minRequiredBp = await LoadMinRequiredBpAsync(cancellationToken);
        var validSeeds = new List<ExamCandidateSeedInput>(selectedApprovedCandidates.Count);

        foreach (var cand in selectedApprovedCandidates)
        {
            if (!liveStudentsMap.TryGetValue(cand.StudentId, out var stu) || stu.Status != StudentStatus.Studying)
            {
                continue;
            }

            decimal effectiveBp = cand.ComponentGradeBp;
            if (liveConfirmedGrades.TryGetValue(cand.StudentId, out var liveGrade))
            {
                if (!liveGrade.IsFacultyConfirmed || !liveGrade.RoundedBp.HasValue || liveGrade.RoundedBp.Value < minRequiredBp)
                {
                    continue;
                }
                effectiveBp = liveGrade.RoundedBp.Value;
            }

            if (effectiveBp < minRequiredBp)
            {
                continue;
            }

            validSeeds.Add(new ExamCandidateSeedInput(
                StudentId: cand.StudentId,
                ClassId: offering.ClassId,
                ClassCode: schoolClass.Code,
                StudentCode: cand.StudentCode,
                StudentFullName: stu.FullName,
                RosterOrderNumber: cand.RosterOrderNumber,
                ComponentGradeBp: effectiveBp,
                SourceApprovalSnapshotId: approvedPkg.ApprovalSnapshotId));
        }

        Guard.Ensure(
            validSeeds.Count > 0,
            "EXAM_NO_CURRENTLY_ELIGIBLE_CANDIDATES",
            $"Không còn học viên nào của học phần '{offering.Code}' đang giữ đủ điều kiện dự thi hợp lệ tại thời điểm lập danh sách.");

        var orderedAssignments = ExamRoomAllocationCalculator.OrderAndAssignSbd(
            examType: exam.ExamType,
            expectedClassId: offering.ClassId,
            candidates: validSeeds);

        var now = clock.BusinessNow;
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;

        var subjectExam = SubjectExam.Create(
            examId: exam.Id,
            courseOfferingId: offering.Id,
            subjectId: subject.Id,
            facultyId: subject.FacultyId,
            classId: offering.ClassId,
            examFormat: command.ExamFormat,
            durationMinutes: command.DurationMinutes,
            sourceApprovalSnapshotId: approvedPkg.ApprovalSnapshotId,
            sourceApprovalVersionNumber: approvedPkg.VersionNumber,
            sourceApprovalDocumentCode: approvedPkg.DocumentCode,
            notes: command.Notes,
            now: now,
            actor: actorUserName);

        var candidateEntities = orderedAssignments
            .Select(a => ExamCandidate.CreateFromOrderedAssignment(exam.Id, subjectExam.Id, a, sourceType, now, actorUserName))
            .ToList();

        subjectExam.RecalculateCandidateCounts(candidateEntities, now, actorUserName);

        examinationDb.SubjectExams.Add(subjectExam);
        examinationDb.ExamCandidates.AddRange(candidateEntities);
        examinationDb.ExamScheduleChangeHistories.Add(ExamScheduleChangeHistory.Record(
            examId: exam.Id,
            subjectExamId: subjectExam.Id,
            examSessionId: null,
            sessionRoomId: null,
            studentId: null,
            changeType: ExamScheduleChangeType.SubjectExamAdded,
            beforeSnapshotJson: null,
            afterSnapshotJson: JsonSerializer.Serialize(new
            {
                OfferingCode = offering.Code,
                SubjectCode = subject.Code,
                ClassCode = schoolClass.Code,
                Format = command.ExamFormat.ToString(),
                CandidatesCount = candidateEntities.Count,
                FirstSbd = candidateEntities.First().CandidateNumberSbd,
                LastSbd = candidateEntities.Last().CandidateNumberSbd,
                ApprovalDocument = approvedPkg.DocumentCode
            }, SnapshotJsonOptions),
            reason: $"Đưa học phần '{offering.Code}' vào kỳ thi và cấp SBD từ biên bản '{approvedPkg.DocumentCode}'",
            actorUserId: currentUser.UserId,
            actorUserName: actorUserName,
            actorFullName: actorFullName,
            changedAt: now));

        await examinationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "SUBJECT_EXAM_ADDED_WITH_SBD",
            "SubjectExam",
            subjectExam.Id.ToString(),
            afterState: new
            {
                exam.Code,
                OfferingCode = offering.Code,
                ClassCode = schoolClass.Code,
                ExamFormat = command.ExamFormat.ToString(),
                ActiveCandidateCount = candidateEntities.Count,
                SourceApprovalDocumentCode = approvedPkg.DocumentCode
            },
            reason: command.Notes ?? $"Lập danh sách {candidateEntities.Count} thí sinh từ biên bản tư cách dự thi đã duyệt",
            cancellationToken: cancellationToken);

        return subjectExam.Id;
    }

    public async Task<ExamScheduleCheckResultDto> ScheduleSessionAndAllocateRoomsAsync(
        ScheduleSessionAndAllocateRoomsCommand command,
        CancellationToken cancellationToken = default)
    {
        var subjectExam = await examinationDb.SubjectExams
            .FirstOrDefaultAsync(se => se.Id == command.SubjectExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Môn thi.");

        var exam = await examinationDb.Exams
            .FirstOrDefaultAsync(e => e.Id == subjectExam.ExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Kỳ thi.");

        exam.EnsureNotCancelledOrLocked();

        bool isPostPublishEdit = exam.Status != ExamStatus.Draft;
        if (isPostPublishEdit)
        {
            Guard.AgainstNullOrWhiteSpace(
                command.PostPublishReason,
                "EXAM_POST_PUBLISH_REASON_REQUIRED",
                "Kỳ thi đã công bố lịch chính thức; bắt buộc nhập rõ lý do điều chỉnh ca thi / phòng thi để lưu vết và thông báo các bên liên quan (FR-EX-021..022).");
        }

        // Determine dates to lock in ascending order BEFORE reading any session/room/staff conflict data (commit 1f54fab pattern!)
        var existingSessionPreview = await examinationDb.ExamSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SubjectExamId == subjectExam.Id, cancellationToken);

        var datesToLock = new List<DateOnly> { command.SessionDate };
        if (existingSessionPreview is not null)
        {
            datesToLock.Add(existingSessionPreview.SessionDate);
        }

        await ExamScheduleDateLock.AcquireAsync(examinationDb, datesToLock, cancellationToken);

        var existingSession = await examinationDb.ExamSessions
            .FirstOrDefaultAsync(s => s.SubjectExamId == subjectExam.Id, cancellationToken);

        var existingRooms = await examinationDb.SessionRooms
            .Where(sr => sr.SubjectExamId == subjectExam.Id)
            .OrderBy(sr => sr.RoomOrderNumber)
            .ToListAsync(cancellationToken);

        var existingRoomIds = existingRooms.Select(r => r.Id).ToList();
        var existingInvigilators = existingRoomIds.Count == 0
            ? []
            : await examinationDb.InvigilatorAssignments
                .Where(ia => existingRoomIds.Contains(ia.SessionRoomId) && ia.IsActive)
                .ToListAsync(cancellationToken);

        var existingOralLecturers = existingRoomIds.Count == 0
            ? []
            : await examinationDb.RequiredLecturerAssignments
                .Where(rl => existingRoomIds.Contains(rl.SessionRoomId) && rl.IsActive)
                .ToListAsync(cancellationToken);

        var candidates = await examinationDb.ExamCandidates
            .Where(c => c.SubjectExamId == subjectExam.Id)
            .OrderBy(c => c.CandidateOrderNumber)
            .ToListAsync(cancellationToken);

        var activeCandidates = candidates
            .Where(c => c.EligibilityStatus == ExamCandidateStatus.EligibleActive)
            .OrderBy(c => c.CandidateOrderNumber)
            .ToList();

        Guard.Ensure(
            activeCandidates.Count > 0,
            "EXAM_SESSION_NO_ACTIVE_CANDIDATES",
            "Môn thi hiện không có thí sinh đủ điều kiện nào đang hiệu lực để xếp ca thi.");

        var selectedExamRoomIds = (command.SelectedExamRoomIds ?? []).Where(id => id != Guid.Empty).ToList();
        var physicalRoomsById = selectedExamRoomIds.Count == 0
            ? new Dictionary<Guid, ExamRoom>()
            : await examinationDb.ExamRooms
                .AsNoTracking()
                .Where(r => selectedExamRoomIds.Distinct().Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, cancellationToken);

        var orderedRoomSpecs = new List<PhysicalExamRoomSpec>(selectedExamRoomIds.Count);
        foreach (var rid in selectedExamRoomIds)
        {
            if (!physicalRoomsById.TryGetValue(rid, out var roomEntity))
            {
                throw new NotFoundAppException("Có phòng thi được chọn không tồn tại trong danh mục.");
            }

            orderedRoomSpecs.Add(new PhysicalExamRoomSpec(
                roomEntity.Id,
                roomEntity.Code,
                roomEntity.Name,
                roomEntity.Capacity,
                roomEntity.IsActive));
        }

        // Pure domain sequential allocation check (validates capacity, single-class rule DEC-ADR-020 #2, Essay no-room rule FR-EX-005)
        var roomSlices = ExamRoomAllocationCalculator.AllocateCandidatesSequentiallyToRooms(
            format: subjectExam.ExamFormat,
            expectedClassId: subjectExam.ClassId,
            activeOrderedCandidates: activeCandidates.Select(c => (c.StudentId, c.ClassId, c.CandidateOrderNumber)).ToList(),
            selectedRooms: orderedRoomSpecs);

        // Check carry-over staff ids if preserving invigilators/oral lecturers on unchanged physical rooms
        var prevRoomByExamRoomId = existingRooms.ToDictionary(r => r.ExamRoomId);
        var prevInvigBySessionRoom = existingInvigilators.ToLookup(ia => ia.SessionRoomId);
        var prevOralBySessionRoom = existingOralLecturers.ToLookup(rl => rl.SessionRoomId);

        var carriedStaffIds = new List<Guid>();
        foreach (var slice in roomSlices)
        {
            if (prevRoomByExamRoomId.TryGetValue(slice.ExamRoomId, out var oldSr))
            {
                carriedStaffIds.AddRange(prevInvigBySessionRoom[oldSr.Id].Select(x => x.StaffId));
                carriedStaffIds.AddRange(prevOralBySessionRoom[oldSr.Id].Select(x => x.StaffId));
            }
        }

        var blockingConflicts = await DetectSessionAndRoomConflictsAsync(
            excludeSubjectExamId: subjectExam.Id,
            sessionDate: command.SessionDate,
            startTime: command.StartTime,
            endTime: command.EndTime,
            requestedExamRoomIds: roomSlices.Select(s => s.ExamRoomId).ToList(),
            activeCandidateStudentIds: activeCandidates.Select(c => c.StudentId).ToList(),
            requestedStaffDutyIds: carriedStaffIds.Distinct().ToList(),
            cancellationToken: cancellationToken);

        EnsureZeroBlockingConflicts(blockingConflicts);

        var now = clock.BusinessNow;
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;

        string? beforeJson = existingSession is null
            ? null
            : JsonSerializer.Serialize(new
            {
                existingSession.SessionDate,
                StartTime = existingSession.StartTime.ToString("HH:mm"),
                EndTime = existingSession.EndTime.ToString("HH:mm"),
                Rooms = existingRooms.Select(r => new { r.SnapshotRoomCode, r.AssignedCandidateCount }).ToList()
            }, SnapshotJsonOptions);

        ExamSession session;
        if (existingSession is null)
        {
            session = ExamSession.Create(
                exam.Id,
                subjectExam.Id,
                subjectExam.ClassId,
                exam.StartDate,
                exam.EndDate,
                command.SessionDate,
                command.StartTime,
                command.EndTime,
                command.SessionNotes,
                now,
                actorUserName);
            examinationDb.ExamSessions.Add(session);
        }
        else
        {
            existingSession.Reschedule(
                exam.StartDate,
                exam.EndDate,
                command.SessionDate,
                command.StartTime,
                command.EndTime,
                command.SessionNotes,
                now,
                actorUserName);
            session = existingSession;
        }

        // Clear old SessionRoom references cleanly before inserting fresh sequential SessionRooms
        var revokedScopePairs = new List<(Guid StaffId, Guid SessionRoomId)>();
        foreach (var oldInv in existingInvigilators)
        {
            oldInv.Revoke(now, actorUserName, "Cập nhật phân phòng ca thi");
            revokedScopePairs.Add((oldInv.StaffId, oldInv.SessionRoomId));
        }

        foreach (var oldOral in existingOralLecturers)
        {
            oldOral.Revoke(now, actorUserName);
        }

        foreach (var cand in candidates)
        {
            if (cand.EligibilityStatus == ExamCandidateStatus.EligibleActive)
            {
                cand.AssignToSessionAndRoom(session.Id, null, null, now, actorUserName);
            }
        }

        if (existingRooms.Count > 0)
        {
            // Remove historical inactive assignments referencing old SessionRooms or delete replaced SessionRooms if unreferenced;
            // to keep FK integrity with history, remove old assignment rows on replaced draft/rescheduled SessionRooms:
            var allOldInvRows = await examinationDb.InvigilatorAssignments.Where(ia => existingRoomIds.Contains(ia.SessionRoomId)).ToListAsync(cancellationToken);
            var allOldOralRows = await examinationDb.RequiredLecturerAssignments.Where(rl => existingRoomIds.Contains(rl.SessionRoomId)).ToListAsync(cancellationToken);
            examinationDb.InvigilatorAssignments.RemoveRange(allOldInvRows);
            examinationDb.RequiredLecturerAssignments.RemoveRange(allOldOralRows);
            examinationDb.SessionRooms.RemoveRange(existingRooms);
            await examinationDb.SaveChangesAsync(cancellationToken);
        }

        var subject = await academicDb.Subjects.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == subjectExam.SubjectId, cancellationToken);
        var cls = await personnelDb.Classes.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == subjectExam.ClassId, cancellationToken);
        var activeCandByStudentId = activeCandidates.ToDictionary(c => c.StudentId);

        var createdSessionRooms = new List<SessionRoom>(roomSlices.Count);
        var grantedScopePairs = new List<(Guid StaffId, Guid SessionRoomId, string RoomCode, string DisplayLabel)>();

        foreach (var slice in roomSlices)
        {
            var sr = SessionRoom.Create(
                examId: exam.Id,
                subjectExamId: subjectExam.Id,
                examSessionId: session.Id,
                examRoomId: slice.ExamRoomId,
                classId: slice.ClassId,
                roomOrderNumber: slice.RoomOrderNumber,
                snapshotRoomCode: slice.RoomCode,
                snapshotRoomName: slice.RoomName,
                roomCapacitySnapshot: slice.RoomCapacity,
                assignedCandidateCount: slice.AssignedStudentIds.Count,
                now: now,
                actor: actorUserName);

            createdSessionRooms.Add(sr);
            examinationDb.SessionRooms.Add(sr);

            foreach (var stuId in slice.AssignedStudentIds)
            {
                activeCandByStudentId[stuId].AssignToSessionAndRoom(session.Id, sr.Id, sr.ClassId, now, actorUserName);
            }

            // Preserve invigilators & oral lecturers if the same physical room remained selected
            if (prevRoomByExamRoomId.TryGetValue(slice.ExamRoomId, out var oldSr))
            {
                foreach (var prevInv in prevInvigBySessionRoom[oldSr.Id])
                {
                    var carriedInv = InvigilatorAssignment.Assign(
                        exam.Id, session.Id, sr.Id, prevInv.StaffId, prevInv.SlotNumber,
                        prevInv.SnapshotStaffCode, prevInv.SnapshotStaffFullName, now, actorUserName);
                    examinationDb.InvigilatorAssignments.Add(carriedInv);

                    grantedScopePairs.Add((
                        prevInv.StaffId,
                        sr.Id,
                        sr.SnapshotRoomCode,
                        BuildSessionRoomScopeDisplayLabel(sr.SnapshotRoomCode, subject?.Code ?? "MH", cls?.Code ?? "LOP", session.SessionDate, session.StartTime, session.EndTime)));
                }

                foreach (var prevOral in prevOralBySessionRoom[oldSr.Id])
                {
                    var carriedOral = RequiredLecturerAssignment.Assign(
                        exam.Id, session.Id, sr.Id, prevOral.LecturerId, prevOral.StaffId,
                        prevOral.FacultyId, subjectExam.FacultyId, prevOral.SnapshotStaffCode, prevOral.SnapshotLecturerFullName,
                        now, actorUserName);
                    examinationDb.RequiredLecturerAssignments.Add(carriedOral);
                }
            }
        }

        string afterJson = JsonSerializer.Serialize(new
        {
            session.SessionDate,
            StartTime = session.StartTime.ToString("HH:mm"),
            EndTime = session.EndTime.ToString("HH:mm"),
            Rooms = createdSessionRooms.Select(r => new { r.SnapshotRoomCode, r.AssignedCandidateCount }).ToList()
        }, SnapshotJsonOptions);

        string effectiveReason = isPostPublishEdit
            ? command.PostPublishReason!.Trim()
            : (string.IsNullOrWhiteSpace(command.SessionNotes)
                ? $"Xếp ca thi {session.SessionDate:dd/MM/yyyy} ({session.StartTime:HH:mm}-{session.EndTime:HH:mm}) và tự động chia {createdSessionRooms.Count} phòng"
                : command.SessionNotes!.Trim());

        examinationDb.ExamScheduleChangeHistories.Add(ExamScheduleChangeHistory.Record(
            examId: exam.Id,
            subjectExamId: subjectExam.Id,
            examSessionId: session.Id,
            sessionRoomId: null,
            studentId: null,
            changeType: isPostPublishEdit ? ExamScheduleChangeType.PostPublishScheduleAdjusted : ExamScheduleChangeType.SessionAndRoomsAllocated,
            beforeSnapshotJson: beforeJson,
            afterSnapshotJson: afterJson,
            reason: effectiveReason,
            actorUserId: currentUser.UserId,
            actorUserName: actorUserName,
            actorFullName: actorFullName,
            changedAt: now));

        subjectExam.RecalculateCandidateCounts(candidates, now, actorUserName);
        await examinationDb.SaveChangesAsync(cancellationToken);

        if (revokedScopePairs.Count > 0 || grantedScopePairs.Count > 0)
        {
            await SyncInvigilatorAccountScopesAsync(grantedScopePairs, revokedScopePairs, effectiveReason, now, actorUserName, cancellationToken);
        }

        if (isPostPublishEdit)
        {
            notificationDb.OutboxMessages.Add(OutboxMessage.Create(
                "EXAM_SCHEDULE_ADJUSTED_AFTER_PUBLISH",
                JsonSerializer.Serialize(new
                {
                    ExamId = exam.Id,
                    exam.Code,
                    SubjectExamId = subjectExam.Id,
                    SubjectCode = subject?.Code,
                    ClassCode = cls?.Code,
                    session.SessionDate,
                    StartTime = session.StartTime.ToString("HH:mm"),
                    EndTime = session.EndTime.ToString("HH:mm"),
                    Reason = effectiveReason,
                    AdjustedBy = actorFullName,
                    AdjustedAt = now
                }),
                now,
                idempotencyKey: $"EXAM_RESCHED_{subjectExam.Id}_{now.ToUnixTimeMilliseconds()}",
                correlationId: correlationContext.CorrelationId));
            await notificationDb.SaveChangesAsync(cancellationToken);
        }

        await auditService.RecordAsync(
            isPostPublishEdit ? "EXAM_SCHEDULE_ADJUSTED_POST_PUBLISH" : "EXAM_SESSION_AND_ROOMS_ALLOCATED",
            "SubjectExam",
            subjectExam.Id.ToString(),
            beforeState: beforeJson,
            afterState: afterJson,
            reason: effectiveReason,
            cancellationToken: cancellationToken);

        var roomKeys = orderedRoomSpecs.Select(r => ExamRoom.NormalizeRoomKey(r.RoomCode)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var oralIds = createdSessionRooms.Count == 0
            ? []
            : await examinationDb.RequiredLecturerAssignments
                .AsNoTracking()
                .Where(rl => rl.ExamSessionId == session.Id && rl.IsActive)
                .Select(rl => rl.LecturerId)
                .Distinct()
                .ToListAsync(cancellationToken);

        var advisories = await BuildTimetableAdvisoryWarningsAsync(
            subjectExam.ClassId,
            cls?.Code ?? "—",
            session.SessionDate,
            roomKeys,
            oralIds,
            cancellationToken);

        return new ExamScheduleCheckResultDto([], advisories);
    }

    public async Task AssignSessionRoomStaffingAsync(
        AssignSessionRoomStaffingCommand command,
        CancellationToken cancellationToken = default)
    {
        var subjectExam = await examinationDb.SubjectExams
            .AsNoTracking()
            .FirstOrDefaultAsync(se => se.Id == command.SubjectExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Môn thi.");

        var exam = await examinationDb.Exams
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == subjectExam.ExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Kỳ thi.");

        exam.EnsureNotCancelledOrLocked();

        bool isPostPublishEdit = exam.Status != ExamStatus.Draft;
        if (isPostPublishEdit)
        {
            Guard.AgainstNullOrWhiteSpace(
                command.PostPublishReason,
                "EXAM_POST_PUBLISH_REASON_REQUIRED",
                "Kỳ thi đã công bố; bắt buộc nhập lý do khi thay đổi phân công cán bộ coi thi hoặc giảng viên vấn đáp (FR-EX-021..022).");
        }

        var session = await examinationDb.ExamSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.SubjectExamId == subjectExam.Id, cancellationToken)
            ?? throw new DomainException("SESSION_NOT_SCHEDULED", "Vui lòng xếp ngày giờ Ca thi và phân phòng trước khi phân công cán bộ coi thi.");

        // Lock exam date inside current SQL transaction to prevent concurrent double-booking of invigilators/lecturers!
        await ExamScheduleDateLock.AcquireAsync(examinationDb, [session.SessionDate], cancellationToken);

        var sessionRooms = await examinationDb.SessionRooms
            .AsNoTracking()
            .Where(sr => sr.SubjectExamId == subjectExam.Id)
            .OrderBy(sr => sr.RoomOrderNumber)
            .ToListAsync(cancellationToken);

        var sessionRoomsMap = sessionRooms.ToDictionary(sr => sr.Id);
        var seenStaffWithinThisSession = new Dictionary<Guid, string>();

        var allRequestedInvigStaffIds = command.RoomStaffings
            .SelectMany(r => new[] { r.Invigilator1StaffId, r.Invigilator2StaffId })
            .Distinct()
            .ToList();

        var allRequestedOralLecturerIds = command.RoomStaffings
            .SelectMany(r => r.RequiredOralLecturerIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        var staffMap = await personnelDb.Staff
            .AsNoTracking()
            .Where(s => allRequestedInvigStaffIds.Contains(s.Id) && s.IsActive)
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var oralLecturersMap = allRequestedOralLecturerIds.Count == 0
            ? new Dictionary<Guid, (Guid LecturerId, Guid StaffId, Guid FacultyId, string StaffCode, string FullName)>()
            : (await (
                from l in personnelDb.Lecturers.AsNoTracking()
                join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
                where allRequestedOralLecturerIds.Contains(l.Id) && l.IsActive && s.IsActive
                select new { l.Id, StaffId = s.Id, l.FacultyId, s.StaffCode, s.FullName })
                .ToListAsync(cancellationToken))
                .ToDictionary(x => x.Id, x => (LecturerId: x.Id, x.StaffId, x.FacultyId, x.StaffCode, x.FullName));

        foreach (var roomInput in command.RoomStaffings)
        {
            if (!sessionRoomsMap.TryGetValue(roomInput.SessionRoomId, out var sr))
            {
                throw new NotFoundAppException("Có phòng thi không thuộc môn thi đang phân công.");
            }

            InvigilatorAssignment.EnsureExactTwoDistinctInvigilators(
                sr.SnapshotRoomCode,
                roomInput.Invigilator1StaffId,
                roomInput.Invigilator2StaffId);

            if (!staffMap.TryGetValue(roomInput.Invigilator1StaffId, out var st1))
            {
                throw new NotFoundAppException($"Không tìm thấy cán bộ coi thi số 1 đang công tác cho phòng {sr.SnapshotRoomCode}.");
            }
            if (!staffMap.TryGetValue(roomInput.Invigilator2StaffId, out var st2))
            {
                throw new NotFoundAppException($"Không tìm thấy cán bộ coi thi số 2 đang công tác cho phòng {sr.SnapshotRoomCode}.");
            }

            // Ensure same person is not assigned across 2 rooms of the SAME session!
            foreach (var st in new[] { st1, st2 })
            {
                if (!seenStaffWithinThisSession.TryAdd(st.Id, sr.SnapshotRoomCode))
                {
                    throw new DomainException(
                        "INVIGILATOR_DOUBLE_BOOKED_SAME_SESSION",
                        $"Cán bộ '{st.StaffCode} – {st.FullName}' không thể đồng thời coi thi ở cả phòng '{seenStaffWithinThisSession[st.Id]}' và phòng '{sr.SnapshotRoomCode}' trong cùng ca thi (FR-EX-014).");
                }
            }

            var oralIds = (roomInput.RequiredOralLecturerIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
            if (subjectExam.RequiresFacultyLecturerPresence)
            {
                Guard.Ensure(
                    oralIds.Count >= 1,
                    "ORAL_EXAM_LECTURER_REQUIRED",
                    $"Môn thi hình thức Vấn đáp bắt buộc phải có ít nhất 1 giảng viên thuộc Khoa phụ trách môn học hiện diện tại phòng '{sr.SnapshotRoomCode}' (FR-EX-013).");
            }

            foreach (var lecId in oralIds)
            {
                if (!oralLecturersMap.TryGetValue(lecId, out var lecInfo))
                {
                    throw new NotFoundAppException($"Không tìm thấy hồ sơ Giảng viên được chọn cho phòng '{sr.SnapshotRoomCode}'.");
                }

                Guard.Ensure(
                    lecInfo.FacultyId == subjectExam.FacultyId,
                    "ORAL_LECTURER_WRONG_FACULTY",
                    $"Giảng viên '{lecInfo.FullName}' không thuộc Khoa chuyên môn phụ trách môn thi vấn đáp này (FR-EX-013).");

                if (!seenStaffWithinThisSession.TryAdd(lecInfo.StaffId, sr.SnapshotRoomCode))
                {
                    throw new DomainException(
                        "ORAL_LECTURER_DOUBLE_BOOKED_SAME_SESSION",
                        $"Giảng viên '{lecInfo.StaffCode} – {lecInfo.FullName}' đang bị phân công trùng hai nhiệm vụ/hai phòng trong cùng ca thi ('{seenStaffWithinThisSession[lecInfo.StaffId]}' và '{sr.SnapshotRoomCode}') (FR-EX-014).");
                }
            }
        }

        // Check cross-session conflicts across ALL other overlapping exam sessions on session.SessionDate!
        var crossConflicts = await DetectSessionAndRoomConflictsAsync(
            excludeSubjectExamId: subjectExam.Id,
            sessionDate: session.SessionDate,
            startTime: session.StartTime,
            endTime: session.EndTime,
            requestedExamRoomIds: [],
            activeCandidateStudentIds: [],
            requestedStaffDutyIds: seenStaffWithinThisSession.Keys.ToList(),
            cancellationToken: cancellationToken);

        EnsureZeroBlockingConflicts(crossConflicts);

        var targetRoomIds = command.RoomStaffings.Select(r => r.SessionRoomId).ToList();
        var currentActiveInvigs = await examinationDb.InvigilatorAssignments
            .Where(ia => targetRoomIds.Contains(ia.SessionRoomId) && ia.IsActive)
            .ToListAsync(cancellationToken);

        var currentActiveOrals = await examinationDb.RequiredLecturerAssignments
            .Where(rl => targetRoomIds.Contains(rl.SessionRoomId) && rl.IsActive)
            .ToListAsync(cancellationToken);

        var now = clock.BusinessNow;
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;

        string beforeJson = JsonSerializer.Serialize(new
        {
            Invigilators = currentActiveInvigs.Select(x => new { x.SessionRoomId, x.SlotNumber, x.SnapshotStaffCode }).ToList(),
            OralLecturers = currentActiveOrals.Select(x => new { x.SessionRoomId, x.SnapshotStaffCode }).ToList()
        }, SnapshotJsonOptions);

        var revokedScopePairs = new List<(Guid StaffId, Guid SessionRoomId)>(currentActiveInvigs.Count);
        foreach (var oldInv in currentActiveInvigs)
        {
            oldInv.Revoke(now, actorUserName, command.PostPublishReason ?? "Cập nhật phân công coi thi");
            revokedScopePairs.Add((oldInv.StaffId, oldInv.SessionRoomId));
        }
        foreach (var oldOral in currentActiveOrals)
        {
            oldOral.Revoke(now, actorUserName);
        }

        // Persist revocations first so filtered unique indexes [IsActive] = 1 allow clean re-insertion
        await examinationDb.SaveChangesAsync(cancellationToken);

        var subject = await academicDb.Subjects.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == subjectExam.SubjectId, cancellationToken);
        var cls = await personnelDb.Classes.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == subjectExam.ClassId, cancellationToken);

        var grantedScopePairs = new List<(Guid StaffId, Guid SessionRoomId, string RoomCode, string DisplayLabel)>();
        var newInvigSummary = new List<object>();

        foreach (var roomInput in command.RoomStaffings)
        {
            var sr = sessionRoomsMap[roomInput.SessionRoomId];
            var st1 = staffMap[roomInput.Invigilator1StaffId];
            var st2 = staffMap[roomInput.Invigilator2StaffId];

            var ia1 = InvigilatorAssignment.Assign(exam.Id, session.Id, sr.Id, st1.Id, 1, st1.StaffCode, st1.FullName, now, actorUserName);
            var ia2 = InvigilatorAssignment.Assign(exam.Id, session.Id, sr.Id, st2.Id, 2, st2.StaffCode, st2.FullName, now, actorUserName);
            examinationDb.InvigilatorAssignments.AddRange(ia1, ia2);

            var scopeLabel = BuildSessionRoomScopeDisplayLabel(
                sr.SnapshotRoomCode,
                subject?.Code ?? "MH",
                cls?.Code ?? "LOP",
                session.SessionDate,
                session.StartTime,
                session.EndTime);

            grantedScopePairs.Add((st1.Id, sr.Id, sr.SnapshotRoomCode, scopeLabel));
            grantedScopePairs.Add((st2.Id, sr.Id, sr.SnapshotRoomCode, scopeLabel));

            var oralIds = (roomInput.RequiredOralLecturerIds ?? []).Where(id => id != Guid.Empty).Distinct().ToList();
            foreach (var lecId in oralIds)
            {
                var lec = oralLecturersMap[lecId];
                examinationDb.RequiredLecturerAssignments.Add(RequiredLecturerAssignment.Assign(
                    exam.Id, session.Id, sr.Id, lec.LecturerId, lec.StaffId, lec.FacultyId, subjectExam.FacultyId,
                    lec.StaffCode, lec.FullName, now, actorUserName));
            }

            newInvigSummary.Add(new
            {
                Room = sr.SnapshotRoomCode,
                Invigilator1 = st1.StaffCode,
                Invigilator2 = st2.StaffCode,
                OralLecturersCount = oralIds.Count
            });
        }

        string effectiveReason = isPostPublishEdit
            ? command.PostPublishReason!.Trim()
            : $"Phân công 2 cán bộ coi thi / phòng cho môn {subject?.Code ?? "—"} (Lớp {cls?.Code ?? "—"})";

        string afterJson = JsonSerializer.Serialize(newInvigSummary, SnapshotJsonOptions);
        examinationDb.ExamScheduleChangeHistories.Add(ExamScheduleChangeHistory.Record(
            examId: exam.Id,
            subjectExamId: subjectExam.Id,
            examSessionId: session.Id,
            sessionRoomId: null,
            studentId: null,
            changeType: isPostPublishEdit ? ExamScheduleChangeType.PostPublishScheduleAdjusted : ExamScheduleChangeType.InvigilatorsUpdated,
            beforeSnapshotJson: beforeJson,
            afterSnapshotJson: afterJson,
            reason: effectiveReason,
            actorUserId: currentUser.UserId,
            actorUserName: actorUserName,
            actorFullName: actorFullName,
            changedAt: now));

        await examinationDb.SaveChangesAsync(cancellationToken);

        // Synchronize COI_THI role & DataScopeType.SessionRoom atomically per DEC-ADR-022 #3!
        await SyncInvigilatorAccountScopesAsync(grantedScopePairs, revokedScopePairs, effectiveReason, now, actorUserName, cancellationToken);

        if (isPostPublishEdit || exam.Status == ExamStatus.Published)
        {
            notificationDb.OutboxMessages.Add(OutboxMessage.Create(
                "EXAM_INVIGILATORS_ASSIGNED",
                JsonSerializer.Serialize(new
                {
                    ExamId = exam.Id,
                    exam.Code,
                    SubjectExamId = subjectExam.Id,
                    SubjectCode = subject?.Code,
                    session.SessionDate,
                    Staffing = newInvigSummary,
                    AssignedAt = now
                }),
                now,
                idempotencyKey: $"EXAM_INVIG_{subjectExam.Id}_{now.ToUnixTimeMilliseconds()}",
                correlationId: correlationContext.CorrelationId));
            await notificationDb.SaveChangesAsync(cancellationToken);
        }

        await auditService.RecordAsync(
            "EXAM_ROOM_STAFFING_ASSIGNED",
            "SubjectExam",
            subjectExam.Id.ToString(),
            beforeState: beforeJson,
            afterState: afterJson,
            reason: effectiveReason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 4. CONTINUOUS ELIGIBILITY RECONCILIATION (IN-PLACE REMOVAL), PUBLISH & START
    // =========================================================================

    public async Task<CandidateEligibilityReconcileResultDto> ReconcileExamCandidatesEligibilityAsync(
        ReconcileExamCandidatesEligibilityCommand command,
        CancellationToken cancellationToken = default)
    {
        var exam = await examinationDb.Exams
            .FirstOrDefaultAsync(e => e.Id == command.ExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Kỳ thi.");

        exam.EnsureNotCancelledOrLocked();

        return await ReconcileCandidatesCoreAsync(
            exam,
            detectionSource: string.IsNullOrWhiteSpace(command.TriggerReason)
                ? "Đối soát điều kiện dự thi theo yêu cầu của Phòng QLĐT"
                : command.TriggerReason.Trim(),
            cancellationToken: cancellationToken);
    }

    public async Task PublishExamAsync(
        PublishExamCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var exam = await examinationDb.Exams
            .FirstOrDefaultAsync(e => e.Id == command.ExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Kỳ thi.");

        exam.EnsureNotCancelledOrLocked();
        Guard.Ensure(
            exam.Status == ExamStatus.Draft,
            "EXAM_INVALID_PUBLISH_STATE",
            $"Chỉ có thể công bố kỳ thi đang ở trạng thái Bản nháp (hiện tại: '{exam.Status.ToVietnamese()}').");

        // 1. FR-EX-017: Automatically reconcile candidate eligibility BEFORE publication!
        await ReconcileCandidatesCoreAsync(
            exam,
            detectionSource: "Kiểm tra điều kiện dự thi tự động trước khi công bố lịch thi (FR-EX-017)",
            cancellationToken: cancellationToken);

        var subjectExams = await examinationDb.SubjectExams
            .AsNoTracking()
            .Where(se => se.ExamId == exam.Id)
            .ToListAsync(cancellationToken);

        Guard.Ensure(
            subjectExams.Count > 0,
            "EXAM_PUBLISH_NO_SUBJECTS",
            "Kỳ thi chưa có môn học phần nào được thiết lập, không thể công bố lịch thi.");

        var seIds = subjectExams.Select(se => se.Id).ToList();
        var sessionsPreview = await examinationDb.ExamSessions
            .AsNoTracking()
            .Where(s => seIds.Contains(s.SubjectExamId))
            .ToListAsync(cancellationToken);

        Guard.Ensure(
            sessionsPreview.Count == subjectExams.Count,
            "EXAM_PUBLISH_MISSING_SESSIONS",
            "Tất cả môn học phần trong kỳ thi bắt buộc phải được ấn định ngày giờ Ca thi trước khi công bố.");

        // 2. Acquire date locks across ALL session dates of this Exam in chronological order (commit 1f54fab pattern!)
        await ExamScheduleDateLock.AcquireAsync(
            examinationDb,
            sessionsPreview.Select(s => s.SessionDate),
            cancellationToken);

        var sessionsBySeId = (await examinationDb.ExamSessions
            .AsNoTracking()
            .Where(s => seIds.Contains(s.SubjectExamId))
            .ToListAsync(cancellationToken))
            .ToDictionary(s => s.SubjectExamId);

        var rooms = await examinationDb.SessionRooms
            .AsNoTracking()
            .Where(sr => seIds.Contains(sr.SubjectExamId))
            .ToListAsync(cancellationToken);
        var roomsBySeId = rooms.ToLookup(sr => sr.SubjectExamId);

        var srIds = rooms.Select(r => r.Id).ToList();
        var activeInvigs = srIds.Count == 0
            ? []
            : await examinationDb.InvigilatorAssignments.AsNoTracking().Where(ia => srIds.Contains(ia.SessionRoomId) && ia.IsActive).ToListAsync(cancellationToken);
        var invigByRoom = activeInvigs.ToLookup(ia => ia.SessionRoomId);

        var activeOrals = srIds.Count == 0
            ? []
            : await examinationDb.RequiredLecturerAssignments.AsNoTracking().Where(rl => srIds.Contains(rl.SessionRoomId) && rl.IsActive).ToListAsync(cancellationToken);
        var oralByRoom = activeOrals.ToLookup(rl => rl.SessionRoomId);

        var activeCandidates = await examinationDb.ExamCandidates
            .AsNoTracking()
            .Where(c => seIds.Contains(c.SubjectExamId) && c.EligibilityStatus == ExamCandidateStatus.EligibleActive)
            .ToListAsync(cancellationToken);
        var candBySeId = activeCandidates.ToLookup(c => c.SubjectExamId);

        int requiredInvigCount = await LoadRequiredInvigilatorsPerRoomAsync(cancellationToken);

        // 3. Validate every SubjectExam's rooms, capacity, exact 2 invigilators, oral faculty lecturer, and 4-dimension conflicts!
        foreach (var se in subjectExams)
        {
            var seActiveCands = candBySeId[se.Id].ToList();
            Guard.Ensure(
                seActiveCands.Count > 0,
                "EXAM_PUBLISH_EMPTY_CANDIDATES",
                "Có môn thi không còn thí sinh đủ điều kiện dự thi nào sau khi đối soát điều kiện.");

            var ses = sessionsBySeId[se.Id];
            var seRooms = roomsBySeId[se.Id].ToList();
            var staffIdsInSession = new List<Guid>();

            if (se.RequiresPhysicalRoom)
            {
                Guard.Ensure(
                    seRooms.Count > 0 && seActiveCands.All(c => c.SessionRoomId.HasValue),
                    "EXAM_PUBLISH_UNALLOCATED_CANDIDATES",
                    "Vẫn còn thí sinh chưa được phân vào phòng thi vật lý.");

                foreach (var sr in seRooms)
                {
                    int countInRoom = seActiveCands.Count(c => c.SessionRoomId == sr.Id);
                    Guard.Ensure(
                        countInRoom <= sr.RoomCapacitySnapshot,
                        "EXAM_PUBLISH_CAPACITY_EXCEEDED",
                        $"Phòng '{sr.SnapshotRoomCode}' vượt sức chứa cho phép ({countInRoom}/{sr.RoomCapacitySnapshot}).");

                    var roomInvigs = invigByRoom[sr.Id].ToList();
                    Guard.Ensure(
                        roomInvigs.Count == requiredInvigCount
                        && roomInvigs.Select(x => x.StaffId).Distinct().Count() == requiredInvigCount,
                        "EXAM_PUBLISH_MISSING_INVIGILATORS",
                        $"Phòng thi '{sr.SnapshotRoomCode}' chưa được phân công đủ {requiredInvigCount} cán bộ coi thi cố định (FR-EX-012, SRS Mục 4 #4).");

                    staffIdsInSession.AddRange(roomInvigs.Select(x => x.StaffId));

                    if (se.RequiresFacultyLecturerPresence)
                    {
                        var roomOrals = oralByRoom[sr.Id].ToList();
                        Guard.Ensure(
                            roomOrals.Count >= 1 && roomOrals.All(o => o.FacultyId == se.FacultyId),
                            "EXAM_PUBLISH_MISSING_ORAL_LECTURER",
                            $"Phòng thi vấn đáp '{sr.SnapshotRoomCode}' bắt buộc phải có ít nhất 1 giảng viên thuộc Khoa quản lý môn học hiện diện (FR-EX-013).");

                        staffIdsInSession.AddRange(roomOrals.Select(x => x.StaffId));
                    }
                }
            }

            var conflicts = await DetectSessionAndRoomConflictsAsync(
                excludeSubjectExamId: se.Id,
                sessionDate: ses.SessionDate,
                startTime: ses.StartTime,
                endTime: ses.EndTime,
                requestedExamRoomIds: seRooms.Select(r => r.ExamRoomId).ToList(),
                activeCandidateStudentIds: seActiveCands.Select(c => c.StudentId).ToList(),
                requestedStaffDutyIds: staffIdsInSession.Distinct().ToList(),
                cancellationToken: cancellationToken);

            EnsureZeroBlockingConflicts(conflicts);
        }

        var now = clock.BusinessNow;
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;

        exam.Publish(actorId, actorFullName, now, actorUserName);

        // 4. DEC-ADR-023 #3 (Confirmed Option 3 = Có): Transition EndOfCourse CourseOfferings from Open/Teaching -> Examination!
        var transitionedOfferingCodes = new List<string>();
        if (exam.ExamType == ExamType.EndOfCourse)
        {
            var offeringIds = subjectExams.Select(se => se.CourseOfferingId).Distinct().ToList();
            var trackedOfferings = await academicDb.CourseOfferings
                .Where(o => offeringIds.Contains(o.Id))
                .ToListAsync(cancellationToken);

            var mainLecturerCounts = await academicDb.CourseOfferingLecturers
                .AsNoTracking()
                .Where(l => offeringIds.Contains(l.CourseOfferingId) && l.IsActive && l.Role == LecturerAssignmentRole.Main)
                .GroupBy(l => l.CourseOfferingId)
                .Select(g => new { OfferingId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.OfferingId, x => x.Count, cancellationToken);

            foreach (var offering in trackedOfferings)
            {
                if (offering.Status is CourseOfferingStatus.Open or CourseOfferingStatus.Teaching)
                {
                    int mainCount = mainLecturerCounts.GetValueOrDefault(offering.Id, 0);
                    if (mainCount == 1)
                    {
                        offering.TransitionTo(CourseOfferingStatus.Examination, mainCount, now, actorUserName);
                        transitionedOfferingCodes.Add(offering.Code);
                    }
                }
            }

            if (transitionedOfferingCodes.Count > 0)
            {
                await academicDb.SaveChangesAsync(cancellationToken);
            }
        }

        string publishNote = string.IsNullOrWhiteSpace(command.PublicationNote)
            ? $"Phòng QLĐT công bố chính thức lịch thi kỳ thi {exam.Code}"
            : command.PublicationNote.Trim();

        examinationDb.ExamScheduleChangeHistories.Add(ExamScheduleChangeHistory.Record(
            examId: exam.Id,
            subjectExamId: null,
            examSessionId: null,
            sessionRoomId: null,
            studentId: null,
            changeType: ExamScheduleChangeType.ExamPublished,
            beforeSnapshotJson: JsonSerializer.Serialize(new { Status = ExamStatus.Draft.ToString() }, SnapshotJsonOptions),
            afterSnapshotJson: JsonSerializer.Serialize(new
            {
                Status = exam.Status.ToString(),
                SubjectExamsCount = subjectExams.Count,
                RoomsCount = rooms.Count,
                ActiveCandidatesCount = activeCandidates.Count,
                TransitionedCourseOfferings = transitionedOfferingCodes
            }, SnapshotJsonOptions),
            reason: publishNote,
            actorUserId: actorId,
            actorUserName: actorUserName,
            actorFullName: actorFullName,
            changedAt: now));

        await examinationDb.SaveChangesAsync(cancellationToken);

        notificationDb.OutboxMessages.Add(OutboxMessage.Create(
            "EXAM_SCHEDULE_PUBLISHED",
            JsonSerializer.Serialize(new
            {
                ExamId = exam.Id,
                exam.Code,
                exam.Name,
                ExamType = exam.ExamType.ToString(),
                SubjectExamsCount = subjectExams.Count,
                RoomsCount = rooms.Count,
                ActiveCandidatesCount = activeCandidates.Count,
                PublishedBy = actorFullName,
                PublishedAt = now
            }),
            now,
            idempotencyKey: $"EXAM_PUBLISHED_{exam.Id}",
            correlationId: correlationContext.CorrelationId));
        await notificationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "EXAM_PUBLISHED",
            "Exam",
            exam.Id.ToString(),
            beforeState: new { Status = ExamStatus.Draft.ToString() },
            afterState: new
            {
                Status = exam.Status.ToString(),
                SubjectExamsCount = subjectExams.Count,
                RoomsCount = rooms.Count,
                ActiveCandidatesCount = activeCandidates.Count,
                TransitionedCourseOfferings = transitionedOfferingCodes
            },
            reason: publishNote,
            cancellationToken: cancellationToken);
    }

    public async Task StartExamInProgressAsync(
        StartExamInProgressCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var exam = await examinationDb.Exams
            .FirstOrDefaultAsync(e => e.Id == command.ExamId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Kỳ thi.");

        // FR-EX-017: Milestone 3 check right before exam starts!
        await ReconcileCandidatesCoreAsync(
            exam,
            detectionSource: "Kiểm tra điều kiện dự thi tự động tại mốc bắt đầu kỳ thi (FR-EX-017)",
            cancellationToken: cancellationToken);

        var now = clock.BusinessNow;
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;

        exam.StartInProgress(actorId, now, actorUserName);

        examinationDb.ExamScheduleChangeHistories.Add(ExamScheduleChangeHistory.Record(
            examId: exam.Id,
            subjectExamId: null,
            examSessionId: null,
            sessionRoomId: null,
            studentId: null,
            changeType: ExamScheduleChangeType.ExamStartedInProgress,
            beforeSnapshotJson: JsonSerializer.Serialize(new { Status = ExamStatus.Published.ToString() }, SnapshotJsonOptions),
            afterSnapshotJson: JsonSerializer.Serialize(new { Status = exam.Status.ToString(), exam.StartedInProgressAt }, SnapshotJsonOptions),
            reason: $"Bắt đầu tổ chức kỳ thi {exam.Code}",
            actorUserId: actorId,
            actorUserName: actorUserName,
            actorFullName: actorFullName,
            changedAt: now));

        await examinationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "EXAM_STARTED_IN_PROGRESS",
            "Exam",
            exam.Id.ToString(),
            beforeState: new { Status = ExamStatus.Published.ToString() },
            afterState: new { Status = exam.Status.ToString() },
            reason: $"Chuyển kỳ thi {exam.Code} sang Đang diễn ra",
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 5. PRIVATE HELPERS: IN-PLACE ELIGIBILITY RECONCILIATION, 4-D CONFLICTS,
    //    TIMETABLE ADVISORY CROSS-CHECK & DEC-ADR-022 COI_THI / SESSIONROOM SYNC
    // =========================================================================

    private async Task<CandidateEligibilityReconcileResultDto> ReconcileCandidatesCoreAsync(
        Exam exam,
        string detectionSource,
        CancellationToken cancellationToken)
    {
        var subjectExams = await examinationDb.SubjectExams
            .Where(se => se.ExamId == exam.Id)
            .ToListAsync(cancellationToken);

        if (subjectExams.Count == 0)
        {
            return new CandidateEligibilityReconcileResultDto(0, 0, 0, "Kỳ thi chưa có môn thi nào để đối soát.");
        }

        var seIds = subjectExams.Select(se => se.Id).ToList();
        var candidates = await examinationDb.ExamCandidates
            .Where(c => seIds.Contains(c.SubjectExamId))
            .OrderBy(c => c.CandidateOrderNumber)
            .ToListAsync(cancellationToken);

        var sessionRooms = await examinationDb.SessionRooms
            .Where(sr => seIds.Contains(sr.SubjectExamId))
            .ToListAsync(cancellationToken);
        var roomsById = sessionRooms.ToDictionary(sr => sr.Id);

        var allStudentIds = candidates.Select(c => c.StudentId).Distinct().ToList();
        var studentsMap = allStudentIds.Count == 0
            ? new Dictionary<Guid, Student>()
            : await personnelDb.Students.AsNoTracking().IgnoreQueryFilters().Where(s => allStudentIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken);

        decimal minBp = await LoadMinRequiredBpAsync(cancellationToken);
        var now = clock.BusinessNow;
        var actorUserName = currentUser.UserName ?? "system";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;

        int totalChecked = 0;
        int totalRemoved = 0;

        foreach (var se in subjectExams)
        {
            var approvedPkg = await approvedCandidateProvider.GetLatestApprovedCandidatesForCourseOfferingAsync(
                se.CourseOfferingId,
                cancellationToken);

            if (approvedPkg is not null && se.SourceApprovalSnapshotId != approvedPkg.ApprovalSnapshotId)
            {
                se.UpdateApprovalSnapshotReference(
                    approvedPkg.ApprovalSnapshotId,
                    approvedPkg.VersionNumber,
                    approvedPkg.DocumentCode,
                    now,
                    actorUserName);
            }

            var approvedEligibleSet = approvedPkg?.EligibleCandidates.Select(x => x.StudentId).ToHashSet() ?? [];
            var liveGrades = await componentGradeReadProvider.GetComponentGradesForCourseOfferingAsync(se.CourseOfferingId, cancellationToken);

            var seCandidates = candidates.Where(c => c.SubjectExamId == se.Id).ToList();
            foreach (var cand in seCandidates)
            {
                if (cand.EligibilityStatus != ExamCandidateStatus.EligibleActive)
                {
                    continue;
                }

                totalChecked++;
                var reasons = new List<string>();

                if (!studentsMap.TryGetValue(cand.StudentId, out var liveStudent) || liveStudent.Status != StudentStatus.Studying)
                {
                    var stLabel = studentsMap.TryGetValue(cand.StudentId, out var s0) ? s0.Status.ToVietnamese() : "Không còn hồ sơ";
                    reasons.Add($"Trạng thái học tập hiện tại là '{stLabel}' (không còn Đang học)");
                }

                if (approvedPkg is null || !approvedEligibleSet.Contains(cand.StudentId))
                {
                    reasons.Add(approvedPkg is null
                        ? "Không còn biên bản xét tư cách dự thi hợp lệ"
                        : $"Không nằm trong danh sách đủ điều kiện của biên bản xét tư cách bản mới nhất '{approvedPkg.DocumentCode}' (v{approvedPkg.VersionNumber})");
                }

                if (liveGrades.TryGetValue(cand.StudentId, out var gradeSnap))
                {
                    if (!gradeSnap.IsFacultyConfirmed || !gradeSnap.RoundedBp.HasValue)
                    {
                        reasons.Add("Điểm bộ phận (BP) không còn ở trạng thái đã được Khoa xác nhận");
                    }
                    else if (gradeSnap.RoundedBp.Value < minBp)
                    {
                        reasons.Add($"Điểm bộ phận BP = {gradeSnap.RoundedBp.Value:0.0} < {minBp:0.0}");
                    }
                }

                if (reasons.Count == 0)
                {
                    continue;
                }

                // DEC-ADR-020 #3 (FR-EX-019..020): IN-PLACE REMOVAL at all times (before or after exam start)!
                // Decrement room count, keep all remaining candidates' rooms and SBDs unchanged, preserve before/after history!
                SessionRoom? previousRoom = cand.SessionRoomId.HasValue && roomsById.TryGetValue(cand.SessionRoomId.Value, out var rm)
                    ? rm
                    : null;

                string fullReason = string.Join("; ", reasons);
                string beforeJson = JsonSerializer.Serialize(new
                {
                    cand.SnapshotStudentCode,
                    cand.CandidateNumberSbd,
                    RoomCode = previousRoom?.SnapshotRoomCode,
                    RoomCountBefore = previousRoom?.AssignedCandidateCount,
                    ExamStatusAtRemoval = exam.Status.ToString()
                }, SnapshotJsonOptions);

                cand.RemoveInPlaceDueToIneligibility(
                    currentRoomCode: previousRoom?.SnapshotRoomCode,
                    reason: fullReason,
                    detectionSource: detectionSource,
                    now: now,
                    actor: actorUserName);

                if (previousRoom is not null)
                {
                    int newRoomCount = Math.Max(0, previousRoom.AssignedCandidateCount - 1);
                    previousRoom.UpdateAssignedCount(newRoomCount, now, actorUserName);
                }

                string afterJson = JsonSerializer.Serialize(new
                {
                    cand.SnapshotStudentCode,
                    cand.CandidateNumberSbd,
                    EligibilityStatus = cand.EligibilityStatus.ToString(),
                    PreviousRoomCode = cand.PreviousSessionRoomCode,
                    RoomCountAfter = previousRoom?.AssignedCandidateCount,
                    RemainingCandidatesSbdPreserved = true
                }, SnapshotJsonOptions);

                examinationDb.ExamScheduleChangeHistories.Add(ExamScheduleChangeHistory.Record(
                    examId: exam.Id,
                    subjectExamId: se.Id,
                    examSessionId: cand.ExamSessionId,
                    sessionRoomId: previousRoom?.Id,
                    studentId: cand.StudentId,
                    changeType: ExamScheduleChangeType.CandidateRemovedIneligible,
                    beforeSnapshotJson: beforeJson,
                    afterSnapshotJson: afterJson,
                    reason: $"Loại tại chỗ thí sinh {cand.SnapshotStudentCode} (SBD {cand.CandidateNumberSbd}): {fullReason}",
                    actorUserId: currentUser.UserId,
                    actorUserName: actorUserName,
                    actorFullName: actorFullName,
                    changedAt: now));

                notificationDb.OutboxMessages.Add(OutboxMessage.Create(
                    "EXAM_CANDIDATE_REMOVED_INELIGIBLE",
                    JsonSerializer.Serialize(new
                    {
                        ExamId = exam.Id,
                        exam.Code,
                        ExamStatus = exam.Status.ToString(),
                        SubjectExamId = se.Id,
                        cand.StudentId,
                        StudentCode = cand.SnapshotStudentCode,
                        StudentFullName = cand.SnapshotStudentFullName,
                        cand.CandidateNumberSbd,
                        PreviousRoomCode = cand.PreviousSessionRoomCode,
                        Reason = fullReason,
                        DetectionSource = detectionSource,
                        RemovedAt = now
                    }),
                    now,
                    idempotencyKey: $"EXAM_CAND_REM_{cand.Id}",
                    correlationId: correlationContext.CorrelationId));

                await auditService.RecordAsync(
                    "EXAM_CANDIDATE_REMOVED_INELIGIBLE",
                    "ExamCandidate",
                    cand.Id.ToString(),
                    beforeState: beforeJson,
                    afterState: afterJson,
                    reason: fullReason,
                    cancellationToken: cancellationToken);

                totalRemoved++;
            }

            se.RecalculateCandidateCounts(seCandidates, now, actorUserName);
        }

        if (totalRemoved > 0)
        {
            await examinationDb.SaveChangesAsync(cancellationToken);
            await notificationDb.SaveChangesAsync(cancellationToken);
        }
        else
        {
            await examinationDb.SaveChangesAsync(cancellationToken);
        }

        string msg = totalRemoved == 0
            ? $"Đã đối soát {totalChecked} thí sinh: 100% thí sinh đang giữ đủ điều kiện dự thi hợp lệ."
            : $"Đã đối soát {totalChecked} thí sinh: tự động loại tại chỗ {totalRemoved} thí sinh mất điều kiện dự thi (giữ nguyên phòng và SBD của toàn bộ thí sinh còn lại).";

        return new CandidateEligibilityReconcileResultDto(totalChecked, totalRemoved, 0, msg);
    }

    private async Task<IReadOnlyList<ExamConflictItemDto>> DetectSessionAndRoomConflictsAsync(
        Guid excludeSubjectExamId,
        DateOnly sessionDate,
        TimeOnly startTime,
        TimeOnly endTime,
        IReadOnlyList<Guid> requestedExamRoomIds,
        IReadOnlyList<Guid> activeCandidateStudentIds,
        IReadOnlyList<Guid> requestedStaffDutyIds,
        CancellationToken cancellationToken)
    {
        var overlappingSessions = await (
            from ses in examinationDb.ExamSessions.AsNoTracking()
            join ex in examinationDb.Exams.AsNoTracking() on ses.ExamId equals ex.Id
            join se in examinationDb.SubjectExams.AsNoTracking() on ses.SubjectExamId equals se.Id
            where ses.SubjectExamId != excludeSubjectExamId
                  && !ex.IsCancelled
                  && ses.SessionDate == sessionDate
                  && ses.StartTime < endTime
                  && startTime < ses.EndTime
            select new
            {
                Session = ses,
                ExamCode = ex.Code,
                se.SubjectId,
                se.ClassId
            })
            .ToListAsync(cancellationToken);

        if (overlappingSessions.Count == 0)
        {
            return [];
        }

        var ovSessionIds = overlappingSessions.Select(x => x.Session.Id).ToList();
        var ovSubjectExamIds = overlappingSessions.Select(x => x.Session.SubjectExamId).ToList();
        var ovSubjectIds = overlappingSessions.Select(x => x.SubjectId).Distinct().ToList();
        var ovClassIds = overlappingSessions.Select(x => x.ClassId).Distinct().ToList();

        var subjectsMap = await academicDb.Subjects.AsNoTracking().IgnoreQueryFilters().Where(s => ovSubjectIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, cancellationToken);
        var classesMap = await personnelDb.Classes.AsNoTracking().IgnoreQueryFilters().Where(c => ovClassIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
        var ovMetaBySessionId = overlappingSessions.ToDictionary(
            x => x.Session.Id,
            x =>
            {
                var subCode = subjectsMap.TryGetValue(x.SubjectId, out var s) ? s.Code : "MH";
                var clsCode = classesMap.TryGetValue(x.ClassId, out var c) ? c.Code : "LOP";
                return $"{x.ExamCode} / {subCode} (Lớp {clsCode}, {x.Session.StartTime:HH:mm}–{x.Session.EndTime:HH:mm})";
            });
        var ovMetaBySubjectExamId = overlappingSessions.ToDictionary(x => x.Session.SubjectExamId, x => ovMetaBySessionId[x.Session.Id]);

        var conflicts = new List<ExamConflictItemDto>();

        // 1. Physical ExamRoom overlap (FR-EX-014)
        if (requestedExamRoomIds.Count > 0)
        {
            var reqRoomSet = requestedExamRoomIds.ToHashSet();
            var conflictingRooms = await examinationDb.SessionRooms
                .AsNoTracking()
                .Where(sr => ovSessionIds.Contains(sr.ExamSessionId) && reqRoomSet.Contains(sr.ExamRoomId))
                .ToListAsync(cancellationToken);

            foreach (var cr in conflictingRooms)
            {
                conflicts.Add(new ExamConflictItemDto(
                    "ROOM_CONFLICT",
                    cr.SnapshotRoomCode,
                    $"Trùng phòng thi '{cr.SnapshotRoomCode}' với ca thi {ovMetaBySessionId[cr.ExamSessionId]} ngày {sessionDate:dd/MM/yyyy}."));
            }
        }

        // 2. Candidate Student overlap across PLATOON & CUSTOM classes (FR-EX-006, FR-EX-014)
        if (activeCandidateStudentIds.Count > 0)
        {
            var reqStuSet = activeCandidateStudentIds.ToHashSet();
            var conflictingCands = await examinationDb.ExamCandidates
                .AsNoTracking()
                .Where(c => ovSubjectExamIds.Contains(c.SubjectExamId)
                            && c.EligibilityStatus == ExamCandidateStatus.EligibleActive
                            && reqStuSet.Contains(c.StudentId))
                .ToListAsync(cancellationToken);

            foreach (var grp in conflictingCands.GroupBy(c => c.SubjectExamId))
            {
                var sampleNames = string.Join(", ", grp.Take(3).Select(c => $"{c.SnapshotStudentCode} ({c.SnapshotStudentFullName})"));
                string suffix = grp.Count() > 3 ? $" và {grp.Count() - 3} thí sinh khác" : string.Empty;
                conflicts.Add(new ExamConflictItemDto(
                    "CANDIDATE_CONFLICT",
                    $"{grp.Count()} thí sinh",
                    $"Trùng lịch thi của {grp.Count()} thí sinh ({sampleNames}{suffix}) với ca thi {ovMetaBySubjectExamId[grp.Key]} ngày {sessionDate:dd/MM/yyyy}."));
            }
        }

        // 3 & 4. Invigilator & Required Oral Lecturer Staff overlap (FR-EX-014)
        if (requestedStaffDutyIds.Count > 0)
        {
            var reqStaffSet = requestedStaffDutyIds.ToHashSet();

            var conflictingInvigs = await examinationDb.InvigilatorAssignments
                .AsNoTracking()
                .Where(ia => ovSessionIds.Contains(ia.ExamSessionId) && ia.IsActive && reqStaffSet.Contains(ia.StaffId))
                .ToListAsync(cancellationToken);

            foreach (var ci in conflictingInvigs)
            {
                conflicts.Add(new ExamConflictItemDto(
                    "STAFF_INVIGILATOR_CONFLICT",
                    $"{ci.SnapshotStaffCode} – {ci.SnapshotStaffFullName}",
                    $"Cán bộ '{ci.SnapshotStaffCode} – {ci.SnapshotStaffFullName}' đang được phân công coi thi tại ca {ovMetaBySessionId[ci.ExamSessionId]} trùng khung giờ ngày {sessionDate:dd/MM/yyyy}."));
            }

            var conflictingOrals = await examinationDb.RequiredLecturerAssignments
                .AsNoTracking()
                .Where(rl => ovSessionIds.Contains(rl.ExamSessionId) && rl.IsActive && reqStaffSet.Contains(rl.StaffId))
                .ToListAsync(cancellationToken);

            foreach (var co in conflictingOrals)
            {
                conflicts.Add(new ExamConflictItemDto(
                    "ORAL_LECTURER_CONFLICT",
                    $"{co.SnapshotStaffCode} – {co.SnapshotLecturerFullName}",
                    $"Giảng viên '{co.SnapshotStaffCode} – {co.SnapshotLecturerFullName}' đang được phân công dự thi vấn đáp tại ca {ovMetaBySessionId[co.ExamSessionId]} trùng khung giờ ngày {sessionDate:dd/MM/yyyy}."));
            }
        }

        return conflicts;
    }

    private static void EnsureZeroBlockingConflicts(IReadOnlyList<ExamConflictItemDto> conflicts)
    {
        if (conflicts.Count == 0)
        {
            return;
        }

        var combined = string.Join(" | ", conflicts.Select(c => c.Message));
        throw new DomainException("EXAM_SCHEDULE_CONFLICT", combined);
    }

    /// <summary>
    /// DEC-ADR-023 #2 (Confirmed Option 2A): Non-blocking advisory cross-check against Slice 3A's ScheduledLessons
    /// on the same date so QLĐT sees clear warnings if a class, room, or oral lecturer also has a planned teaching lesson that day.
    /// </summary>
    private async Task<IReadOnlyList<string>> BuildTimetableAdvisoryWarningsAsync(
        Guid classId,
        string classCode,
        DateOnly sessionDate,
        IReadOnlySet<string> normalizedRoomKeys,
        IReadOnlyList<Guid> oralLecturerIds,
        CancellationToken cancellationToken)
    {
        var activeLessonsOnDate = await (
            from sl in academicDb.ScheduledLessons.AsNoTracking()
            join co in academicDb.CourseOfferings.AsNoTracking() on sl.CourseOfferingId equals co.Id
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            where sl.LessonDate == sessionDate && sl.Status == ScheduledLessonStatus.Scheduled
            select new
            {
                sl.Id,
                sl.ClassId,
                sl.StartPeriod,
                sl.EndPeriod,
                sl.RoomOrLocationName,
                sl.NormalizedLocationKey,
                OfferingCode = co.Code,
                SubjectName = sub.Name
            })
            .ToListAsync(cancellationToken);

        if (activeLessonsOnDate.Count == 0)
        {
            return [];
        }

        var warnings = new List<string>();

        foreach (var clLesson in activeLessonsOnDate.Where(l => l.ClassId == classId))
        {
            warnings.Add(
                $"Lưu ý đối chiếu Thời khóa biểu: Lớp {classCode} đang có lịch học dự kiến môn '{clLesson.SubjectName}' ({clLesson.OfferingCode}, tiết {clLesson.StartPeriod}–{clLesson.EndPeriod} tại {clLesson.RoomOrLocationName}) trong cùng ngày {sessionDate:dd/MM/yyyy}.");
        }

        if (normalizedRoomKeys.Count > 0)
        {
            foreach (var rmLesson in activeLessonsOnDate.Where(l => normalizedRoomKeys.Contains(l.NormalizedLocationKey)))
            {
                warnings.Add(
                    $"Lưu ý đối chiếu Phòng học: Địa điểm '{rmLesson.RoomOrLocationName}' đang có lịch giảng dạy học phần '{rmLesson.OfferingCode}' (tiết {rmLesson.StartPeriod}–{rmLesson.EndPeriod}) trong ngày {sessionDate:dd/MM/yyyy}.");
            }
        }

        if (oralLecturerIds.Count > 0)
        {
            var lessonIds = activeLessonsOnDate.Select(l => l.Id).ToList();
            var lecHits = await academicDb.ScheduledLessonLecturers
                .AsNoTracking()
                .Where(sll => lessonIds.Contains(sll.ScheduledLessonId) && oralLecturerIds.Contains(sll.LecturerId))
                .Select(sll => new { sll.ScheduledLessonId, sll.LecturerId })
                .ToListAsync(cancellationToken);

            if (lecHits.Count > 0)
            {
                warnings.Add(
                    $"Lưu ý đối chiếu Giảng viên: Có giảng viên dự thi vấn đáp cũng đang có tiết giảng dạy dự kiến trên Thời khóa biểu trong ngày {sessionDate:dd/MM/yyyy}.");
            }
        }

        return warnings.Distinct().ToList();
    }

    /// <summary>
    /// Atomically synchronizes SystemRoles.Invigilator (COI_THI) and DataScopeType.SessionRoom on linked non-ADMIN staff accounts
    /// inside the shared cross-DbContext SQL transaction (SRS FR-IAM-006, DEC-ADR-022 #3 &amp; #4, OD-008).
    /// </summary>
    private async Task SyncInvigilatorAccountScopesAsync(
        IReadOnlyCollection<(Guid StaffId, Guid SessionRoomId, string RoomCode, string DisplayLabel)> grantedPairs,
        IReadOnlyCollection<(Guid StaffId, Guid SessionRoomId)> revokedPairs,
        string reason,
        DateTimeOffset now,
        string actorUserName,
        CancellationToken cancellationToken)
    {
        var allStaffIds = grantedPairs.Select(x => x.StaffId)
            .Concat(revokedPairs.Select(x => x.StaffId))
            .Distinct()
            .ToList();

        if (allStaffIds.Count == 0)
        {
            return;
        }

        var staffUsers = await personnelDb.Staff
            .AsNoTracking()
            .Where(s => allStaffIds.Contains(s.Id) && s.UserId != null)
            .Select(s => new { StaffId = s.Id, UserId = s.UserId!.Value })
            .ToListAsync(cancellationToken);

        if (staffUsers.Count == 0)
        {
            return;
        }

        var userIdByStaffId = staffUsers.ToDictionary(x => x.StaffId, x => x.UserId);
        var userIds = staffUsers.Select(x => x.UserId).Distinct().ToList();

        // DEC-ADR-022 #3: QLĐT invigilator scope delegation NEVER mutates accounts holding ADMIN role
        var adminUserIds = (await (
            from ur in identityDb.UserRoles.AsNoTracking()
            join r in identityDb.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where userIds.Contains(ur.UserId) && r.NormalizedName == SystemRoles.SystemAdmin
            select ur.UserId)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        var invigRole = await identityDb.Roles
            .FirstOrDefaultAsync(r => r.NormalizedName == SystemRoles.Invigilator, cancellationToken);

        var existingInvigUserIds = invigRole is null
            ? []
            : (await identityDb.UserRoles
                .AsNoTracking()
                .Where(ur => userIds.Contains(ur.UserId) && ur.RoleId == invigRole.Id)
                .Select(ur => ur.UserId)
                .ToListAsync(cancellationToken))
                .ToHashSet();

        var activeSessionRoomScopes = await identityDb.UserDataScopes
            .Where(s => userIds.Contains(s.UserId) && s.IsActive && s.ScopeType == DataScopeType.SessionRoom)
            .ToListAsync(cancellationToken);

        var grantedSet = grantedPairs
            .Where(g => userIdByStaffId.ContainsKey(g.StaffId))
            .Select(g => (UserId: userIdByStaffId[g.StaffId], g.SessionRoomId))
            .ToHashSet();

        bool anyIdentityChange = false;

        // 1. Revoke scopes that were removed and not immediately re-granted in the same operation
        foreach (var rev in revokedPairs)
        {
            if (!userIdByStaffId.TryGetValue(rev.StaffId, out var uid) || adminUserIds.Contains(uid))
            {
                continue;
            }

            if (grantedSet.Contains((uid, rev.SessionRoomId)))
            {
                continue;
            }

            foreach (var oldScope in activeSessionRoomScopes.Where(s => s.UserId == uid && s.TargetEntityId == rev.SessionRoomId && s.IsActive))
            {
                oldScope.Revoke(now, actorUserName, reason);
                anyIdentityChange = true;
            }
        }

        // 2. Grant COI_THI role (if missing) + SessionRoom scope for newly assigned invigilators
        foreach (var gr in grantedPairs)
        {
            if (!userIdByStaffId.TryGetValue(gr.StaffId, out var uid) || adminUserIds.Contains(uid))
            {
                continue;
            }

            if (invigRole is not null && existingInvigUserIds.Add(uid))
            {
                identityDb.UserRoles.Add(new IdentityUserRole<Guid>
                {
                    UserId = uid,
                    RoleId = invigRole.Id
                });
                anyIdentityChange = true;
            }

            bool alreadyHasScope = activeSessionRoomScopes.Any(s =>
                s.UserId == uid && s.TargetEntityId == gr.SessionRoomId && s.IsActive);

            if (!alreadyHasScope)
            {
                var createdScope = UserDataScope.Grant(
                    uid,
                    DataScopeType.SessionRoom,
                    gr.SessionRoomId,
                    gr.RoomCode,
                    gr.DisplayLabel,
                    now,
                    actorUserName);
                identityDb.UserDataScopes.Add(createdScope);
                activeSessionRoomScopes.Add(createdScope);
                anyIdentityChange = true;
            }
        }

        if (anyIdentityChange)
        {
            await identityDb.SaveChangesAsync(cancellationToken);
        }
    }

    internal static string BuildSessionRoomScopeDisplayLabel(
        string roomCode,
        string subjectCode,
        string classCode,
        DateOnly sessionDate,
        TimeOnly startTime,
        TimeOnly endTime)
        => $"Phòng {roomCode} – {subjectCode} (Lớp {classCode} · {sessionDate:dd/MM/yyyy} {startTime:HH:mm}-{endTime:HH:mm})";

    private sealed record StaffExamVisibilityResult(
        bool CanSeeAllInExam,
        bool RestrictToSpecificSessionRooms,
        HashSet<Guid> VisibleExamIds,
        HashSet<Guid> VisibleSubjectExamIds,
        HashSet<Guid> VisibleSessionRoomIds);

    private async Task<StaffExamVisibilityResult> ResolveStaffExamVisibilityAsync(
        UserDataScopeContext scope,
        Guid? semesterIdFilter,
        Guid? facultyIdFilter,
        CancellationToken cancellationToken)
    {
        bool isQldtManager = currentUser.HasPermission(PermissionCatalog.Examination.ManageExams)
                             || (currentUser.Roles.Contains(SystemRoles.AcademicAffairs) && scope.HasInstitutionWideAcademicManage);

        bool isInstitutionReader = isQldtManager
                                   || (currentUser.Roles.Contains(SystemRoles.BoardOfDirectors) && scope.HasInstitutionWideAcademicRead)
                                   || (currentUser.Roles.Contains(SystemRoles.StudentAffairs) && scope.HasInstitutionWideStudentManage);

        var examsQuery = examinationDb.Exams.AsNoTracking();
        if (!isQldtManager)
        {
            // Non-QLĐT roles only see published / in-progress / completed / locked non-cancelled exams (FR-EX-001, Section 5.12)
            examsQuery = examsQuery.Where(e => !e.IsCancelled && e.Status != ExamStatus.Draft);
        }

        if (semesterIdFilter.HasValue)
        {
            var semId = semesterIdFilter.Value;
            examsQuery = examsQuery.Where(e => e.SemesterId == semId);
        }

        var candidateExamIds = await examsQuery.Select(e => e.Id).ToListAsync(cancellationToken);
        if (candidateExamIds.Count == 0)
        {
            return new StaffExamVisibilityResult(false, false, [], [], []);
        }

        if (isInstitutionReader && !facultyIdFilter.HasValue)
        {
            return new StaffExamVisibilityResult(true, false, candidateExamIds.ToHashSet(), [], []);
        }

        var subjectExamsQuery = examinationDb.SubjectExams
            .AsNoTracking()
            .Where(se => candidateExamIds.Contains(se.ExamId));

        if (facultyIdFilter.HasValue)
        {
            var facFilter = facultyIdFilter.Value;
            subjectExamsQuery = subjectExamsQuery.Where(se => se.FacultyId == facFilter);
        }

        if (isInstitutionReader)
        {
            var facFilteredSe = await subjectExamsQuery.Select(se => new { se.Id, se.ExamId }).ToListAsync(cancellationToken);
            return new StaffExamVisibilityResult(
                false,
                false,
                facFilteredSe.Select(x => x.ExamId).ToHashSet(),
                facFilteredSe.Select(x => x.Id).ToHashSet(),
                []);
        }

        var allowedFacultyIds = currentUser.Roles.Contains(SystemRoles.Faculty) ? scope.FacultyIds.ToHashSet() : [];
        var allowedClassIds = currentUser.Roles.Contains(SystemRoles.HomeroomTeacher) ? scope.HomeroomClassIds.ToHashSet() : [];
        var allowedOfferingIds = currentUser.Roles.Contains(SystemRoles.Lecturer) ? scope.AssignedCourseOfferingIds.ToHashSet() : [];
        var allowedSessionRoomIds = currentUser.Roles.Contains(SystemRoles.Invigilator) ? scope.InvigilatorSessionRoomIds.ToHashSet() : [];

        if (currentUser.UserId.HasValue)
        {
            var uid = currentUser.UserId.Value;
            var now = clock.BusinessNow;
            var myStaffId = await ResolveCurrentStaffIdAsync(uid, scope, cancellationToken);

            if (currentUser.Roles.Contains(SystemRoles.HomeroomTeacher) && myStaffId.HasValue)
            {
                var hrClasses = await personnelDb.HomeroomAssignments
                    .AsNoTracking()
                    .Where(h => h.StaffId == myStaffId.Value && h.StartAt <= now && h.EndAt == null)
                    .Select(h => h.ClassId)
                    .ToListAsync(cancellationToken);
                foreach (var cid in hrClasses)
                {
                    allowedClassIds.Add(cid);
                }
            }

            if (currentUser.Roles.Contains(SystemRoles.Lecturer) && myStaffId.HasValue)
            {
                var lecId = await personnelDb.Lecturers
                    .AsNoTracking()
                    .Where(l => l.StaffId == myStaffId.Value && l.IsActive)
                    .Select(l => (Guid?)l.Id)
                    .FirstOrDefaultAsync(cancellationToken);

                if (lecId.HasValue)
                {
                    var taughtOfferings = await academicDb.CourseOfferingLecturers
                        .AsNoTracking()
                        .Where(cl => cl.LecturerId == lecId.Value && cl.IsActive)
                        .Select(cl => cl.CourseOfferingId)
                        .ToListAsync(cancellationToken);
                    foreach (var oid in taughtOfferings)
                    {
                        allowedOfferingIds.Add(oid);
                    }
                }

                var oralRooms = await examinationDb.RequiredLecturerAssignments
                    .AsNoTracking()
                    .Where(rl => rl.StaffId == myStaffId.Value && rl.IsActive)
                    .Select(rl => rl.SessionRoomId)
                    .ToListAsync(cancellationToken);
                foreach (var srid in oralRooms)
                {
                    allowedSessionRoomIds.Add(srid);
                }
            }

            if (currentUser.Roles.Contains(SystemRoles.Invigilator) && myStaffId.HasValue)
            {
                var invigRooms = await examinationDb.InvigilatorAssignments
                    .AsNoTracking()
                    .Where(ia => ia.StaffId == myStaffId.Value && ia.IsActive)
                    .Select(ia => ia.SessionRoomId)
                    .ToListAsync(cancellationToken);
                foreach (var srid in invigRooms)
                {
                    allowedSessionRoomIds.Add(srid);
                }
            }
        }

        var allSe = await subjectExamsQuery
            .Select(se => new { se.Id, se.ExamId, se.FacultyId, se.ClassId, se.CourseOfferingId })
            .ToListAsync(cancellationToken);

        // SubjectExams visible as a whole (Faculty / Homeroom / Teaching Lecturer)
        var wholeVisibleSeIds = allSe
            .Where(se => allowedFacultyIds.Contains(se.FacultyId)
                         || allowedClassIds.Contains(se.ClassId)
                         || allowedOfferingIds.Contains(se.CourseOfferingId))
            .Select(se => se.Id)
            .ToHashSet();

        // SessionRooms visible via Invigilator / Oral Lecturer assignment
        var roomLinkedSeIds = allowedSessionRoomIds.Count == 0
            ? []
            : await examinationDb.SessionRooms
                .AsNoTracking()
                .Where(sr => allowedSessionRoomIds.Contains(sr.Id))
                .Select(sr => new { sr.Id, sr.SubjectExamId })
                .ToListAsync(cancellationToken);

        var visibleSeIds = wholeVisibleSeIds.Concat(roomLinkedSeIds.Select(x => x.SubjectExamId)).ToHashSet();
        var visibleExamIds = allSe.Where(se => visibleSeIds.Contains(se.Id)).Select(se => se.ExamId).ToHashSet();

        // Restrict room-level view ONLY when the actor has zero whole-SubjectExam visibility (e.g. pure COI_THI invigilator!)
        bool restrictRoomsOnly = wholeVisibleSeIds.Count == 0 && allowedSessionRoomIds.Count > 0;
        return new StaffExamVisibilityResult(false, restrictRoomsOnly, visibleExamIds, visibleSeIds, allowedSessionRoomIds);
    }

    private bool IsStudentOnlyViewer(UserDataScopeContext scope)
    {
        bool hasAnyStaffExamRole =
            currentUser.Roles.Contains(SystemRoles.BoardOfDirectors)
            || currentUser.Roles.Contains(SystemRoles.AcademicAffairs)
            || currentUser.Roles.Contains(SystemRoles.StudentAffairs)
            || currentUser.Roles.Contains(SystemRoles.Faculty)
            || currentUser.Roles.Contains(SystemRoles.HomeroomTeacher)
            || currentUser.Roles.Contains(SystemRoles.Lecturer)
            || currentUser.Roles.Contains(SystemRoles.Invigilator);

        if (hasAnyStaffExamRole)
        {
            return false;
        }

        return currentUser.Roles.Contains(SystemRoles.Student) || scope.SelfStudentId.HasValue;
    }

    private bool IsInvigilatorOnlyViewer() =>
        currentUser.Roles.Contains(SystemRoles.Invigilator)
        && !currentUser.Roles.Contains(SystemRoles.AcademicAffairs)
        && !currentUser.Roles.Contains(SystemRoles.BoardOfDirectors)
        && !currentUser.Roles.Contains(SystemRoles.StudentAffairs)
        && !currentUser.Roles.Contains(SystemRoles.Faculty)
        && !currentUser.Roles.Contains(SystemRoles.HomeroomTeacher)
        && !currentUser.Roles.Contains(SystemRoles.Lecturer);

    /// <summary>
    /// Commit a4458fe convention: look up the Student profile linked directly to UserId FIRST, then fall back to DataScope.
    /// </summary>
    private async Task<Guid?> ResolveCurrentStudentIdAsync(
        Guid actorUserId,
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        var linkedStudentId = await personnelDb.Students
            .AsNoTracking()
            .Where(st => st.UserId == actorUserId)
            .Select(st => (Guid?)st.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return linkedStudentId ?? scope.SelfStudentId;
    }

    /// <summary>
    /// Commit a4458fe convention: look up the active Staff profile linked directly to UserId FIRST, then fall back to DataScope.
    /// </summary>
    private async Task<Guid?> ResolveCurrentStaffIdAsync(
        Guid actorUserId,
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        var linkedStaffId = await personnelDb.Staff
            .AsNoTracking()
            .Where(s => s.UserId == actorUserId && s.IsActive)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return linkedStaffId ?? scope.SelfStaffId;
    }

    private async Task<int> LoadRequiredInvigilatorsPerRoomAsync(CancellationToken cancellationToken)
    {
        try
        {
            var cfg = await auditDb.BusinessConfigurations
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Key == "Examination.AttemptLimits", cancellationToken);

            if (cfg is not null)
            {
                using var doc = JsonDocument.Parse(cfg.ValueJson);
                if (doc.RootElement.TryGetProperty("invigilatorsPerRoom", out var prop)
                    && prop.TryGetInt32(out var count)
                    && count == InvigilatorAssignment.DefaultRequiredInvigilatorsPerRoom)
                {
                    return count;
                }
            }
        }
        catch
        {
            // Fallback to confirmed SRS default (2 invigilators per room)
        }

        return InvigilatorAssignment.DefaultRequiredInvigilatorsPerRoom;
    }

    private async Task<decimal> LoadMinRequiredBpAsync(CancellationToken cancellationToken)
    {
        try
        {
            var cfg = await auditDb.BusinessConfigurations
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Key == ExamEligibilityPolicyOptions.BusinessConfigurationKey, cancellationToken);

            if (cfg is not null)
            {
                using var doc = JsonDocument.Parse(cfg.ValueJson);
                if (doc.RootElement.TryGetProperty("minComponentScoreBp", out var prop)
                    && prop.TryGetDecimal(out var minBp)
                    && minBp >= 0m)
                {
                    return minBp;
                }
            }
        }
        catch
        {
            // Fallback to confirmed SRS default (5.0m)
        }

        return 5.0m;
    }

    private Guid RequireActorUserId()
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            throw new UnauthorizedAppException();
        }

        return currentUser.UserId.Value;
    }
}
