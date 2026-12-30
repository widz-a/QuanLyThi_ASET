using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Grade;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Grade;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Notification;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Grade;

public sealed class ComponentGradeService(
    GradeDbContext gradeDb,
    AcademicDbContext academicDb,
    PersonnelDbContext personnelDb,
    NotificationDbContext notificationDb,
    ICurrentUserService currentUser,
    IDataScopeService dataScopeService,
    IBusinessClock clock,
    IAuditService auditService,
    ICorrelationContext correlationContext) : IComponentGradeService
{
    private const string DefaultInstitutionName = "HỌC VIỆN KỸ THUẬT VÀ CÔNG NGHỆ AN NINH";

    // =========================================================================
    // 1. OVERVIEW, LECTURER CANDIDATE OFFERINGS & STUDENT SELF-VIEW (FR-GR-022)
    // =========================================================================

    public async Task<ComponentGradeOverviewKpiDto> GetOverviewAsync(
        Guid? semesterIdFilter,
        Guid? facultyIdFilter,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (IsStudentOnlyViewer(scope))
        {
            var myGrades = await GetMyStudentConfirmedComponentGradesAsync(semesterIdFilter, cancellationToken);
            return new ComponentGradeOverviewKpiDto(
                IsStudentSelfView: true,
                TotalSheetsOrOfferingsCount: myGrades.Count,
                DraftOrReturnedSheetsCount: 0,
                PendingFacultyConfirmCount: 0,
                FacultyConfirmedSheetsCount: myGrades.Count,
                OpenCorrectionRequestsCount: 0,
                PendingQldtReopenRequestsCount: 0,
                ConfirmedEligibleBpStudentsCount: myGrades.Count(g => g.IsBpEligible == true),
                ConfirmedIneligibleBpStudentsCount: myGrades.Count(g => g.IsBpEligible == false));
        }

        var scopedOfferingIds = await ResolveScopedCourseOfferingIdsForStaffReadAsync(
            semesterIdFilter,
            facultyIdFilter,
            classIdFilter: null,
            courseOfferingIdFilter: null,
            cancellationToken);

        if (scopedOfferingIds.Count == 0)
        {
            return new ComponentGradeOverviewKpiDto(false, 0, 0, 0, 0, 0, 0, 0, 0);
        }

        var sheets = await gradeDb.GradeSheets
            .AsNoTracking()
            .Where(s => scopedOfferingIds.Contains(s.CourseOfferingId))
            .Select(s => new
            {
                s.Id,
                s.ComponentStatus,
                s.EligibleBpCount,
                s.IneligibleBpCount
            })
            .ToListAsync(cancellationToken);

        var sheetIds = sheets.Select(s => s.Id).ToList();
        var openRequests = sheetIds.Count == 0
            ? []
            : await gradeDb.GradeCorrectionRequests
                .AsNoTracking()
                .Where(r => sheetIds.Contains(r.GradeSheetId)
                            && (r.Status == GradeCorrectionRequestStatus.PendingFacultyReview
                                || r.Status == GradeCorrectionRequestStatus.PendingQldtReopen
                                || r.Status == GradeCorrectionRequestStatus.ReopenedForLecturerEdit
                                || r.Status == GradeCorrectionRequestStatus.ResubmittedToFaculty))
                .Select(r => r.Status)
                .ToListAsync(cancellationToken);

        var confirmedEntriesCounts = sheetIds.Count == 0
            ? []
            : await gradeDb.GradeEntries
                .AsNoTracking()
                .Where(e => sheetIds.Contains(e.GradeSheetId) && e.IsActiveInRoster && e.IsFacultyConfirmed)
                .GroupBy(e => e.IsBpEligible)
                .Select(g => new { IsEligible = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

        int confirmedEligible = confirmedEntriesCounts.Where(x => x.IsEligible == true).Sum(x => x.Count);
        int confirmedIneligible = confirmedEntriesCounts.Where(x => x.IsEligible == false).Sum(x => x.Count);

        return new ComponentGradeOverviewKpiDto(
            IsStudentSelfView: false,
            TotalSheetsOrOfferingsCount: sheets.Count,
            DraftOrReturnedSheetsCount: sheets.Count(s => s.ComponentStatus is ComponentGradeSheetStatus.Draft
                or ComponentGradeSheetStatus.FacultyReturned
                or ComponentGradeSheetStatus.PartiallyReopenedForCorrection),
            PendingFacultyConfirmCount: sheets.Count(s => s.ComponentStatus == ComponentGradeSheetStatus.SubmittedToFaculty),
            FacultyConfirmedSheetsCount: sheets.Count(s => s.ComponentStatus == ComponentGradeSheetStatus.FacultyConfirmed),
            OpenCorrectionRequestsCount: openRequests.Count,
            PendingQldtReopenRequestsCount: openRequests.Count(st => st == GradeCorrectionRequestStatus.PendingQldtReopen),
            ConfirmedEligibleBpStudentsCount: confirmedEligible,
            ConfirmedIneligibleBpStudentsCount: confirmedIneligible);
    }

    public async Task<IReadOnlyList<GradeCourseCandidateOptionDto>> GetLecturerAssignedOfferingsAsync(
        Guid? semesterIdFilter,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var lecturerId = await ResolveCurrentUserActiveLecturerIdAsync(actorId, cancellationToken);
        if (!lecturerId.HasValue)
        {
            return [];
        }

        // DEC-ADR-019 #3 (2B): Both Main and Supporting active assigned lecturers have equal component grade authority!
        var assignments = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => l.LecturerId == lecturerId.Value && l.IsActive)
            .ToListAsync(cancellationToken);

        if (assignments.Count == 0)
        {
            return [];
        }

        var roleByOffering = assignments
            .GroupBy(a => a.CourseOfferingId)
            .ToDictionary(
                g => g.Key,
                g => g.Any(x => x.Role == LecturerAssignmentRole.Main) ? LecturerAssignmentRole.Main : LecturerAssignmentRole.Supporting);

        var assignedOfferingIds = roleByOffering.Keys.ToList();

        var offeringsQuery =
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            join sem in academicDb.Semesters.AsNoTracking() on co.SemesterId equals sem.Id
            where assignedOfferingIds.Contains(co.Id)
                  && co.Status != CourseOfferingStatus.Draft
                  && co.Status != CourseOfferingStatus.Closed
            select new { Offering = co, Subject = sub, Semester = sem };

        if (semesterIdFilter.HasValue)
        {
            offeringsQuery = offeringsQuery.Where(x => x.Offering.SemesterId == semesterIdFilter.Value);
        }

        var rows = await offeringsQuery
            .OrderByDescending(x => x.Semester.StartDate)
            .ThenBy(x => x.Offering.Code)
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
        {
            return [];
        }

        var offeringIds = rows.Select(r => r.Offering.Id).ToList();
        var classIds = rows.Select(r => r.Offering.ClassId).Distinct().ToList();
        var facultyIds = rows.Select(r => r.Subject.FacultyId).Distinct().ToList();

        var classesMap = await personnelDb.Classes
            .AsNoTracking()
            .Where(c => classIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var facultiesMap = await personnelDb.Faculties
            .AsNoTracking()
            .Where(f => facultyIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        var rosterCounts = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => offeringIds.Contains(s.CourseOfferingId) && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .GroupBy(s => s.CourseOfferingId)
            .Select(g => new { CourseOfferingId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseOfferingId, x => x.Count, cancellationToken);

        var existingSheets = await gradeDb.GradeSheets
            .AsNoTracking()
            .Where(s => offeringIds.Contains(s.CourseOfferingId))
            .ToDictionaryAsync(s => s.CourseOfferingId, cancellationToken);

        return rows.Select(r =>
        {
            classesMap.TryGetValue(r.Offering.ClassId, out var cls);
            facultiesMap.TryGetValue(r.Subject.FacultyId, out var fac);
            existingSheets.TryGetValue(r.Offering.Id, out var sheet);
            var myRole = roleByOffering[r.Offering.Id];
            int count = rosterCounts.GetValueOrDefault(r.Offering.Id, 0);
            var roleLabel = myRole == LecturerAssignmentRole.Main ? "GV chính" : "GV hỗ trợ";
            var statusLabel = sheet is null ? "Chưa mở bảng điểm" : sheet.ComponentStatus.ToVietnamese();
            var classCode = cls?.Code ?? "—";

            return new GradeCourseCandidateOptionDto(
                CourseOfferingId: r.Offering.Id,
                CourseOfferingCode: r.Offering.Code,
                SubjectCode: r.Subject.Code,
                SubjectName: r.Subject.Name,
                SemesterCode: r.Semester.Code,
                SemesterName: r.Semester.Name,
                FacultyName: fac?.Name ?? "—",
                ClassCode: classCode,
                ClassName: cls?.Name ?? "—",
                ClassType: cls?.Type ?? ClassType.Platoon,
                HasPractice: r.Offering.HasPractice,
                MyAssignmentRole: myRole,
                ActiveStudentsCount: count,
                ExistingGradeSheetId: sheet?.Id,
                CurrentStatus: sheet?.ComponentStatus,
                DisplayLabel: $"{r.Offering.Code} – {r.Subject.Name} (Lớp {classCode} · {roleLabel} · {count} HV · {statusLabel})");
        }).ToList();
    }

    public async Task<IReadOnlyList<StudentSelfComponentGradeItemDto>> GetMyStudentConfirmedComponentGradesAsync(
        Guid? semesterIdFilter,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);

        var linkedStudentId = await personnelDb.Students
            .AsNoTracking()
            .Where(st => st.UserId == actorId)
            .Select(st => (Guid?)st.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var selfStudentId = linkedStudentId ?? scope.SelfStudentId;

        if (!selfStudentId.HasValue)
        {
            return [];
        }

        // DEC-ADR-019 #4 (3A, FR-GR-022): Students ONLY see their own component grades after Faculty confirmation (entry.IsFacultyConfirmed == true)!
        var entriesQuery =
            from e in gradeDb.GradeEntries.AsNoTracking()
            join sh in gradeDb.GradeSheets.AsNoTracking() on e.GradeSheetId equals sh.Id
            where e.StudentId == selfStudentId.Value
                  && e.IsActiveInRoster
                  && e.IsFacultyConfirmed
            select new
            {
                Sheet = sh,
                Entry = e
            };

        if (semesterIdFilter.HasValue)
        {
            entriesQuery = entriesQuery.Where(x => x.Sheet.SemesterId == semesterIdFilter.Value);
        }

        var confirmedRows = await entriesQuery.ToListAsync(cancellationToken);
        if (confirmedRows.Count == 0)
        {
            return [];
        }

        var offeringIds = confirmedRows.Select(x => x.Sheet.CourseOfferingId).Distinct().ToList();
        var offeringsMeta = await (
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            join sem in academicDb.Semesters.AsNoTracking() on co.SemesterId equals sem.Id
            where offeringIds.Contains(co.Id)
            select new
            {
                co.Id,
                OfferingCode = co.Code,
                SubjectCode = sub.Code,
                SubjectName = sub.Name,
                sub.FacultyId,
                SemesterCode = sem.Code,
                SemesterName = sem.Name,
                sem.StartDate
            })
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var facultyIds = offeringsMeta.Values.Select(v => v.FacultyId).Distinct().ToList();
        var facultiesMap = await personnelDb.Faculties
            .AsNoTracking()
            .Where(f => facultyIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, f => f.Name, cancellationToken);

        return confirmedRows
            .OrderByDescending(x => offeringsMeta.TryGetValue(x.Sheet.CourseOfferingId, out var m) ? m.StartDate : DateOnly.MinValue)
            .ThenBy(x => offeringsMeta.TryGetValue(x.Sheet.CourseOfferingId, out var m) ? m.SubjectCode : string.Empty)
            .Select(x =>
            {
                offeringsMeta.TryGetValue(x.Sheet.CourseOfferingId, out var meta);
                var facName = meta is not null && facultiesMap.TryGetValue(meta.FacultyId, out var fn) ? fn : "—";

                return new StudentSelfComponentGradeItemDto(
                    CourseOfferingId: x.Sheet.CourseOfferingId,
                    CourseOfferingCode: meta?.OfferingCode ?? "—",
                    SemesterCode: meta?.SemesterCode ?? "—",
                    SemesterName: meta?.SemesterName ?? "—",
                    SubjectCode: meta?.SubjectCode ?? "—",
                    SubjectName: meta?.SubjectName ?? "—",
                    FacultyName: facName,
                    ClassCode: x.Entry.SnapshotClassCode,
                    HasPractice: x.Sheet.HasPractice,
                    RegularScore: x.Entry.RegularScore,
                    PracticeScore: x.Entry.PracticeScore,
                    MidtermScore: x.Entry.MidtermScore,
                    RoundedBp: x.Entry.RoundedBp,
                    IsBpEligible: x.Entry.IsBpEligible,
                    EntryNote: x.Entry.EntryNote,
                    FacultyConfirmedAt: x.Entry.FacultyConfirmedAt);
            })
            .ToList();
    }

    // =========================================================================
    // 2. PAGED GRADE SHEETS, SHEET DETAIL & CORRECTION REQUESTS QUERIES
    // =========================================================================

    public async Task<PagedResult<ComponentGradeSheetListItemDto>> GetGradeSheetsPagedAsync(
        GetComponentGradeSheetsPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (IsStudentOnlyViewer(scope))
        {
            throw new ForbiddenAccessException(
                "Tài khoản Học viên chỉ được phép tra cứu điểm thành phần đã xác nhận của chính mình (FR-GR-022).");
        }

        var scopedOfferingIds = await ResolveScopedCourseOfferingIdsForStaffReadAsync(
            query.SemesterIdFilter,
            query.FacultyIdFilter,
            query.ClassIdFilter,
            query.CourseOfferingIdFilter,
            cancellationToken);

        if (scopedOfferingIds.Count == 0)
        {
            return new PagedResult<ComponentGradeSheetListItemDto>([], 0, query.NormalizedPageIndex, query.NormalizedPageSize);
        }

        var dbQuery = gradeDb.GradeSheets
            .AsNoTracking()
            .Where(s => scopedOfferingIds.Contains(s.CourseOfferingId));

        if (query.StatusFilter.HasValue)
        {
            dbQuery = dbQuery.Where(s => s.ComponentStatus == query.StatusFilter.Value);
        }

        if (query.OnlyWithOpenCorrectionRequest)
        {
            dbQuery = dbQuery.Where(s => gradeDb.GradeCorrectionRequests.Any(r =>
                r.GradeSheetId == s.Id
                && (r.Status == GradeCorrectionRequestStatus.PendingFacultyReview
                    || r.Status == GradeCorrectionRequestStatus.PendingQldtReopen
                    || r.Status == GradeCorrectionRequestStatus.ReopenedForLecturerEdit
                    || r.Status == GradeCorrectionRequestStatus.ResubmittedToFaculty)));
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            var matchingOfferingIds = await (
                from co in academicDb.CourseOfferings.AsNoTracking()
                join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
                where scopedOfferingIds.Contains(co.Id)
                      && (co.Code.Contains(term) || sub.Code.Contains(term) || sub.Name.Contains(term))
                select co.Id)
                .ToListAsync(cancellationToken);

            var matchingClassIds = await personnelDb.Classes
                .AsNoTracking()
                .Where(c => c.Code.Contains(term) || c.Name.Contains(term))
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            dbQuery = dbQuery.Where(s =>
                s.Code.Contains(term)
                || matchingOfferingIds.Contains(s.CourseOfferingId)
                || matchingClassIds.Contains(s.ClassId));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var sheets = await dbQuery
            .OrderByDescending(s => s.ComponentStatus == ComponentGradeSheetStatus.SubmittedToFaculty)
            .ThenByDescending(s => s.UpdatedAt ?? s.CreatedAt)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        var dtos = await BuildSheetListItemDtosAsync(sheets, scope, cancellationToken);
        return new PagedResult<ComponentGradeSheetListItemDto>(dtos, totalCount, query.NormalizedPageIndex, query.NormalizedPageSize);
    }

    public async Task<ComponentGradeSheetDetailDto> GetGradeSheetDetailAsync(
        Guid gradeSheetId,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (IsStudentOnlyViewer(scope))
        {
            throw new ForbiddenAccessException(
                "Tài khoản Học viên chỉ được phép tra cứu điểm thành phần của cá nhân mình, không xem bảng điểm toàn lớp (FR-GR-022).");
        }

        var sheet = await GetSheetWithinStaffReadScopeAsync(gradeSheetId, asTracking: false, cancellationToken);
        var admin = await LoadOfferingAdministrativeContextAsync(sheet.CourseOfferingId, cancellationToken);

        var entries = await gradeDb.GradeEntries
            .AsNoTracking()
            .Where(e => e.GradeSheetId == sheet.Id && e.IsActiveInRoster)
            .OrderBy(e => e.RosterOrderNumber)
            .ThenBy(e => e.SnapshotStudentCode)
            .ToListAsync(cancellationToken);

        var requests = await gradeDb.GradeCorrectionRequests
            .AsNoTracking()
            .Where(r => r.GradeSheetId == sheet.Id)
            .OrderByDescending(r => r.RequestedAt)
            .ToListAsync(cancellationToken);

        var requestIds = requests.Select(r => r.Id).ToList();
        var requestItems = requestIds.Count == 0
            ? []
            : await gradeDb.GradeCorrectionRequestItems
                .AsNoTracking()
                .Where(i => requestIds.Contains(i.GradeCorrectionRequestId))
                .OrderBy(i => i.SnapshotStudentCode)
                .ToListAsync(cancellationToken);
        var itemsByRequest = requestItems.ToLookup(i => i.GradeCorrectionRequestId);

        var histories = await gradeDb.GradeChangeHistories
            .AsNoTracking()
            .Where(h => h.GradeSheetId == sheet.Id)
            .OrderByDescending(h => h.ChangedAt)
            .Take(200)
            .ToListAsync(cancellationToken);

        bool isAssignedLecturer = await IsCurrentUserAssignedLecturerForOfferingAsync(sheet.CourseOfferingId, cancellationToken);
        bool canFacultyAct = CanCurrentUserConfirmFaculty(sheet.FacultyId, scope);
        bool canQldtReopen = currentUser.HasPermission(PermissionCatalog.Grades.LockOrUnlockGradeSheet);
        bool hasAnyOpenRequest = requests.Any(r => r.IsOpenActiveRequest);

        bool canEditScores = isAssignedLecturer && sheet.IsEditableByLecturer;
        bool canSubmitToFaculty = isAssignedLecturer
                                  && sheet.IsEditableByLecturer
                                  && entries.Count > 0
                                  && entries.All(e => e.HasAllRequiredComponentScores(sheet.HasPractice) && e.RoundedBp.HasValue);

        bool canRequestCorrection = isAssignedLecturer
                                    && sheet.ComponentStatus == ComponentGradeSheetStatus.FacultyConfirmed
                                    && !sheet.IsFinalSheetLockedAndPublished
                                    && !hasAnyOpenRequest;

        return new ComponentGradeSheetDetailDto(
            Id: sheet.Id,
            Code: sheet.Code,
            CourseOfferingId: sheet.CourseOfferingId,
            CourseOfferingCode: admin.CourseOfferingCode,
            AcademicYearCode: admin.AcademicYearCode,
            AcademicYearName: admin.AcademicYearName,
            SemesterCode: admin.SemesterCode,
            SemesterName: admin.SemesterName,
            FacultyId: sheet.FacultyId,
            FacultyCode: admin.FacultyCode,
            FacultyName: admin.FacultyName,
            SubjectCode: admin.SubjectCode,
            SubjectName: admin.SubjectName,
            ClassId: sheet.ClassId,
            ClassCode: admin.ClassCode,
            ClassName: admin.ClassName,
            ClassType: admin.ClassType,
            HasPractice: sheet.HasPractice,
            MainLecturerName: admin.MainLecturerName,
            SupportingLecturerNames: admin.SupportingLecturerNames,
            ComponentStatus: sheet.ComponentStatus,
            ConfirmationVersion: sheet.ConfirmationVersion,
            TotalStudentsCount: sheet.TotalStudentsCount,
            CompletedBpCount: sheet.CompletedBpCount,
            EligibleBpCount: sheet.EligibleBpCount,
            IneligibleBpCount: sheet.IneligibleBpCount,
            LastSubmittedByFullName: sheet.LastSubmittedByFullName,
            LastSubmittedAt: sheet.LastSubmittedAt,
            SubmissionNote: sheet.SubmissionNote,
            LastReturnedByFullName: sheet.LastReturnedByFullName,
            LastReturnedAt: sheet.LastReturnedAt,
            ReturnReason: sheet.ReturnReason,
            FacultyConfirmedByFullName: sheet.FacultyConfirmedByFullName,
            FacultyConfirmedAt: sheet.FacultyConfirmedAt,
            FacultyConfirmationNote: sheet.FacultyConfirmationNote,
            CanCurrentUserEditScores: canEditScores,
            CanCurrentUserSubmitToFaculty: canSubmitToFaculty,
            CanCurrentUserConfirmOrReturnFaculty: canFacultyAct && sheet.ComponentStatus == ComponentGradeSheetStatus.SubmittedToFaculty,
            CanCurrentUserRequestCorrection: canRequestCorrection,
            Entries: entries.Select(e => new ComponentGradeEntryDto(
                Id: e.Id,
                GradeSheetId: e.GradeSheetId,
                StudentId: e.StudentId,
                RosterOrderNumber: e.RosterOrderNumber,
                StudentCode: e.SnapshotStudentCode,
                StudentFullName: e.SnapshotStudentFullName,
                SnapshotClassCode: e.SnapshotClassCode,
                IsActiveInRoster: e.IsActiveInRoster,
                RegularScore: e.RegularScore,
                PracticeScore: e.PracticeScore,
                MidtermScore: e.MidtermScore,
                RoundedBp: e.RoundedBp,
                IsBpEligible: e.IsBpEligible,
                EntryNote: e.EntryNote,
                IsFacultyConfirmed: e.IsFacultyConfirmed,
                FacultyConfirmedAt: e.FacultyConfirmedAt,
                IsUnlockedForCorrection: e.IsUnlockedForCorrection,
                ActiveCorrectionRequestId: e.ActiveCorrectionRequestId,
                LastEnteredByFullName: e.LastEnteredByFullName,
                LastEnteredAt: e.LastEnteredAt,
                CanCurrentUserEditRow: isAssignedLecturer && e.CanLecturerEditRow(sheet.ComponentStatus, sheet.IsFinalSheetLockedAndPublished)))
                .ToList(),
            CorrectionRequests: requests.Select(r => MapCorrectionRequestDto(
                r,
                sheet.Code,
                admin.CourseOfferingCode,
                admin.SubjectCode,
                admin.SubjectName,
                admin.ClassCode,
                admin.FacultyName,
                sheet.HasPractice,
                itemsByRequest[r.Id].ToList(),
                canFacultyAct,
                canQldtReopen)).ToList(),
            ChangeHistories: histories.Select(h => new GradeChangeHistoryItemDto(
                Id: h.Id,
                GradeEntryId: h.GradeEntryId,
                StudentId: h.StudentId,
                StudentCode: h.SnapshotStudentCode,
                StudentFullName: h.SnapshotStudentFullName,
                ComponentType: h.ComponentType,
                OldScore: h.OldScore,
                NewScore: h.NewScore,
                GradeCorrectionRequestId: h.GradeCorrectionRequestId,
                ChangedByUserName: h.ChangedByUserName,
                ChangedByFullName: h.ChangedByFullName,
                Reason: h.Reason,
                ChangedAt: h.ChangedAt)).ToList());
    }

    public async Task<PagedResult<GradeCorrectionRequestDto>> GetCorrectionRequestsPagedAsync(
        GetGradeCorrectionRequestsPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (IsStudentOnlyViewer(scope))
        {
            throw new ForbiddenAccessException("Học viên không có quyền truy cập danh sách phiếu yêu cầu sửa điểm nội bộ.");
        }

        var scopedOfferingIds = await ResolveScopedCourseOfferingIdsForStaffReadAsync(
            query.SemesterIdFilter,
            query.FacultyIdFilter,
            classIdFilter: null,
            courseOfferingIdFilter: null,
            cancellationToken);

        if (scopedOfferingIds.Count == 0)
        {
            return new PagedResult<GradeCorrectionRequestDto>([], 0, query.NormalizedPageIndex, query.NormalizedPageSize);
        }

        var dbQuery = gradeDb.GradeCorrectionRequests
            .AsNoTracking()
            .Where(r => scopedOfferingIds.Contains(r.CourseOfferingId));

        if (query.StatusFilter.HasValue)
        {
            dbQuery = dbQuery.Where(r => r.Status == query.StatusFilter.Value);
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);
        var requests = await dbQuery
            .OrderByDescending(r => r.RequestedAt)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        if (requests.Count == 0)
        {
            return new PagedResult<GradeCorrectionRequestDto>([], totalCount, query.NormalizedPageIndex, query.NormalizedPageSize);
        }

        var requestIds = requests.Select(r => r.Id).ToList();
        var sheetIds = requests.Select(r => r.GradeSheetId).Distinct().ToList();
        var offeringIds = requests.Select(r => r.CourseOfferingId).Distinct().ToList();

        var items = await gradeDb.GradeCorrectionRequestItems
            .AsNoTracking()
            .Where(i => requestIds.Contains(i.GradeCorrectionRequestId))
            .ToListAsync(cancellationToken);
        var itemsLookup = items.ToLookup(i => i.GradeCorrectionRequestId);

        var sheetsMap = await gradeDb.GradeSheets
            .AsNoTracking()
            .Where(s => sheetIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var offeringsMeta = await (
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            where offeringIds.Contains(co.Id)
            select new { co.Id, OfferingCode = co.Code, co.ClassId, SubjectCode = sub.Code, SubjectName = sub.Name, sub.FacultyId })
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var classIds = offeringsMeta.Values.Select(x => x.ClassId).Distinct().ToList();
        var facIds = offeringsMeta.Values.Select(x => x.FacultyId).Distinct().ToList();

        var classesMap = await personnelDb.Classes.AsNoTracking().Where(c => classIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
        var facultiesMap = await personnelDb.Faculties.AsNoTracking().Where(f => facIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);
        bool canQldtReopen = currentUser.HasPermission(PermissionCatalog.Grades.LockOrUnlockGradeSheet);

        var dtos = requests.Select(r =>
        {
            sheetsMap.TryGetValue(r.GradeSheetId, out var sh);
            offeringsMeta.TryGetValue(r.CourseOfferingId, out var off);
            var clsCode = off is not null && classesMap.TryGetValue(off.ClassId, out var c) ? c.Code : "—";
            var facName = off is not null && facultiesMap.TryGetValue(off.FacultyId, out var f) ? f.Name : "—";
            bool canFacultyAct = CanCurrentUserConfirmFaculty(r.FacultyId, scope);

            return MapCorrectionRequestDto(
                r,
                sh?.Code ?? "—",
                off?.OfferingCode ?? "—",
                off?.SubjectCode ?? "—",
                off?.SubjectName ?? "—",
                clsCode,
                facName,
                sh?.HasPractice ?? false,
                itemsLookup[r.Id].ToList(),
                canFacultyAct,
                canQldtReopen);
        }).ToList();

        return new PagedResult<GradeCorrectionRequestDto>(dtos, totalCount, query.NormalizedPageIndex, query.NormalizedPageSize);
    }

    // =========================================================================
    // 3. EXCEL TEMPLATE, EXCEL IMPORT & EXCEL/PDF REPORT EXPORT
    // =========================================================================

    public async Task<ExportedGradeFileDto> BuildExcelImportTemplateAsync(
        Guid gradeSheetId,
        CancellationToken cancellationToken = default)
    {
        var sheet = await gradeDb.GradeSheets
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == gradeSheetId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy bảng điểm thành phần.");

        _ = await EnforceAssignedLecturerAuthorityAsync(sheet.CourseOfferingId, cancellationToken);

        var doc = await BuildDocumentModelAsync(sheet, cancellationToken);
        var bytes = ComponentGradeExcelAndPdfCodec.BuildImportTemplateWorkbook(doc, clock.BusinessNow);

        return new ExportedGradeFileDto(
            FileName: $"MauNhapDiem_{doc.CourseOfferingCode}_{clock.BusinessNow:yyyyMMdd_HHmm}.xlsx",
            ContentType: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            FileBytes: bytes);
    }

    public async Task<ExportedGradeFileDto> ExportComponentGradeSheetAsync(
        Guid gradeSheetId,
        ComponentGradeExportFormat format,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (IsStudentOnlyViewer(scope))
        {
            throw new ForbiddenAccessException("Học viên không có quyền xuất bảng điểm tổng hợp toàn lớp.");
        }

        var sheet = await GetSheetWithinStaffReadScopeAsync(gradeSheetId, asTracking: false, cancellationToken);
        var doc = await BuildDocumentModelAsync(sheet, cancellationToken);
        var now = clock.BusinessNow;
        var exportedBy = currentUser.FullName ?? currentUser.UserName ?? "system";
        var stamp = now.ToString("yyyyMMdd_HHmm");

        byte[] bytes;
        string fileName;
        string contentType;

        if (format == ComponentGradeExportFormat.ExcelXlsx)
        {
            bytes = ComponentGradeExcelAndPdfCodec.BuildExportExcelWorkbook(doc, now, exportedBy);
            fileName = $"{doc.SheetCode}_{stamp}.xlsx";
            contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        }
        else
        {
            bytes = ComponentGradeExcelAndPdfCodec.BuildExportPdf(doc, now, exportedBy);
            fileName = $"{doc.SheetCode}_{stamp}.pdf";
            contentType = "application/pdf";
        }

        await auditService.RecordAsync(
            "COMPONENT_GRADE_REPORT_EXPORTED",
            "GradeSheet",
            sheet.Id.ToString(),
            afterState: new
            {
                sheet.Code,
                sheet.CourseOfferingId,
                Format = format.ToString(),
                Status = sheet.ComponentStatus.ToString()
            },
            reason: $"Kết xuất bảng điểm thành phần {sheet.Code} ({format})",
            cancellationToken: cancellationToken);

        return new ExportedGradeFileDto(fileName, contentType, bytes);
    }

    // =========================================================================
    // 4. MUTATING COMMANDS: OPEN SHEET, SAVE SCORES, IMPORT EXCEL, SUBMIT & FACULTY CONFIRM
    // =========================================================================

    public async Task<Guid> EnsureOrOpenComponentGradeSheetAsync(
        EnsureOrOpenComponentGradeSheetCommand command,
        CancellationToken cancellationToken = default)
    {
        _ = await EnforceAssignedLecturerAuthorityAsync(command.CourseOfferingId, cancellationToken);
        var actorUserName = currentUser.UserName ?? "giangvien";
        var now = clock.BusinessNow;

        var offering = await academicDb.CourseOfferings
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Lớp học phần.");

        Guard.Ensure(
            offering.Status != CourseOfferingStatus.Draft && offering.Status != CourseOfferingStatus.Closed,
            "GRADE_OFFERING_INVALID_STATE",
            $"Không thể mở bảng điểm thành phần cho học phần đang ở trạng thái '{offering.Status.ToVietnamese()}'.");

        var subject = await academicDb.Subjects.AsNoTracking().FirstAsync(s => s.Id == offering.SubjectId, cancellationToken);
        var semester = await academicDb.Semesters.AsNoTracking().FirstAsync(s => s.Id == offering.SemesterId, cancellationToken);

        var roster = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => s.CourseOfferingId == offering.Id)
            .OrderBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        Guard.Ensure(
            roster.Any(r => r.EnrollmentStatus == RosterEnrollmentStatus.Active),
            "GRADE_OFFERING_EMPTY_ROSTER",
            "Lớp học phần chưa có học viên đang theo học trong danh sách để mở bảng điểm.");

        var existingSheet = await gradeDb.GradeSheets
            .FirstOrDefaultAsync(s => s.CourseOfferingId == offering.Id, cancellationToken);

        if (existingSheet is null)
        {
            var createdSheet = GradeSheet.Create(
                offering.Code,
                offering.Id,
                semester.AcademicYearId,
                semester.Id,
                subject.Id,
                subject.FacultyId,
                offering.ClassId,
                offering.HasPractice,
                now,
                actorUserName);

            var initialEntries = roster.Select(r => GradeEntry.CreateForRosterStudent(
                createdSheet.Id,
                offering.Id,
                r.StudentId,
                r.RosterOrderNumber,
                r.SnapshotStudentCode,
                r.SnapshotStudentFullName,
                r.SnapshotClassId,
                r.SnapshotClassCode,
                r.EnrollmentStatus == RosterEnrollmentStatus.Active,
                now,
                actorUserName)).ToList();

            createdSheet.RecalculateSummaryCounts(initialEntries, now, actorUserName);

            gradeDb.GradeSheets.Add(createdSheet);
            gradeDb.GradeEntries.AddRange(initialEntries);
            await gradeDb.SaveChangesAsync(cancellationToken);

            await auditService.RecordAsync(
                "COMPONENT_GRADE_SHEET_CREATED",
                "GradeSheet",
                createdSheet.Id.ToString(),
                afterState: new
                {
                    createdSheet.Code,
                    createdSheet.CourseOfferingId,
                    createdSheet.HasPractice,
                    createdSheet.TotalStudentsCount
                },
                reason: $"Khởi tạo bảng điểm thành phần cho học phần {offering.Code}",
                cancellationToken: cancellationToken);

            return createdSheet.Id;
        }

        // If sheet is editable in Draft/FacultyReturned, reconcile any newly added/dropped roster students safely without overwriting existing scores!
        if (existingSheet.ComponentStatus is ComponentGradeSheetStatus.Draft or ComponentGradeSheetStatus.FacultyReturned)
        {
            var existingEntries = await gradeDb.GradeEntries
                .Where(e => e.GradeSheetId == existingSheet.Id)
                .ToListAsync(cancellationToken);
            var byStudentId = existingEntries.ToDictionary(e => e.StudentId);
            bool changedRoster = false;

            foreach (var r in roster)
            {
                bool active = r.EnrollmentStatus == RosterEnrollmentStatus.Active;
                if (!byStudentId.TryGetValue(r.StudentId, out var entry))
                {
                    var added = GradeEntry.CreateForRosterStudent(
                        existingSheet.Id,
                        offering.Id,
                        r.StudentId,
                        r.RosterOrderNumber,
                        r.SnapshotStudentCode,
                        r.SnapshotStudentFullName,
                        r.SnapshotClassId,
                        r.SnapshotClassCode,
                        active,
                        now,
                        actorUserName);
                    gradeDb.GradeEntries.Add(added);
                    existingEntries.Add(added);
                    changedRoster = true;
                }
                else if (entry.IsActiveInRoster != active || entry.RosterOrderNumber != r.RosterOrderNumber)
                {
                    entry.SyncRosterMetadata(
                        r.RosterOrderNumber,
                        r.SnapshotStudentCode,
                        r.SnapshotStudentFullName,
                        r.SnapshotClassId,
                        r.SnapshotClassCode,
                        active,
                        now,
                        actorUserName);
                    changedRoster = true;
                }
            }

            if (changedRoster)
            {
                existingSheet.RecalculateSummaryCounts(existingEntries, now, actorUserName);
                await gradeDb.SaveChangesAsync(cancellationToken);
            }
        }

        return existingSheet.Id;
    }

    public async Task SaveComponentGradeEntriesAsync(
        SaveComponentGradeEntriesCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var sheet = await gradeDb.GradeSheets
            .FirstOrDefaultAsync(s => s.Id == command.GradeSheetId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy bảng điểm thành phần.");

        var lecCtx = await EnforceAssignedLecturerAuthorityAsync(sheet.CourseOfferingId, cancellationToken);
        var actorUserName = currentUser.UserName ?? "giangvien";
        var now = clock.BusinessNow;

        var entries = await gradeDb.GradeEntries
            .Where(e => e.GradeSheetId == sheet.Id)
            .ToListAsync(cancellationToken);
        var entriesById = entries.ToDictionary(e => e.Id);

        var allHistories = new List<GradeChangeHistory>();
        int updatedStudents = 0;

        foreach (var row in command.Rows)
        {
            if (!entriesById.TryGetValue(row.GradeEntryId, out var entry))
            {
                throw new NotFoundAppException("Có dòng điểm học viên không thuộc bảng điểm đang lưu.");
            }

            // When sheet is PartiallyReopenedForCorrection, UI may post only unlocked rows or all rows;
            // skip untouched locked rows cleanly, while Domain rejects any actual score/note mutation on locked rows!
            if (sheet.ComponentStatus == ComponentGradeSheetStatus.PartiallyReopenedForCorrection
                && !entry.IsUnlockedForCorrection
                && entry.RegularScore == row.RegularScore
                && entry.PracticeScore == row.PracticeScore
                && entry.MidtermScore == row.MidtermScore
                && string.Equals(entry.EntryNote ?? string.Empty, (row.EntryNote ?? string.Empty).Trim(), StringComparison.Ordinal))
            {
                continue;
            }

            var diffs = entry.ApplyComponentScores(
                parentSheetStatus: sheet.ComponentStatus,
                isParentFinalLocked: sheet.IsFinalSheetLockedAndPublished,
                hasPractice: sheet.HasPractice,
                regularScore: row.RegularScore,
                practiceScore: row.PracticeScore,
                midtermScore: row.MidtermScore,
                entryNote: row.EntryNote,
                actorUserId: actorId,
                actorUserName: actorUserName,
                actorFullName: lecCtx.StaffFullName,
                changeReason: command.ChangeReason,
                now: now);

            if (diffs.Count > 0)
            {
                updatedStudents++;
                allHistories.AddRange(diffs);
            }
        }

        sheet.RecalculateSummaryCounts(entries, now, actorUserName);
        if (allHistories.Count > 0)
        {
            gradeDb.GradeChangeHistories.AddRange(allHistories);
        }

        await gradeDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "COMPONENT_GRADES_SAVED",
            "GradeSheet",
            sheet.Id.ToString(),
            afterState: new
            {
                sheet.Code,
                UpdatedStudentsCount = updatedStudents,
                ChangeRecordsCount = allHistories.Count,
                sheet.CompletedBpCount,
                sheet.EligibleBpCount,
                sheet.IneligibleBpCount,
                LecturerRole = lecCtx.AssignmentRole.ToString()
            },
            reason: command.ChangeReason ?? "Lưu cập nhật điểm thành phần",
            cancellationToken: cancellationToken);
    }

    public async Task<ComponentGradeExcelImportResultDto> ImportComponentGradesFromExcelAsync(
        ImportComponentGradesFromExcelCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var sheet = await gradeDb.GradeSheets
            .FirstOrDefaultAsync(s => s.Id == command.GradeSheetId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy bảng điểm thành phần.");

        var lecCtx = await EnforceAssignedLecturerAuthorityAsync(sheet.CourseOfferingId, cancellationToken);
        Guard.Ensure(
            sheet.IsEditableByLecturer,
            "GRADE_SHEET_LOCKED_FOR_IMPORT",
            $"Bảng điểm đang ở trạng thái '{sheet.ComponentStatus.ToVietnamese()}', không thể nhập tệp Excel trực tiếp.");

        var entries = await gradeDb.GradeEntries
            .Where(e => e.GradeSheetId == sheet.Id)
            .ToListAsync(cancellationToken);

        var activeByCode = entries
            .Where(e => e.IsActiveInRoster)
            .ToDictionary(e => e.SnapshotStudentCode, StringComparer.OrdinalIgnoreCase);

        var parsedRows = ComponentGradeExcelAndPdfCodec.ParseImportWorkbook(
            command.ExcelBytes,
            sheet.HasPractice,
            sheet.ComponentStatus,
            activeByCode);

        var entriesById = entries.ToDictionary(e => e.Id);
        var actorUserName = currentUser.UserName ?? "giangvien";
        var now = clock.BusinessNow;
        var reason = string.IsNullOrWhiteSpace(command.ChangeReason)
            ? $"Nhập điểm thành phần từ tệp Excel '{command.FileName}'"
            : command.ChangeReason.Trim();

        var allHistories = new List<GradeChangeHistory>();
        int updatedCount = 0;

        foreach (var row in parsedRows)
        {
            var entry = entriesById[row.GradeEntryId];
            var diffs = entry.ApplyComponentScores(
                parentSheetStatus: sheet.ComponentStatus,
                isParentFinalLocked: sheet.IsFinalSheetLockedAndPublished,
                hasPractice: sheet.HasPractice,
                regularScore: row.RegularScore,
                practiceScore: row.PracticeScore,
                midtermScore: row.MidtermScore,
                entryNote: row.EntryNote,
                actorUserId: actorId,
                actorUserName: actorUserName,
                actorFullName: lecCtx.StaffFullName,
                changeReason: reason,
                now: now);

            if (diffs.Count > 0)
            {
                updatedCount++;
                allHistories.AddRange(diffs);
            }
        }

        sheet.RecalculateSummaryCounts(entries, now, actorUserName);
        if (allHistories.Count > 0)
        {
            gradeDb.GradeChangeHistories.AddRange(allHistories);
        }

        await gradeDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "COMPONENT_GRADES_EXCEL_IMPORTED",
            "GradeSheet",
            sheet.Id.ToString(),
            afterState: new
            {
                sheet.Code,
                command.FileName,
                ParsedRowsCount = parsedRows.Count,
                UpdatedStudentsCount = updatedCount,
                sheet.CompletedBpCount
            },
            reason: reason,
            cancellationToken: cancellationToken);

        int unchanged = parsedRows.Count - updatedCount;
        return new ComponentGradeExcelImportResultDto(
            TotalRowsProcessed: parsedRows.Count,
            UpdatedStudentsCount: updatedCount,
            UnchangedStudentsCount: unchanged,
            SummaryMessage: $"Đã nhập thành công tệp '{command.FileName}': cập nhật điểm cho {updatedCount}/{parsedRows.Count} học viên.");
    }

    public async Task SubmitComponentGradeSheetToFacultyAsync(
        SubmitComponentGradeSheetToFacultyCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var sheet = await gradeDb.GradeSheets
            .FirstOrDefaultAsync(s => s.Id == command.GradeSheetId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy bảng điểm thành phần.");

        var lecCtx = await EnforceAssignedLecturerAuthorityAsync(sheet.CourseOfferingId, cancellationToken);
        var entries = await gradeDb.GradeEntries
            .Where(e => e.GradeSheetId == sheet.Id)
            .ToListAsync(cancellationToken);

        GradeCorrectionRequest? activeReq = null;
        if (sheet.ActiveCorrectionRequestId.HasValue)
        {
            activeReq = await gradeDb.GradeCorrectionRequests
                .FirstOrDefaultAsync(r => r.Id == sheet.ActiveCorrectionRequestId.Value, cancellationToken);
        }

        var beforeStatus = sheet.ComponentStatus;
        var actorUserName = currentUser.UserName ?? "giangvien";
        var now = clock.BusinessNow;

        sheet.SubmitToFaculty(
            entries,
            activeReq,
            actorId,
            actorUserName,
            lecCtx.StaffFullName,
            command.SubmissionNote,
            now);

        await gradeDb.SaveChangesAsync(cancellationToken);

        notificationDb.OutboxMessages.Add(OutboxMessage.Create(
            "COMPONENT_GRADE_SHEET_SUBMITTED_TO_FACULTY",
            JsonSerializer.Serialize(new
            {
                GradeSheetId = sheet.Id,
                sheet.Code,
                sheet.CourseOfferingId,
                sheet.FacultyId,
                SubmittedBy = lecCtx.StaffFullName,
                SubmittedAt = now
            }),
            now,
            idempotencyKey: $"GRADE_SUBMIT_{sheet.Id}_{now.ToUnixTimeMilliseconds()}",
            correlationId: correlationContext.CorrelationId));
        await notificationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "COMPONENT_GRADE_SHEET_SUBMITTED",
            "GradeSheet",
            sheet.Id.ToString(),
            beforeState: new { Status = beforeStatus.ToString() },
            afterState: new
            {
                Status = sheet.ComponentStatus.ToString(),
                sheet.EligibleBpCount,
                sheet.IneligibleBpCount,
                SubmittedBy = lecCtx.StaffFullName
            },
            reason: command.SubmissionNote ?? "Giảng viên gửi bảng điểm thành phần đề nghị Khoa kiểm tra và xác nhận",
            cancellationToken: cancellationToken);
    }

    public async Task ConfirmComponentGradeSheetByFacultyAsync(
        ConfirmComponentGradeSheetByFacultyCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var sheet = await gradeDb.GradeSheets
            .FirstOrDefaultAsync(s => s.Id == command.GradeSheetId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy bảng điểm thành phần.");

        await EnforceFacultyAuthorityAsync(sheet.FacultyId, cancellationToken);

        var entries = await gradeDb.GradeEntries
            .Where(e => e.GradeSheetId == sheet.Id)
            .ToListAsync(cancellationToken);

        GradeCorrectionRequest? activeReq = null;
        if (sheet.ActiveCorrectionRequestId.HasValue)
        {
            activeReq = await gradeDb.GradeCorrectionRequests
                .FirstOrDefaultAsync(r => r.Id == sheet.ActiveCorrectionRequestId.Value, cancellationToken);
        }

        var beforeStatus = sheet.ComponentStatus;
        var actorUserName = currentUser.UserName ?? "khoa";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;
        var now = clock.BusinessNow;

        sheet.ConfirmByFaculty(
            entries,
            activeReq,
            actorId,
            actorUserName,
            actorFullName,
            command.ConfirmationNote,
            now);

        await gradeDb.SaveChangesAsync(cancellationToken);

        notificationDb.OutboxMessages.Add(OutboxMessage.Create(
            "COMPONENT_GRADE_SHEET_CONFIRMED_BY_FACULTY",
            JsonSerializer.Serialize(new
            {
                GradeSheetId = sheet.Id,
                sheet.Code,
                sheet.CourseOfferingId,
                sheet.ClassId,
                sheet.FacultyId,
                sheet.ConfirmationVersion,
                sheet.EligibleBpCount,
                sheet.IneligibleBpCount,
                ConfirmedBy = actorFullName,
                ConfirmedAt = now
            }),
            now,
            idempotencyKey: $"GRADE_CONFIRMED_{sheet.Id}_V{sheet.ConfirmationVersion}",
            correlationId: correlationContext.CorrelationId));
        await notificationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "COMPONENT_GRADE_SHEET_CONFIRMED_BY_FACULTY",
            "GradeSheet",
            sheet.Id.ToString(),
            beforeState: new { Status = beforeStatus.ToString() },
            afterState: new
            {
                Status = sheet.ComponentStatus.ToString(),
                sheet.ConfirmationVersion,
                sheet.EligibleBpCount,
                sheet.IneligibleBpCount,
                CompletedCorrectionRequestId = activeReq?.Id
            },
            reason: command.ConfirmationNote ?? "Khoa xác nhận chính thức bảng điểm thành phần",
            cancellationToken: cancellationToken);
    }

    public async Task ReturnComponentGradeSheetByFacultyAsync(
        ReturnComponentGradeSheetByFacultyCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var sheet = await gradeDb.GradeSheets
            .FirstOrDefaultAsync(s => s.Id == command.GradeSheetId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy bảng điểm thành phần.");

        await EnforceFacultyAuthorityAsync(sheet.FacultyId, cancellationToken);

        var entries = await gradeDb.GradeEntries
            .Where(e => e.GradeSheetId == sheet.Id)
            .ToListAsync(cancellationToken);

        GradeCorrectionRequest? activeReq = null;
        if (sheet.ActiveCorrectionRequestId.HasValue)
        {
            activeReq = await gradeDb.GradeCorrectionRequests
                .FirstOrDefaultAsync(r => r.Id == sheet.ActiveCorrectionRequestId.Value, cancellationToken);
        }

        var beforeStatus = sheet.ComponentStatus;
        var actorUserName = currentUser.UserName ?? "khoa";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;
        var now = clock.BusinessNow;

        sheet.ReturnByFaculty(
            entries,
            activeReq,
            actorId,
            actorUserName,
            actorFullName,
            command.ReturnReason,
            now);

        await gradeDb.SaveChangesAsync(cancellationToken);

        notificationDb.OutboxMessages.Add(OutboxMessage.Create(
            "COMPONENT_GRADE_SHEET_RETURNED_BY_FACULTY",
            JsonSerializer.Serialize(new
            {
                GradeSheetId = sheet.Id,
                sheet.Code,
                sheet.CourseOfferingId,
                ReturnReason = sheet.ReturnReason,
                ReturnedBy = actorFullName,
                ReturnedAt = now
            }),
            now,
            idempotencyKey: $"GRADE_RETURN_{sheet.Id}_{now.ToUnixTimeMilliseconds()}",
            correlationId: correlationContext.CorrelationId));
        await notificationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "COMPONENT_GRADE_SHEET_RETURNED_BY_FACULTY",
            "GradeSheet",
            sheet.Id.ToString(),
            beforeState: new { Status = beforeStatus.ToString() },
            afterState: new { Status = sheet.ComponentStatus.ToString() },
            reason: command.ReturnReason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 5. 3-PARTY POST-CONFIRMATION CORRECTION WORKFLOW (FR-GR-005, DEC-ADR-020 #1)
    // =========================================================================

    public async Task<Guid> CreateGradeCorrectionRequestAsync(
        CreateGradeCorrectionRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var sheet = await gradeDb.GradeSheets
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.GradeSheetId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy bảng điểm thành phần.");

        var lecCtx = await EnforceAssignedLecturerAuthorityAsync(sheet.CourseOfferingId, cancellationToken);
        var offering = await academicDb.CourseOfferings.AsNoTracking().FirstAsync(o => o.Id == sheet.CourseOfferingId, cancellationToken);

        bool hasOpen = await gradeDb.GradeCorrectionRequests.AnyAsync(
            r => r.GradeSheetId == sheet.Id
                 && (r.Status == GradeCorrectionRequestStatus.PendingFacultyReview
                     || r.Status == GradeCorrectionRequestStatus.PendingQldtReopen
                     || r.Status == GradeCorrectionRequestStatus.ReopenedForLecturerEdit
                     || r.Status == GradeCorrectionRequestStatus.ResubmittedToFaculty),
            cancellationToken);

        Guard.Ensure(
            !hasOpen,
            "CORRECTION_OPEN_REQUEST_EXISTS",
            "Bảng điểm này hiện đang có một phiếu yêu cầu sửa điểm chưa kết thúc xử lý.");

        var entryIds = command.Items.Select(i => i.GradeEntryId).Distinct().ToList();
        var entriesMap = await gradeDb.GradeEntries
            .AsNoTracking()
            .Where(e => e.GradeSheetId == sheet.Id && entryIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, cancellationToken);

        var requestedSpecs = command.Items.Select(item =>
        {
            if (!entriesMap.TryGetValue(item.GradeEntryId, out var entry))
            {
                throw new NotFoundAppException("Không tìm thấy học viên được chọn trong bảng điểm.");
            }

            return (
                Entry: entry,
                ProposedKttx: item.ProposedRegularScore,
                ProposedTh: item.ProposedPracticeScore,
                ProposedGhp: item.ProposedMidtermScore,
                ItemReason: item.ItemReason);
        }).ToList();

        int nextSeq = await gradeDb.GradeCorrectionRequests.CountAsync(r => r.GradeSheetId == sheet.Id, cancellationToken) + 1;
        var actorUserName = currentUser.UserName ?? "giangvien";
        var now = clock.BusinessNow;

        var (request, items) = GradeCorrectionRequest.Create(
            sheet,
            offering.Code,
            nextSeq,
            actorId,
            lecCtx.LecturerId,
            actorUserName,
            lecCtx.StaffFullName,
            command.RequestReason,
            requestedSpecs,
            now);

        gradeDb.GradeCorrectionRequests.Add(request);
        gradeDb.GradeCorrectionRequestItems.AddRange(items);
        await gradeDb.SaveChangesAsync(cancellationToken);

        notificationDb.OutboxMessages.Add(OutboxMessage.Create(
            "GRADE_CORRECTION_REQUESTED_BY_LECTURER",
            JsonSerializer.Serialize(new
            {
                CorrectionRequestId = request.Id,
                request.Code,
                request.GradeSheetId,
                request.CourseOfferingId,
                request.FacultyId,
                StudentsCount = items.Count,
                RequestedBy = lecCtx.StaffFullName,
                RequestedAt = now
            }),
            now,
            idempotencyKey: $"GRADE_CORR_REQ_{request.Id}",
            correlationId: correlationContext.CorrelationId));
        await notificationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "GRADE_CORRECTION_REQUEST_CREATED",
            "GradeCorrectionRequest",
            request.Id.ToString(),
            afterState: new
            {
                request.Code,
                request.GradeSheetId,
                StudentCodes = items.Select(i => i.SnapshotStudentCode).ToList()
            },
            reason: command.RequestReason,
            cancellationToken: cancellationToken);

        return request.Id;
    }

    public async Task ReviewGradeCorrectionRequestByFacultyAsync(
        ReviewGradeCorrectionRequestByFacultyCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var request = await gradeDb.GradeCorrectionRequests
            .FirstOrDefaultAsync(r => r.Id == command.CorrectionRequestId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy phiếu yêu cầu sửa điểm.");

        await EnforceFacultyAuthorityAsync(request.FacultyId, cancellationToken);

        var beforeStatus = request.Status;
        var actorUserName = currentUser.UserName ?? "khoa";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;
        var now = clock.BusinessNow;

        request.ReviewByFaculty(command.Approved, actorId, actorUserName, actorFullName, command.ReviewNote, now);
        await gradeDb.SaveChangesAsync(cancellationToken);

        notificationDb.OutboxMessages.Add(OutboxMessage.Create(
            command.Approved ? "GRADE_CORRECTION_APPROVED_BY_FACULTY" : "GRADE_CORRECTION_REJECTED_BY_FACULTY",
            JsonSerializer.Serialize(new
            {
                CorrectionRequestId = request.Id,
                request.Code,
                request.GradeSheetId,
                Approved = command.Approved,
                ReviewedBy = actorFullName,
                ReviewedAt = now
            }),
            now,
            idempotencyKey: $"GRADE_CORR_FAC_{request.Id}_{now.ToUnixTimeMilliseconds()}",
            correlationId: correlationContext.CorrelationId));
        await notificationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            command.Approved ? "GRADE_CORRECTION_APPROVED_BY_FACULTY" : "GRADE_CORRECTION_REJECTED_BY_FACULTY",
            "GradeCorrectionRequest",
            request.Id.ToString(),
            beforeState: new { Status = beforeStatus.ToString() },
            afterState: new { Status = request.Status.ToString() },
            reason: command.ReviewNote ?? "Khoa đồng ý chuyển Phòng QLĐT mở khóa sửa điểm theo phiếu",
            cancellationToken: cancellationToken);
    }

    public async Task ProcessGradeCorrectionRequestByQldtAsync(
        ProcessGradeCorrectionRequestByQldtCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        if (!currentUser.HasPermission(PermissionCatalog.Grades.LockOrUnlockGradeSheet))
        {
            throw new ForbiddenAccessException("Chỉ Phòng Quản lý Đào tạo mới có thẩm quyền mở khóa bảng điểm thành phần đã xác nhận (FR-GR-005).");
        }

        var request = await gradeDb.GradeCorrectionRequests
            .FirstOrDefaultAsync(r => r.Id == command.CorrectionRequestId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy phiếu yêu cầu sửa điểm.");

        var sheet = await gradeDb.GradeSheets
            .FirstOrDefaultAsync(s => s.Id == request.GradeSheetId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy bảng điểm gắn với phiếu sửa điểm.");

        var beforeReqStatus = request.Status;
        var beforeSheetStatus = sheet.ComponentStatus;
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;
        var now = clock.BusinessNow;

        request.ProcessByQldt(command.ApproveToReopen, actorId, actorUserName, actorFullName, command.DecisionNote, now);

        List<string> unlockedStudentCodes = [];
        if (command.ApproveToReopen)
        {
            // DEC-ADR-020 #1: Unlock ONLY the student entries listed in the approved GradeCorrectionRequest!
            var requestedEntryIds = await gradeDb.GradeCorrectionRequestItems
                .AsNoTracking()
                .Where(i => i.GradeCorrectionRequestId == request.Id)
                .Select(i => i.GradeEntryId)
                .ToListAsync(cancellationToken);

            var targetEntries = await gradeDb.GradeEntries
                .Where(e => e.GradeSheetId == sheet.Id && requestedEntryIds.Contains(e.Id))
                .ToListAsync(cancellationToken);

            sheet.ReopenSelectedEntriesForCorrection(targetEntries, request.Id, actorUserName, now);
            unlockedStudentCodes = targetEntries.Select(e => e.SnapshotStudentCode).ToList();
        }

        await gradeDb.SaveChangesAsync(cancellationToken);

        notificationDb.OutboxMessages.Add(OutboxMessage.Create(
            command.ApproveToReopen ? "GRADE_SHEET_SELECTIVELY_REOPENED_BY_QLDT" : "GRADE_CORRECTION_REJECTED_BY_QLDT",
            JsonSerializer.Serialize(new
            {
                CorrectionRequestId = request.Id,
                request.Code,
                GradeSheetId = sheet.Id,
                Approved = command.ApproveToReopen,
                UnlockedStudentCodes = unlockedStudentCodes,
                ProcessedBy = actorFullName,
                ProcessedAt = now
            }),
            now,
            idempotencyKey: $"GRADE_CORR_QLDT_{request.Id}_{now.ToUnixTimeMilliseconds()}",
            correlationId: correlationContext.CorrelationId));
        await notificationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            command.ApproveToReopen ? "GRADE_SHEET_REOPENED_FOR_CORRECTION_BY_QLDT" : "GRADE_CORRECTION_REJECTED_BY_QLDT",
            "GradeCorrectionRequest",
            request.Id.ToString(),
            beforeState: new { RequestStatus = beforeReqStatus.ToString(), SheetStatus = beforeSheetStatus.ToString() },
            afterState: new
            {
                RequestStatus = request.Status.ToString(),
                SheetStatus = sheet.ComponentStatus.ToString(),
                UnlockedStudentCodes = unlockedStudentCodes
            },
            reason: command.DecisionNote,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 6. PRIVATE AUTHORIZATION, DATA SCOPE & PROJECTION HELPERS
    // =========================================================================

    private sealed record AssignedLecturerContext(
        Guid LecturerId,
        Guid StaffId,
        string StaffFullName,
        LecturerAssignmentRole AssignmentRole);

    private sealed record OfferingAdminMetadata(
        string AcademicYearCode,
        string AcademicYearName,
        string SemesterCode,
        string SemesterName,
        string FacultyCode,
        string FacultyName,
        string SubjectCode,
        string SubjectName,
        string CourseOfferingCode,
        string ClassCode,
        string ClassName,
        ClassType ClassType,
        string MainLecturerName,
        IReadOnlyList<string> SupportingLecturerNames);

    private bool IsStudentOnlyViewer(UserDataScopeContext scope)
    {
        bool hasAnyStaffGradeRole =
            currentUser.Roles.Contains(SystemRoles.BoardOfDirectors)
            || currentUser.Roles.Contains(SystemRoles.AcademicAffairs)
            || currentUser.Roles.Contains(SystemRoles.StudentAffairs)
            || currentUser.Roles.Contains(SystemRoles.Faculty)
            || currentUser.Roles.Contains(SystemRoles.HomeroomTeacher)
            || currentUser.Roles.Contains(SystemRoles.Lecturer);

        if (hasAnyStaffGradeRole)
        {
            return false;
        }

        return currentUser.Roles.Contains(SystemRoles.Student)
               || scope.SelfStudentId.HasValue;
    }

    private bool CanCurrentUserConfirmFaculty(Guid facultyId, UserDataScopeContext scope) =>
        currentUser.HasPermission(PermissionCatalog.Grades.ConfirmComponentGrades)
        && (scope.FacultyIds.Contains(facultyId) || scope.HasInstitutionWideAcademicManage);

    private async Task EnforceFacultyAuthorityAsync(Guid targetFacultyId, CancellationToken cancellationToken)
    {
        if (!currentUser.HasPermission(PermissionCatalog.Grades.ConfirmComponentGrades))
        {
            throw new ForbiddenAccessException("Tài khoản của bạn không có quyền xác nhận bảng điểm thành phần cấp Khoa.");
        }

        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (!scope.FacultyIds.Contains(targetFacultyId) && !scope.HasInstitutionWideAcademicManage)
        {
            throw new ForbiddenAccessException("Bảng điểm này thuộc Khoa chuyên môn khác ngoài phạm vi quản lý của bạn.");
        }
    }

    private async Task<Guid?> ResolveCurrentUserActiveLecturerIdAsync(Guid actorUserId, CancellationToken cancellationToken)
    {
        return await (
            from l in personnelDb.Lecturers.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
            where s.UserId == actorUserId && s.IsActive && l.IsActive
            select (Guid?)l.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<bool> IsCurrentUserAssignedLecturerForOfferingAsync(Guid courseOfferingId, CancellationToken cancellationToken)
    {
        if (!currentUser.IsAuthenticated
            || !currentUser.UserId.HasValue
            || !currentUser.HasPermission(PermissionCatalog.Grades.EnterComponentGrades))
        {
            return false;
        }

        var lecturerId = await ResolveCurrentUserActiveLecturerIdAsync(currentUser.UserId.Value, cancellationToken);
        if (!lecturerId.HasValue)
        {
            return false;
        }

        return await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .AnyAsync(
                col => col.CourseOfferingId == courseOfferingId
                       && col.LecturerId == lecturerId.Value
                       && col.IsActive,
                cancellationToken);
    }

    private async Task<AssignedLecturerContext> EnforceAssignedLecturerAuthorityAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken)
    {
        var actorId = RequireActorUserId();
        if (!currentUser.HasPermission(PermissionCatalog.Grades.EnterComponentGrades))
        {
            throw new ForbiddenAccessException("Tài khoản của bạn không có quyền nhập điểm thành phần.");
        }

        var lecRow = await (
            from l in personnelDb.Lecturers.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
            where s.UserId == actorId && s.IsActive && l.IsActive
            select new { LecturerId = l.Id, StaffId = s.Id, s.FullName })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new ForbiddenAccessException("Tài khoản của bạn chưa gắn với hồ sơ Giảng viên đang hoạt động.");

        // DEC-ADR-019 #3 (2B, FR-GR-002): Both Main and Supporting active assigned lecturers have equal authority!
        var assignment = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(col => col.CourseOfferingId == courseOfferingId && col.LecturerId == lecRow.LecturerId && col.IsActive)
            .OrderBy(col => col.Role == LecturerAssignmentRole.Main ? 0 : 1)
            .FirstOrDefaultAsync(cancellationToken);

        if (assignment is null)
        {
            throw new ForbiddenAccessException(
                "Bạn không được phân công giảng dạy (Giảng viên chính hoặc Giảng viên hỗ trợ) trên Lớp học phần này nên không được thao tác điểm thành phần.");
        }

        return new AssignedLecturerContext(lecRow.LecturerId, lecRow.StaffId, lecRow.FullName, assignment.Role);
    }

    private async Task<HashSet<Guid>> ResolveScopedCourseOfferingIdsForStaffReadAsync(
        Guid? semesterIdFilter,
        Guid? facultyIdFilter,
        Guid? classIdFilter,
        Guid? courseOfferingIdFilter,
        CancellationToken cancellationToken)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        bool hasInstitutionRole =
            currentUser.Roles.Contains(SystemRoles.BoardOfDirectors)
            || currentUser.Roles.Contains(SystemRoles.AcademicAffairs)
            || currentUser.Roles.Contains(SystemRoles.StudentAffairs);

        bool canSeeAll = hasInstitutionRole
                         && (scope.HasInstitutionWideAcademicManage
                             || scope.HasInstitutionWideAcademicRead
                             || scope.HasInstitutionWideStudentManage);

        HashSet<Guid> allowedFacultyIds = [];
        HashSet<Guid> allowedClassIds = [];
        HashSet<Guid> allowedOfferingIds = [];

        if (!canSeeAll)
        {
            bool isFacultyRole = currentUser.Roles.Contains(SystemRoles.Faculty);
            bool isHomeroomRole = currentUser.Roles.Contains(SystemRoles.HomeroomTeacher);
            bool isLecturerRole = currentUser.Roles.Contains(SystemRoles.Lecturer);

            if (isFacultyRole)
            {
                allowedFacultyIds = scope.FacultyIds.ToHashSet();
            }

            if (isHomeroomRole)
            {
                allowedClassIds = scope.HomeroomClassIds.ToHashSet();
            }

            if (isLecturerRole)
            {
                allowedOfferingIds = scope.AssignedCourseOfferingIds.ToHashSet();
            }

            if (currentUser.UserId.HasValue)
            {
                var uid = currentUser.UserId.Value;
                var now = clock.BusinessNow;

                if (isHomeroomRole)
                {
                    var activeHomerooms = await (
                        from h in personnelDb.HomeroomAssignments.AsNoTracking()
                        join s in personnelDb.Staff.AsNoTracking() on h.StaffId equals s.Id
                        where s.UserId == uid && s.IsActive && h.StartAt <= now && h.EndAt == null
                        select h.ClassId)
                        .ToListAsync(cancellationToken);
                    foreach (var cid in activeHomerooms)
                    {
                        allowedClassIds.Add(cid);
                    }
                }

                if (isLecturerRole)
                {
                    var lecId = await ResolveCurrentUserActiveLecturerIdAsync(uid, cancellationToken);
                    if (lecId.HasValue)
                    {
                        var lecOfferings = await academicDb.CourseOfferingLecturers
                            .AsNoTracking()
                            .Where(l => l.LecturerId == lecId.Value && l.IsActive)
                            .Select(l => l.CourseOfferingId)
                            .ToListAsync(cancellationToken);
                        foreach (var oid in lecOfferings)
                        {
                            allowedOfferingIds.Add(oid);
                        }
                    }
                }
            }

            if (allowedFacultyIds.Count == 0 && allowedClassIds.Count == 0 && allowedOfferingIds.Count == 0)
            {
                return [];
            }
        }

        var query =
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            select new
            {
                OfferingId = co.Id,
                co.SemesterId,
                co.ClassId,
                sub.FacultyId
            };

        if (courseOfferingIdFilter.HasValue)
        {
            query = query.Where(x => x.OfferingId == courseOfferingIdFilter.Value);
        }

        if (semesterIdFilter.HasValue)
        {
            query = query.Where(x => x.SemesterId == semesterIdFilter.Value);
        }

        if (facultyIdFilter.HasValue)
        {
            query = query.Where(x => x.FacultyId == facultyIdFilter.Value);
        }

        if (classIdFilter.HasValue)
        {
            query = query.Where(x => x.ClassId == classIdFilter.Value);
        }

        var rows = await query.ToListAsync(cancellationToken);
        var matched = new HashSet<Guid>();

        foreach (var r in rows)
        {
            if (canSeeAll
                || allowedFacultyIds.Contains(r.FacultyId)
                || allowedClassIds.Contains(r.ClassId)
                || allowedOfferingIds.Contains(r.OfferingId))
            {
                matched.Add(r.OfferingId);
            }
        }

        return matched;
    }

    private async Task<GradeSheet> GetSheetWithinStaffReadScopeAsync(
        Guid gradeSheetId,
        bool asTracking,
        CancellationToken cancellationToken)
    {
        var query = asTracking ? gradeDb.GradeSheets.AsQueryable() : gradeDb.GradeSheets.AsNoTracking();
        var sheet = await query.FirstOrDefaultAsync(s => s.Id == gradeSheetId, cancellationToken)
                    ?? throw new NotFoundAppException("Không tìm thấy bảng điểm thành phần.");

        var scoped = await ResolveScopedCourseOfferingIdsForStaffReadAsync(
            null,
            null,
            null,
            sheet.CourseOfferingId,
            cancellationToken);

        if (!scoped.Contains(sheet.CourseOfferingId))
        {
            throw new ForbiddenAccessException("Bảng điểm thành phần này nằm ngoài phạm vi đơn vị bạn phụ trách.");
        }

        return sheet;
    }

    private async Task<IReadOnlyList<ComponentGradeSheetListItemDto>> BuildSheetListItemDtosAsync(
        IReadOnlyList<GradeSheet> sheets,
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        if (sheets.Count == 0)
        {
            return [];
        }

        var sheetIds = sheets.Select(s => s.Id).ToList();
        var offeringIds = sheets.Select(s => s.CourseOfferingId).Distinct().ToList();
        var classIds = sheets.Select(s => s.ClassId).Distinct().ToList();
        var facultyIds = sheets.Select(s => s.FacultyId).Distinct().ToList();

        var offeringsMap = await (
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            join sem in academicDb.Semesters.AsNoTracking() on co.SemesterId equals sem.Id
            where offeringIds.Contains(co.Id)
            select new
            {
                co.Id,
                co.Code,
                SubjectCode = sub.Code,
                SubjectName = sub.Name,
                SemesterCode = sem.Code,
                SemesterName = sem.Name
            })
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var classesMap = await personnelDb.Classes.AsNoTracking().Where(c => classIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, cancellationToken);
        var facultiesMap = await personnelDb.Faculties.AsNoTracking().Where(f => facultyIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);

        var offeringLecturers = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => offeringIds.Contains(l.CourseOfferingId) && l.IsActive)
            .ToListAsync(cancellationToken);

        var lecIds = offeringLecturers.Select(l => l.LecturerId).Distinct().ToList();
        var lecNamesMap = lecIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await (
                from l in personnelDb.Lecturers.AsNoTracking()
                join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
                where lecIds.Contains(l.Id)
                select new { l.Id, s.FullName })
                .ToDictionaryAsync(x => x.Id, x => x.FullName, cancellationToken);

        var lecsByOffering = offeringLecturers.ToLookup(l => l.CourseOfferingId);

        var openCorrections = await gradeDb.GradeCorrectionRequests
            .AsNoTracking()
            .Where(r => sheetIds.Contains(r.GradeSheetId)
                        && (r.Status == GradeCorrectionRequestStatus.PendingFacultyReview
                            || r.Status == GradeCorrectionRequestStatus.PendingQldtReopen
                            || r.Status == GradeCorrectionRequestStatus.ReopenedForLecturerEdit
                            || r.Status == GradeCorrectionRequestStatus.ResubmittedToFaculty))
            .ToDictionaryAsync(r => r.GradeSheetId, r => r.Status, cancellationToken);

        Guid? myLecturerId = currentUser.UserId.HasValue
            ? await ResolveCurrentUserActiveLecturerIdAsync(currentUser.UserId.Value, cancellationToken)
            : null;

        var myEditableOfferingIds = myLecturerId.HasValue && currentUser.HasPermission(PermissionCatalog.Grades.EnterComponentGrades)
            ? offeringLecturers.Where(l => l.LecturerId == myLecturerId.Value).Select(l => l.CourseOfferingId).ToHashSet()
            : [];

        return sheets.Select(s =>
        {
            offeringsMap.TryGetValue(s.CourseOfferingId, out var off);
            classesMap.TryGetValue(s.ClassId, out var cls);
            facultiesMap.TryGetValue(s.FacultyId, out var fac);

            var lecList = lecsByOffering[s.CourseOfferingId]
                .OrderBy(x => x.Role == LecturerAssignmentRole.Main ? 0 : 1)
                .Select(x => lecNamesMap.GetValueOrDefault(x.LecturerId, "—"))
                .ToList();
            var lecSummary = lecList.Count > 0 ? string.Join(", ", lecList) : "Chưa phân công";
            bool hasOpenCorr = openCorrections.TryGetValue(s.Id, out var corrStatus);

            return new ComponentGradeSheetListItemDto(
                Id: s.Id,
                Code: s.Code,
                CourseOfferingId: s.CourseOfferingId,
                CourseOfferingCode: off?.Code ?? "—",
                SubjectCode: off?.SubjectCode ?? "—",
                SubjectName: off?.SubjectName ?? "—",
                SemesterId: s.SemesterId,
                SemesterCode: off?.SemesterCode ?? "—",
                SemesterName: off?.SemesterName ?? "—",
                FacultyId: s.FacultyId,
                FacultyCode: fac?.Code ?? "—",
                FacultyName: fac?.Name ?? "—",
                ClassId: s.ClassId,
                ClassCode: cls?.Code ?? "—",
                ClassName: cls?.Name ?? "—",
                ClassType: cls?.Type ?? ClassType.Platoon,
                HasPractice: s.HasPractice,
                AssignedLecturersSummary: lecSummary,
                ComponentStatus: s.ComponentStatus,
                ConfirmationVersion: s.ConfirmationVersion,
                TotalStudentsCount: s.TotalStudentsCount,
                CompletedBpCount: s.CompletedBpCount,
                EligibleBpCount: s.EligibleBpCount,
                IneligibleBpCount: s.IneligibleBpCount,
                HasOpenCorrectionRequest: hasOpenCorr,
                OpenCorrectionStatus: hasOpenCorr ? corrStatus : null,
                LastSubmittedAt: s.LastSubmittedAt,
                LastSubmittedByFullName: s.LastSubmittedByFullName,
                FacultyConfirmedAt: s.FacultyConfirmedAt,
                FacultyConfirmedByFullName: s.FacultyConfirmedByFullName,
                CanCurrentUserEdit: s.IsEditableByLecturer && myEditableOfferingIds.Contains(s.CourseOfferingId),
                CanCurrentUserConfirmFaculty: s.ComponentStatus == ComponentGradeSheetStatus.SubmittedToFaculty
                                              && CanCurrentUserConfirmFaculty(s.FacultyId, scope));
        }).ToList();
    }

    private async Task<OfferingAdminMetadata> LoadOfferingAdministrativeContextAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken)
    {
        var row = await (
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            join sem in academicDb.Semesters.AsNoTracking() on co.SemesterId equals sem.Id
            join yr in academicDb.AcademicYears.AsNoTracking() on sem.AcademicYearId equals yr.Id
            where co.Id == courseOfferingId
            select new
            {
                OfferingCode = co.Code,
                co.ClassId,
                SubjectCode = sub.Code,
                SubjectName = sub.Name,
                sub.FacultyId,
                SemesterCode = sem.Code,
                SemesterName = sem.Name,
                YearCode = yr.Code,
                YearName = yr.Name
            })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy thông tin Lớp học phần.");

        var faculty = await personnelDb.Faculties.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(f => f.Id == row.FacultyId, cancellationToken);
        var schoolClass = await personnelDb.Classes.AsNoTracking().IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == row.ClassId, cancellationToken);

        var assignedLecs = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => l.CourseOfferingId == courseOfferingId && l.IsActive)
            .ToListAsync(cancellationToken);

        var lecIds = assignedLecs.Select(l => l.LecturerId).Distinct().ToList();
        var lecNames = lecIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await (
                from l in personnelDb.Lecturers.AsNoTracking()
                join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
                where lecIds.Contains(l.Id)
                select new { l.Id, s.FullName })
                .ToDictionaryAsync(x => x.Id, x => x.FullName, cancellationToken);

        var mainId = assignedLecs.FirstOrDefault(x => x.Role == LecturerAssignmentRole.Main)?.LecturerId;
        var mainName = mainId.HasValue && lecNames.TryGetValue(mainId.Value, out var mn) ? mn : "Chưa phân công";
        var supNames = assignedLecs
            .Where(x => x.Role == LecturerAssignmentRole.Supporting)
            .Select(x => lecNames.GetValueOrDefault(x.LecturerId, "—"))
            .ToList();

        return new OfferingAdminMetadata(
            AcademicYearCode: row.YearCode,
            AcademicYearName: row.YearName,
            SemesterCode: row.SemesterCode,
            SemesterName: row.SemesterName,
            FacultyCode: faculty?.Code ?? "—",
            FacultyName: faculty?.Name ?? "—",
            SubjectCode: row.SubjectCode,
            SubjectName: row.SubjectName,
            CourseOfferingCode: row.OfferingCode,
            ClassCode: schoolClass?.Code ?? "—",
            ClassName: schoolClass?.Name ?? "—",
            ClassType: schoolClass?.Type ?? ClassType.Platoon,
            MainLecturerName: mainName,
            SupportingLecturerNames: supNames);
    }

    private async Task<ComponentGradeDocumentModel> BuildDocumentModelAsync(
        GradeSheet sheet,
        CancellationToken cancellationToken)
    {
        var admin = await LoadOfferingAdministrativeContextAsync(sheet.CourseOfferingId, cancellationToken);
        var entries = await gradeDb.GradeEntries
            .AsNoTracking()
            .Where(e => e.GradeSheetId == sheet.Id && e.IsActiveInRoster)
            .OrderBy(e => e.RosterOrderNumber)
            .ThenBy(e => e.SnapshotStudentCode)
            .ToListAsync(cancellationToken);

        return new ComponentGradeDocumentModel(
            SheetCode: sheet.Code,
            Status: sheet.ComponentStatus,
            ConfirmationVersion: sheet.ConfirmationVersion,
            InstitutionName: DefaultInstitutionName,
            AcademicYearName: admin.AcademicYearName,
            SemesterName: admin.SemesterName,
            FacultyName: admin.FacultyName,
            SubjectCode: admin.SubjectCode,
            SubjectName: admin.SubjectName,
            CourseOfferingCode: admin.CourseOfferingCode,
            ClassCode: admin.ClassCode,
            ClassName: admin.ClassName,
            ClassType: admin.ClassType,
            HasPractice: sheet.HasPractice,
            MainLecturerName: admin.MainLecturerName,
            SupportingLecturerNames: admin.SupportingLecturerNames,
            FacultyConfirmedByFullName: sheet.FacultyConfirmedByFullName,
            FacultyConfirmedAt: sheet.FacultyConfirmedAt,
            Rows: entries.Select(e => new ComponentGradeDocumentRowModel(
                RosterOrderNumber: e.RosterOrderNumber,
                StudentCode: e.SnapshotStudentCode,
                StudentFullName: e.SnapshotStudentFullName,
                SnapshotClassCode: e.SnapshotClassCode,
                RegularScore: e.RegularScore,
                PracticeScore: e.PracticeScore,
                MidtermScore: e.MidtermScore,
                RoundedBp: e.RoundedBp,
                IsBpEligible: e.IsBpEligible,
                IsFacultyConfirmed: e.IsFacultyConfirmed,
                IsUnlockedForCorrection: e.IsUnlockedForCorrection,
                EntryNote: e.EntryNote)).ToList());
    }

    private static GradeCorrectionRequestDto MapCorrectionRequestDto(
        GradeCorrectionRequest r,
        string sheetCode,
        string offeringCode,
        string subjectCode,
        string subjectName,
        string classCode,
        string facultyName,
        bool hasPractice,
        IReadOnlyList<GradeCorrectionRequestItem> items,
        bool canFacultyActOnSheet,
        bool canQldtReopen) =>
        new(
            Id: r.Id,
            Code: r.Code,
            GradeSheetId: r.GradeSheetId,
            GradeSheetCode: sheetCode,
            CourseOfferingId: r.CourseOfferingId,
            CourseOfferingCode: offeringCode,
            SubjectCode: subjectCode,
            SubjectName: subjectName,
            ClassCode: classCode,
            FacultyName: facultyName,
            HasPractice: hasPractice,
            Status: r.Status,
            RequestedByFullName: r.RequestedByFullName,
            RequestReason: r.RequestReason,
            RequestedAt: r.RequestedAt,
            FacultyReviewedByFullName: r.FacultyReviewedByFullName,
            FacultyReviewNote: r.FacultyReviewNote,
            FacultyReviewedAt: r.FacultyReviewedAt,
            QldtProcessedByFullName: r.QldtProcessedByFullName,
            QldtDecisionNote: r.QldtDecisionNote,
            QldtProcessedAt: r.QldtProcessedAt,
            ResubmittedByFullName: r.ResubmittedByFullName,
            ResubmissionNote: r.ResubmissionNote,
            ResubmittedAt: r.ResubmittedAt,
            CompletedByFullName: r.CompletedByFullName,
            CompletedAt: r.CompletedAt,
            CanCurrentUserReviewByFaculty: canFacultyActOnSheet && r.Status == GradeCorrectionRequestStatus.PendingFacultyReview,
            CanCurrentUserProcessByQldt: canQldtReopen && r.Status == GradeCorrectionRequestStatus.PendingQldtReopen,
            Items: items.Select(i => new GradeCorrectionRequestItemDto(
                Id: i.Id,
                GradeEntryId: i.GradeEntryId,
                StudentId: i.StudentId,
                StudentCode: i.SnapshotStudentCode,
                StudentFullName: i.SnapshotStudentFullName,
                CurrentRegularScore: i.CurrentRegularScore,
                CurrentPracticeScore: i.CurrentPracticeScore,
                CurrentMidtermScore: i.CurrentMidtermScore,
                CurrentRoundedBp: i.CurrentRoundedBp,
                ProposedRegularScore: i.ProposedRegularScore,
                ProposedPracticeScore: i.ProposedPracticeScore,
                ProposedMidtermScore: i.ProposedMidtermScore,
                ItemReason: i.ItemReason)).ToList());

    private Guid RequireActorUserId()
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            throw new UnauthorizedAppException();
        }

        return currentUser.UserId.Value;
    }
}
