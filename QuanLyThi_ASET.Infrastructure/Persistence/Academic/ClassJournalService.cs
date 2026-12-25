using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

/// <summary>
/// Implements Slice 3B: Electronic Class Journal Management (SRS FR-LOG-001..013, FR-TT-006..010, FR-ATT-002, DEC-ADR-018),
/// strictly separating ScheduledLesson (plan) from ActualLesson + ElectronicClassJournal + AttendanceRecord (execution),
/// enforcing RBAC + Data Scope across all 9 roles, capturing immutable Version Snapshots upon confirmation,
/// supporting controlled QLĐT reopening with mandatory reason, 4-category monitoring alerts, and in-memory Excel/PDF export.
/// </summary>
public sealed class ClassJournalService(
    AcademicDbContext academicDb,
    PersonnelDbContext personnelDb,
    AuditDbContext auditDb,
    ICurrentUserService currentUser,
    IDataScopeService dataScopeService,
    IAuditService auditService,
    IBusinessClock clock,
    IAttendanceSummarySynchronizer? attendanceSynchronizer = null) : IClassJournalService
{
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        WriteIndented = false
    };

    // =========================================================================
    // 1. CREATION CONTEXT FOR A COURSE OFFERING
    // =========================================================================

    public async Task<CourseJournalCreationContextDto> GetCourseJournalCreationContextAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var (scopedOfferings, selfLecturerId) = await BuildScopedCourseOfferingsQueryAsync(scope, cancellationToken);

        var offering = await scopedOfferings.FirstOrDefaultAsync(o => o.Id == courseOfferingId, cancellationToken);
        if (offering is null)
        {
            var rawExists = await academicDb.CourseOfferings.AsNoTracking().AnyAsync(o => o.Id == courseOfferingId, cancellationToken);
            if (rawExists)
            {
                throw new ForbiddenAccessException("Học phần này không nằm trong phạm vi phân công để xem hoặc lập Sổ đầu bài.");
            }

            throw new NotFoundAppException("Không tìm thấy Học phần.");
        }

        var subject = await academicDb.Subjects.AsNoTracking().IgnoreQueryFilters()
            .FirstAsync(s => s.Id == offering.SubjectId, cancellationToken);
        var schoolClass = await personnelDb.Classes.AsNoTracking().IgnoreQueryFilters()
            .FirstAsync(c => c.Id == offering.ClassId, cancellationToken);

        var activeOfferingLecturers = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => l.CourseOfferingId == offering.Id && l.IsActive)
            .OrderBy(l => l.Role)
            .ToListAsync(cancellationToken);

        var scheduledLessons = await academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(sl => sl.CourseOfferingId == offering.Id
                         && (sl.Status == ScheduledLessonStatus.Draft || sl.Status == ScheduledLessonStatus.Scheduled))
            .OrderBy(sl => sl.LessonDate)
            .ThenBy(sl => sl.StartPeriod)
            .ToListAsync(cancellationToken);

        var usedScheduledIds = await academicDb.ActualLessons
            .AsNoTracking()
            .Where(al => al.CourseOfferingId == offering.Id && al.ScheduledLessonId != null)
            .Select(al => al.ScheduledLessonId!.Value)
            .ToListAsync(cancellationToken);
        var usedSet = usedScheduledIds.ToHashSet();

        var pendingSlots = scheduledLessons.Where(sl => !usedSet.Contains(sl.Id)).ToList();
        var pendingSlotIds = pendingSlots.Select(sl => sl.Id).ToList();

        var slotLecturers = pendingSlotIds.Count == 0
            ? []
            : await academicDb.ScheduledLessonLecturers
                .AsNoTracking()
                .Where(sll => pendingSlotIds.Contains(sll.ScheduledLessonId))
                .ToListAsync(cancellationToken);

        var allLecturerIds = activeOfferingLecturers.Select(x => x.LecturerId)
            .Concat(pendingSlots.Select(x => x.MainLecturerId))
            .Concat(slotLecturers.Select(x => x.LecturerId))
            .Distinct()
            .ToList();

        var lecturerMap = await LoadLecturerDisplayMapAsync(allLecturerIds, cancellationToken);

        var offeringLecturerDtos = activeOfferingLecturers.Select(l =>
        {
            lecturerMap.TryGetValue(l.LecturerId, out var info);
            return new JournalLecturerItemDto(l.LecturerId, info.StaffCode ?? "—", info.FullName ?? "—", l.Role);
        }).ToList();

        var slotLecturersLookup = slotLecturers.ToLookup(x => x.ScheduledLessonId);
        var today = DateOnly.FromDateTime(clock.BusinessNow.DateTime);

        var pendingSlotDtos = pendingSlots.Select(sl =>
        {
            lecturerMap.TryGetValue(sl.MainLecturerId, out var mainInfo);

            // Authorized lecturers for this slot = active CourseOfferingLecturers UNION ScheduledLessonLecturers (DEC-ADR-018 / BQ-3B-01)
            var authorizedDict = new Dictionary<Guid, JournalLecturerItemDto>();
            foreach (var ol in offeringLecturerDtos)
            {
                authorizedDict[ol.LecturerId] = ol;
            }

            foreach (var sll in slotLecturersLookup[sl.Id])
            {
                if (!authorizedDict.ContainsKey(sll.LecturerId))
                {
                    lecturerMap.TryGetValue(sll.LecturerId, out var sInfo);
                    authorizedDict[sll.LecturerId] = new JournalLecturerItemDto(
                        sll.LecturerId,
                        sInfo.StaffCode ?? "—",
                        sInfo.FullName ?? "—",
                        sll.Role);
                }
            }

            return new PendingScheduledLessonSlotDto(
                ScheduledLessonId: sl.Id,
                LessonDate: sl.LessonDate,
                StartPeriod: sl.StartPeriod,
                EndPeriod: sl.EndPeriod,
                PeriodCount: sl.PeriodCount,
                LessonKind: sl.LessonKind,
                MainLecturerId: sl.MainLecturerId,
                MainLecturerCode: mainInfo.StaffCode ?? "—",
                MainLecturerName: mainInfo.FullName ?? "—",
                AuthorizedSlotLecturers: authorizedDict.Values.OrderBy(x => x.Role).ThenBy(x => x.FullName).ToList(),
                RoomOrLocationName: sl.RoomOrLocationName,
                PlannedContent: sl.PlannedContent,
                IsPastDue: sl.LessonDate < today);
        }).ToList();

        var activeRoster = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => s.CourseOfferingId == offering.Id && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(s => s.RosterOrderNumber)
            .Select(s => new JournalRosterStudentLookupDto(
                s.StudentId,
                s.RosterOrderNumber,
                s.SnapshotStudentCode,
                s.SnapshotStudentFullName,
                s.SnapshotClassCode))
            .ToListAsync(cancellationToken);

        var variancePolicy = await LoadPeriodVariancePolicyAsync(cancellationToken);

        return new CourseJournalCreationContextDto(
            CourseOfferingId: offering.Id,
            CourseOfferingCode: offering.Code,
            SubjectCode: subject.Code,
            SubjectName: subject.Name,
            ClassId: schoolClass.Id,
            ClassCode: schoolClass.Code,
            ClassName: schoolClass.Name,
            ClassType: schoolClass.Type,
            CourseOfferingStatus: offering.Status,
            CurrentUserLecturerId: selfLecturerId,
            OfferingAssignedLecturers: offeringLecturerDtos,
            PendingScheduledLessons: pendingSlotDtos,
            ActiveRosterStudents: activeRoster,
            PeriodVariancePolicy: variancePolicy);
    }

    // =========================================================================
    // 2. PAGED CLASS JOURNALS QUERY
    // =========================================================================

    public async Task<PagedResult<ClassJournalListItemDto>> GetClassJournalsPagedAsync(
        GetClassJournalsPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var joinedQuery = await BuildScopedJournalActualQueryAsync(scope, cancellationToken);

        if (query.CourseOfferingIdFilter.HasValue)
        {
            joinedQuery = joinedQuery.Where(x => x.Journal.CourseOfferingId == query.CourseOfferingIdFilter.Value);
        }

        if (query.ClassIdFilter.HasValue)
        {
            joinedQuery = joinedQuery.Where(x => x.Journal.ClassId == query.ClassIdFilter.Value);
        }

        if (query.StatusFilter.HasValue)
        {
            joinedQuery = joinedQuery.Where(x => x.Journal.Status == query.StatusFilter.Value);
        }

        if (query.LecturerIdFilter.HasValue)
        {
            var lecId = query.LecturerIdFilter.Value;
            joinedQuery = joinedQuery.Where(x =>
                x.Actual.TaughtByLecturerId == lecId
                || academicDb.ActualLessonLecturers.Any(all => all.ActualLessonId == x.Actual.Id && all.LecturerId == lecId));
        }

        if (query.SemesterIdFilter.HasValue)
        {
            var semId = query.SemesterIdFilter.Value;
            joinedQuery = joinedQuery.Where(x =>
                academicDb.CourseOfferings.Any(co => co.Id == x.Journal.CourseOfferingId && co.SemesterId == semId));
        }

        if (query.AcademicYearIdFilter.HasValue)
        {
            var yearId = query.AcademicYearIdFilter.Value;
            joinedQuery = joinedQuery.Where(x =>
                academicDb.CourseOfferings.Any(co =>
                    co.Id == x.Journal.CourseOfferingId
                    && academicDb.Semesters.Any(s => s.Id == co.SemesterId && s.AcademicYearId == yearId)));
        }

        if (query.FacultyIdFilter.HasValue)
        {
            var facId = query.FacultyIdFilter.Value;
            joinedQuery = joinedQuery.Where(x =>
                academicDb.CourseOfferings.Any(co =>
                    co.Id == x.Journal.CourseOfferingId
                    && academicDb.Subjects.Any(sub => sub.Id == co.SubjectId && sub.FacultyId == facId)));
        }

        if (query.FromDate.HasValue)
        {
            joinedQuery = joinedQuery.Where(x => x.Actual.ActualDate >= query.FromDate.Value);
        }

        if (query.ToDate.HasValue)
        {
            joinedQuery = joinedQuery.Where(x => x.Actual.ActualDate <= query.ToDate.Value);
        }

        if (query.OnlyScheduleDiscrepancies)
        {
            joinedQuery = joinedQuery.Where(x => x.Actual.HasScheduleDiscrepancy);
        }

        if (query.OnlyExceedingPeriodThreshold)
        {
            joinedQuery = joinedQuery.Where(x => x.Actual.ExceedsPeriodThreshold);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            joinedQuery = joinedQuery.Where(x =>
                x.Journal.LessonContent.Contains(term)
                || x.Actual.ActualRoomOrLocationName.Contains(term)
                || academicDb.CourseOfferings.Any(co =>
                    co.Id == x.Journal.CourseOfferingId
                    && (co.Code.Contains(term)
                        || academicDb.Subjects.Any(s => s.Id == co.SubjectId && (s.Code.Contains(term) || s.Name.Contains(term))))));
        }

        var totalCount = await joinedQuery.CountAsync(cancellationToken);

        var rows = await joinedQuery
            .OrderByDescending(x => x.Actual.ActualDate)
            .ThenByDescending(x => x.Actual.ActualStartPeriod)
            .ThenByDescending(x => x.Journal.CreatedAt)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        var dtos = await BuildJournalListItemDtosAsync(rows, cancellationToken);

        return new PagedResult<ClassJournalListItemDto>(
            dtos,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }

    // =========================================================================
    // 3. CLASS JOURNAL DETAIL QUERY
    // =========================================================================

    public async Task<ClassJournalDetailDto> GetClassJournalDetailAsync(
        Guid electronicClassJournalId,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var scopedQuery = await BuildScopedJournalActualQueryAsync(scope, cancellationToken);

        var pair = await scopedQuery.FirstOrDefaultAsync(
            x => x.Journal.Id == electronicClassJournalId,
            cancellationToken);

        if (pair is null)
        {
            var rawExists = await academicDb.ElectronicClassJournals
                .AsNoTracking()
                .AnyAsync(j => j.Id == electronicClassJournalId, cancellationToken);
            if (rawExists)
            {
                throw new ForbiddenAccessException("Sổ đầu bài này không nằm trong phạm vi dữ liệu được phân quyền.");
            }

            throw new NotFoundAppException("Không tìm thấy bản ghi Sổ đầu bài điện tử.");
        }

        var header = (await BuildJournalListItemDtosAsync([pair], cancellationToken)).Single();
        var journal = pair.Journal;
        var actual = pair.Actual;

        var actualLecturers = await academicDb.ActualLessonLecturers
            .AsNoTracking()
            .Where(x => x.ActualLessonId == actual.Id)
            .ToListAsync(cancellationToken);

        ScheduledLesson? planned = null;
        if (actual.ScheduledLessonId.HasValue)
        {
            planned = await academicDb.ScheduledLessons
                .AsNoTracking()
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(sl => sl.Id == actual.ScheduledLessonId.Value, cancellationToken);
        }

        var authorizedLecturerIds = await LoadAuthorizedLecturerIdsForOfferingAndSlotAsync(
            journal.CourseOfferingId,
            actual.ScheduledLessonId,
            cancellationToken);

        var allLookupLecturerIds = actualLecturers.Select(x => x.LecturerId)
            .Concat(authorizedLecturerIds)
            .Append(actual.TaughtByLecturerId)
            .Concat(actual.ReplacedLecturerId.HasValue ? [actual.ReplacedLecturerId.Value] : [])
            .Concat(planned is not null ? [planned.MainLecturerId] : [])
            .Distinct()
            .ToList();

        var lecturerMap = await LoadLecturerDisplayMapAsync(allLookupLecturerIds, cancellationToken);

        var supportingDtos = actualLecturers
            .Where(x => x.Role == LecturerAssignmentRole.Supporting)
            .Select(x =>
            {
                lecturerMap.TryGetValue(x.LecturerId, out var info);
                return new JournalLecturerItemDto(x.LecturerId, info.StaffCode ?? "—", info.FullName ?? "—", x.Role);
            })
            .ToList();

        var authorizedEditLecturers = authorizedLecturerIds
            .Select(id =>
            {
                lecturerMap.TryGetValue(id, out var info);
                return new JournalLecturerItemDto(id, info.StaffCode ?? "—", info.FullName ?? "—", LecturerAssignmentRole.Main);
            })
            .OrderBy(x => x.FullName)
            .ToList();

        PlannedScheduleComparisonDto? plannedDto = null;
        if (planned is not null)
        {
            lecturerMap.TryGetValue(planned.MainLecturerId, out var plMain);
            plannedDto = new PlannedScheduleComparisonDto(
                ScheduledLessonId: planned.Id,
                PlannedDate: planned.LessonDate,
                PlannedStartPeriod: planned.StartPeriod,
                PlannedEndPeriod: planned.EndPeriod,
                PlannedPeriodCount: planned.PeriodCount,
                LessonKind: planned.LessonKind,
                PlannedMainLecturerId: planned.MainLecturerId,
                PlannedMainLecturerName: plMain.FullName ?? "—",
                PlannedRoomOrLocationName: planned.RoomOrLocationName,
                PlannedContent: planned.PlannedContent);
        }

        var attendanceDtos = await academicDb.AttendanceRecords
            .AsNoTracking()
            .Where(r => r.ElectronicClassJournalId == journal.Id)
            .OrderBy(r => r.RosterOrderNumber)
            .ThenBy(r => r.SnapshotStudentCode)
            .Select(r => new AttendanceRecordItemDto(
                r.Id,
                r.StudentId,
                r.RosterOrderNumber,
                r.SnapshotStudentCode,
                r.SnapshotStudentFullName,
                r.SnapshotClassCode,
                r.Status,
                r.AttendedPeriods,
                r.ExcusedAbsentPeriods,
                r.UnexcusedAbsentPeriods,
                r.ExcusedAbsentPeriods + r.UnexcusedAbsentPeriods,
                r.AbsenceReasonOrNote))
            .ToListAsync(cancellationToken);

        var snapshotDtos = await academicDb.ClassJournalVersionSnapshots
            .AsNoTracking()
            .Where(s => s.ElectronicClassJournalId == journal.Id)
            .OrderByDescending(s => s.VersionNumber)
            .ThenByDescending(s => s.CapturedAt)
            .Select(s => new ClassJournalVersionSnapshotItemDto(
                s.Id,
                s.VersionNumber,
                s.SnapshotStage,
                s.SnapshotPayloadJson,
                s.CapturedAt,
                s.CapturedBy))
            .ToListAsync(cancellationToken);

        var eventDtos = await academicDb.ClassJournalConfirmationEvents
            .AsNoTracking()
            .Where(e => e.ElectronicClassJournalId == journal.Id)
            .OrderByDescending(e => e.OccurredAt)
            .Select(e => new ClassJournalConfirmationEventItemDto(
                e.Id,
                e.EventType,
                e.VersionNumber,
                e.FromStatus,
                e.ToStatus,
                e.ReasonOrNote,
                e.BeforeSummaryJson,
                e.AfterSummaryJson,
                e.OccurredAt,
                e.ActorUserName))
            .ToListAsync(cancellationToken);

        var offeringStatus = await academicDb.CourseOfferings
            .AsNoTracking()
            .Where(o => o.Id == journal.CourseOfferingId)
            .Select(o => o.Status)
            .FirstOrDefaultAsync(cancellationToken);

        var isOfferingOpenForOps = offeringStatus != CourseOfferingStatus.Closed;
        var myLecturerId = await ResolveCurrentLecturerIdAsync(cancellationToken);
        var isAuthorizedWriter = myLecturerId.HasValue
                                 && currentUser.HasPermission(PermissionCatalog.ClassJournal.WriteAndConfirm)
                                 && authorizedLecturerIds.Contains(myLecturerId.Value);

        var canEdit = isOfferingOpenForOps && journal.IsEditable && isAuthorizedWriter;
        var canConfirmAsLecturer = isOfferingOpenForOps
                                   && journal.IsEditable
                                   && currentUser.HasPermission(PermissionCatalog.ClassJournal.WriteAndConfirm)
                                   && myLecturerId.HasValue
                                   && myLecturerId.Value == actual.TaughtByLecturerId;

        var canVerifyAsClassManager = isOfferingOpenForOps
                                      && journal.Status == ClassJournalStatus.LecturerConfirmed
                                      && currentUser.HasPermission(PermissionCatalog.ClassJournal.VerifyClass)
                                      && await CanCurrentUserVerifyClassAsync(journal.ClassId, scope, cancellationToken);

        var canReopen = isOfferingOpenForOps
                        && journal.IsOfficiallyConfirmed
                        && currentUser.HasPermission(PermissionCatalog.ClassJournal.Reopen);

        var canDeleteDraft = isOfferingOpenForOps
                             && journal.Status == ClassJournalStatus.Draft
                             && journal.CurrentVersionNumber == 1
                             && journal.LecturerConfirmedAt is null
                             && isAuthorizedWriter;

        var replacedName = actual.ReplacedLecturerId.HasValue && lecturerMap.TryGetValue(actual.ReplacedLecturerId.Value, out var repInfo)
            ? repInfo.FullName
            : null;

        var variancePolicy = await LoadPeriodVariancePolicyAsync(cancellationToken);

        return new ClassJournalDetailDto(
            Header: header,
            ReplacedLecturerId: actual.ReplacedLecturerId,
            ReplacedLecturerName: replacedName,
            SubstituteOrAdHocReason: actual.SubstituteOrAdHocReason,
            ContentAdjustmentOrIncompleteReason: journal.ContentAdjustmentOrIncompleteReason,
            LearningAndDisciplineRemarks: journal.LearningAndDisciplineRemarks,
            GeneralNotes: journal.GeneralNotes,
            ClassManagerVerificationNote: journal.ClassManagerVerificationNote,
            LastReopenedAt: journal.LastReopenedAt,
            LastReopenedBy: journal.LastReopenedBy,
            LastReopenReason: journal.LastReopenReason,
            SupportingLecturers: supportingDtos,
            AuthorizedLecturersForEdit: authorizedEditLecturers,
            PlannedComparison: plannedDto,
            AttendanceRecords: attendanceDtos,
            VersionSnapshots: snapshotDtos,
            ConfirmationEvents: eventDtos,
            PeriodVariancePolicy: variancePolicy,
            CanCurrentUserEdit: canEdit,
            CanCurrentUserConfirmAsLecturer: canConfirmAsLecturer,
            CanCurrentUserVerifyAsClassManager: canVerifyAsClassManager,
            CanCurrentUserReopen: canReopen,
            CanCurrentUserDeleteDraft: canDeleteDraft);
    }

    // =========================================================================
    // 4. MONITORING SUMMARY & 4 ALERT CATEGORIES (FR-LOG-006..010)
    // =========================================================================

    public async Task<ClassJournalMonitoringSummaryDto> GetMonitoringSummaryAsync(
        GetClassJournalMonitoringSummaryQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var (scopedOfferings, _) = await BuildScopedCourseOfferingsQueryAsync(scope, cancellationToken);

        if (query.SemesterIdFilter.HasValue)
        {
            scopedOfferings = scopedOfferings.Where(o => o.SemesterId == query.SemesterIdFilter.Value);
        }

        if (query.ClassIdFilter.HasValue)
        {
            scopedOfferings = scopedOfferings.Where(o => o.ClassId == query.ClassIdFilter.Value);
        }

        if (query.CourseOfferingIdFilter.HasValue)
        {
            scopedOfferings = scopedOfferings.Where(o => o.Id == query.CourseOfferingIdFilter.Value);
        }

        if (query.FacultyIdFilter.HasValue)
        {
            var facId = query.FacultyIdFilter.Value;
            scopedOfferings = scopedOfferings.Where(o =>
                academicDb.Subjects.Any(sub => sub.Id == o.SubjectId && sub.FacultyId == facId));
        }

        var offerings = await scopedOfferings.ToListAsync(cancellationToken);
        if (offerings.Count == 0)
        {
            return new ClassJournalMonitoringSummaryDto(0, 0, 0, 0, 0, 0, 0, []);
        }

        var offeringMap = offerings.ToDictionary(o => o.Id);
        var offeringIds = offeringMap.Keys.ToList();
        var subjectIds = offerings.Select(o => o.SubjectId).Distinct().ToList();
        var classIds = offerings.Select(o => o.ClassId).Distinct().ToList();

        var subjects = await academicDb.Subjects
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(s => subjectIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var classes = await personnelDb.Classes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(c => classIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var today = DateOnly.FromDateTime(clock.BusinessNow.DateTime);

        // Load all active journals + actual lessons across these scoped offerings
        var journalPairs = await (
            from j in academicDb.ElectronicClassJournals.AsNoTracking()
            join al in academicDb.ActualLessons.AsNoTracking() on j.ActualLessonId equals al.Id
            where offeringIds.Contains(j.CourseOfferingId)
            orderby al.ActualDate descending, al.ActualStartPeriod descending
            select new JournalActualPair
            {
                Journal = j,
                Actual = al
            })
            .ToListAsync(cancellationToken);

        var linkedScheduledIds = journalPairs
            .Where(x => x.Actual.ScheduledLessonId.HasValue)
            .Select(x => x.Actual.ScheduledLessonId!.Value)
            .ToHashSet();

        // Category 1 (FR-LOG-007): Past ScheduledLessons (LessonDate < today, Status == Scheduled) without an ActualLesson
        var pastScheduledLessons = await academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(sl => offeringIds.Contains(sl.CourseOfferingId)
                         && sl.Status == ScheduledLessonStatus.Scheduled
                         && sl.LessonDate < today)
            .OrderByDescending(sl => sl.LessonDate)
            .ThenBy(sl => sl.StartPeriod)
            .ToListAsync(cancellationToken);

        var missingJournalSlots = pastScheduledLessons
            .Where(sl => !linkedScheduledIds.Contains(sl.Id))
            .ToList();

        var allLecturerIds = journalPairs.Select(x => x.Actual.TaughtByLecturerId)
            .Concat(missingJournalSlots.Select(x => x.MainLecturerId))
            .Distinct()
            .ToList();
        var lecturerMap = await LoadLecturerDisplayMapAsync(allLecturerIds, cancellationToken);

        var alerts = new List<ClassJournalMonitoringAlertItemDto>();

        // 1. Missing journals for past scheduled lessons (FR-LOG-007)
        foreach (var sl in missingJournalSlots)
        {
            var off = offeringMap[sl.CourseOfferingId];
            subjects.TryGetValue(off.SubjectId, out var sub);
            classes.TryGetValue(sl.ClassId, out var cls);
            lecturerMap.TryGetValue(sl.MainLecturerId, out var lec);

            alerts.Add(new ClassJournalMonitoringAlertItemDto(
                AlertKind: ClassJournalAlertKind.MissingJournalForPastSchedule,
                CourseOfferingId: off.Id,
                CourseOfferingCode: off.Code,
                SubjectName: sub?.Name ?? "—",
                ClassId: sl.ClassId,
                ClassCode: cls?.Code ?? "—",
                ClassType: cls?.Type ?? ClassType.Platoon,
                ScheduledLessonId: sl.Id,
                ElectronicClassJournalId: null,
                ReferenceDate: sl.LessonDate,
                StartPeriod: sl.StartPeriod,
                EndPeriod: sl.EndPeriod,
                PeriodCount: sl.PeriodCount,
                LecturerName: lec.FullName ?? "—",
                RoomOrLocationName: sl.RoomOrLocationName,
                JournalStatus: null,
                AlertDescription: $"Buổi lịch dự kiến ngày {sl.LessonDate:dd/MM/yyyy} (Tiết {sl.StartPeriod}–{sl.EndPeriod}) đã qua nhưng chưa được lập Sổ đầu bài.",
                ExplanationOrNote: sl.PlannedContent));
        }

        int unconfirmedCount = 0;
        int discrepancyCount = 0;
        int excessiveVarianceCount = 0;
        int pendingManagerVerifyCount = 0;
        int confirmedTotalCount = 0;
        int confirmedPeriodsTotal = 0;

        foreach (var pair in journalPairs)
        {
            var j = pair.Journal;
            var al = pair.Actual;
            var off = offeringMap[j.CourseOfferingId];
            subjects.TryGetValue(off.SubjectId, out var sub);
            classes.TryGetValue(j.ClassId, out var cls);
            lecturerMap.TryGetValue(al.TaughtByLecturerId, out var lec);

            if (j.IsOfficiallyConfirmed)
            {
                confirmedTotalCount++;
                confirmedPeriodsTotal += al.ActualPeriodCount;
            }

            if (j.Status == ClassJournalStatus.LecturerConfirmed)
            {
                pendingManagerVerifyCount++;
            }

            // 2. Unconfirmed journals (Draft or Reopened) (FR-LOG-008)
            if (j.Status is ClassJournalStatus.Draft or ClassJournalStatus.Reopened)
            {
                unconfirmedCount++;
                alerts.Add(new ClassJournalMonitoringAlertItemDto(
                    AlertKind: ClassJournalAlertKind.UnconfirmedJournal,
                    CourseOfferingId: off.Id,
                    CourseOfferingCode: off.Code,
                    SubjectName: sub?.Name ?? "—",
                    ClassId: j.ClassId,
                    ClassCode: cls?.Code ?? "—",
                    ClassType: cls?.Type ?? ClassType.Platoon,
                    ScheduledLessonId: al.ScheduledLessonId,
                    ElectronicClassJournalId: j.Id,
                    ReferenceDate: al.ActualDate,
                    StartPeriod: al.ActualStartPeriod,
                    EndPeriod: al.ActualEndPeriod,
                    PeriodCount: al.ActualPeriodCount,
                    LecturerName: lec.FullName ?? "—",
                    RoomOrLocationName: al.ActualRoomOrLocationName,
                    JournalStatus: j.Status,
                    AlertDescription: j.Status == ClassJournalStatus.Reopened
                        ? $"Sổ đầu bài đã được mở lại (v{j.CurrentVersionNumber}) và đang chờ Giảng viên xác nhận lại."
                        : "Đã tạo bản nháp Sổ đầu bài nhưng Giảng viên chưa bấm xác nhận buổi dạy.",
                    ExplanationOrNote: j.LastReopenReason));
            }

            // 3. Schedule discrepancy (FR-LOG-009)
            if (al.HasScheduleDiscrepancy)
            {
                discrepancyCount++;
                alerts.Add(new ClassJournalMonitoringAlertItemDto(
                    AlertKind: ClassJournalAlertKind.ScheduleDiscrepancy,
                    CourseOfferingId: off.Id,
                    CourseOfferingCode: off.Code,
                    SubjectName: sub?.Name ?? "—",
                    ClassId: j.ClassId,
                    ClassCode: cls?.Code ?? "—",
                    ClassType: cls?.Type ?? ClassType.Platoon,
                    ScheduledLessonId: al.ScheduledLessonId,
                    ElectronicClassJournalId: j.Id,
                    ReferenceDate: al.ActualDate,
                    StartPeriod: al.ActualStartPeriod,
                    EndPeriod: al.ActualEndPeriod,
                    PeriodCount: al.ActualPeriodCount,
                    LecturerName: lec.FullName ?? "—",
                    RoomOrLocationName: al.ActualRoomOrLocationName,
                    JournalStatus: j.Status,
                    AlertDescription: al.DiscrepancySummary ?? "Thông tin buổi học thực tế khác biệt với lịch dự kiến.",
                    ExplanationOrNote: al.SubstituteOrAdHocReason));
            }

            // 4. Excessive period variance (FR-LOG-010)
            if (al.ExceedsPeriodThreshold)
            {
                excessiveVarianceCount++;
                alerts.Add(new ClassJournalMonitoringAlertItemDto(
                    AlertKind: ClassJournalAlertKind.ExcessivePeriodVariance,
                    CourseOfferingId: off.Id,
                    CourseOfferingCode: off.Code,
                    SubjectName: sub?.Name ?? "—",
                    ClassId: j.ClassId,
                    ClassCode: cls?.Code ?? "—",
                    ClassType: cls?.Type ?? ClassType.Platoon,
                    ScheduledLessonId: al.ScheduledLessonId,
                    ElectronicClassJournalId: j.Id,
                    ReferenceDate: al.ActualDate,
                    StartPeriod: al.ActualStartPeriod,
                    EndPeriod: al.ActualEndPeriod,
                    PeriodCount: al.ActualPeriodCount,
                    LecturerName: lec.FullName ?? "—",
                    RoomOrLocationName: al.ActualRoomOrLocationName,
                    JournalStatus: j.Status,
                    AlertDescription: $"Số tiết thực tế ({al.ActualPeriodCount} tiết) vượt giới hạn tiêu chuẩn và có ghi nhận giải trình.",
                    ExplanationOrNote: al.PeriodVarianceExplanation));
            }
        }

        var filteredAlerts = query.AlertKindFilter.HasValue
            ? alerts.Where(a => a.AlertKind == query.AlertKindFilter.Value).ToList()
            : alerts;

        return new ClassJournalMonitoringSummaryDto(
            MissingJournalPastLessonsCount: missingJournalSlots.Count,
            UnconfirmedJournalsCount: unconfirmedCount,
            ScheduleDiscrepancyJournalsCount: discrepancyCount,
            ExcessivePeriodVarianceJournalsCount: excessiveVarianceCount,
            PendingClassManagerVerificationCount: pendingManagerVerifyCount,
            ConfirmedJournalsTotalCount: confirmedTotalCount,
            ConfirmedPeriodsTotalCount: confirmedPeriodsTotal,
            Alerts: filteredAlerts
                .OrderByDescending(a => a.ReferenceDate)
                .ThenBy(a => a.AlertKind)
                .Take(150)
                .ToList());
    }

    // =========================================================================
    // 5. EXPORT CLASS JOURNALS TO EXCEL (.XLSX) OR PDF IN-MEMORY (FR-LOG-013)
    // =========================================================================

    public async Task<ExportedFileDto> ExportClassJournalsReportAsync(
        ExportClassJournalsReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var joinedQuery = await BuildScopedJournalActualQueryAsync(scope, cancellationToken);

        if (query.ElectronicClassJournalId.HasValue)
        {
            var targetId = query.ElectronicClassJournalId.Value;
            joinedQuery = joinedQuery.Where(x => x.Journal.Id == targetId);
        }
        else
        {
            if (query.CourseOfferingIdFilter.HasValue)
            {
                joinedQuery = joinedQuery.Where(x => x.Journal.CourseOfferingId == query.CourseOfferingIdFilter.Value);
            }

            if (query.ClassIdFilter.HasValue)
            {
                joinedQuery = joinedQuery.Where(x => x.Journal.ClassId == query.ClassIdFilter.Value);
            }

            if (query.StatusFilter.HasValue)
            {
                joinedQuery = joinedQuery.Where(x => x.Journal.Status == query.StatusFilter.Value);
            }

            if (query.SemesterIdFilter.HasValue)
            {
                var semId = query.SemesterIdFilter.Value;
                joinedQuery = joinedQuery.Where(x =>
                    academicDb.CourseOfferings.Any(co => co.Id == x.Journal.CourseOfferingId && co.SemesterId == semId));
            }

            if (query.FacultyIdFilter.HasValue)
            {
                var facId = query.FacultyIdFilter.Value;
                joinedQuery = joinedQuery.Where(x =>
                    academicDb.CourseOfferings.Any(co =>
                        co.Id == x.Journal.CourseOfferingId
                        && academicDb.Subjects.Any(sub => sub.Id == co.SubjectId && sub.FacultyId == facId)));
            }

            if (query.FromDate.HasValue)
            {
                joinedQuery = joinedQuery.Where(x => x.Actual.ActualDate >= query.FromDate.Value);
            }

            if (query.ToDate.HasValue)
            {
                joinedQuery = joinedQuery.Where(x => x.Actual.ActualDate <= query.ToDate.Value);
            }
        }

        var rows = await joinedQuery
            .OrderBy(x => x.Actual.ActualDate)
            .ThenBy(x => x.Actual.ActualStartPeriod)
            .ToListAsync(cancellationToken);

        if (query.ElectronicClassJournalId.HasValue && rows.Count == 0)
        {
            var rawExists = await academicDb.ElectronicClassJournals
                .AsNoTracking()
                .AnyAsync(j => j.Id == query.ElectronicClassJournalId.Value, cancellationToken);
            if (rawExists)
            {
                throw new ForbiddenAccessException("Bạn không có quyền xuất dữ liệu Sổ đầu bài ngoài phạm vi phân công.");
            }

            throw new NotFoundAppException("Không tìm thấy Sổ đầu bài cần xuất báo cáo.");
        }

        var journalDtos = await BuildJournalListItemDtosAsync(rows, cancellationToken);
        var journalIds = journalDtos.Select(x => x.ElectronicClassJournalId).ToList();

        var absentRecords = journalIds.Count == 0
            ? []
            : await academicDb.AttendanceRecords
                .AsNoTracking()
                .Where(r => journalIds.Contains(r.ElectronicClassJournalId) && r.Status != LessonAttendanceStatus.Present)
                .OrderBy(r => r.RosterOrderNumber)
                .Select(r => new
                {
                    r.ElectronicClassJournalId,
                    Dto = new AttendanceRecordItemDto(
                        r.Id,
                        r.StudentId,
                        r.RosterOrderNumber,
                        r.SnapshotStudentCode,
                        r.SnapshotStudentFullName,
                        r.SnapshotClassCode,
                        r.Status,
                        r.AttendedPeriods,
                        r.ExcusedAbsentPeriods,
                        r.UnexcusedAbsentPeriods,
                        r.ExcusedAbsentPeriods + r.UnexcusedAbsentPeriods,
                        r.AbsenceReasonOrNote)
                })
                .ToListAsync(cancellationToken);

        var absencesDict = absentRecords
            .GroupBy(x => x.ElectronicClassJournalId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<AttendanceRecordItemDto>)g.Select(x => x.Dto).ToList());

        var now = clock.BusinessNow;
        var actor = currentUser.FullName ?? currentUser.UserName ?? "system";
        var stamp = now.ToString("yyyyMMdd_HHmm");

        ExportedFileDto exported;
        if (query.Format == ClassJournalExportFormat.ExcelXlsx)
        {
            var bytes = ClassJournalReportExporter.BuildExcelWorkbook(journalDtos, absencesDict, now, actor);
            exported = new ExportedFileDto(
                FileName: $"SoDauBai_ASET_{stamp}.xlsx",
                ContentType: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                Content: bytes);
        }
        else
        {
            var bytes = ClassJournalReportExporter.BuildTabularPdf(journalDtos, absencesDict, now, actor);
            exported = new ExportedFileDto(
                FileName: $"SoDauBai_ASET_{stamp}.pdf",
                ContentType: "application/pdf",
                Content: bytes);
        }

        await auditService.RecordAsync(
            "CLASS_JOURNAL_REPORT_EXPORTED",
            "ElectronicClassJournalReport",
            query.ElectronicClassJournalId?.ToString() ?? "FilteredBatch",
            afterState: new
            {
                Format = query.Format.ToString(),
                ExportedJournalsCount = journalDtos.Count,
                exported.FileName
            },
            cancellationToken: cancellationToken);

        return exported;
    }

    // =========================================================================
    // 6. CREATE ELECTRONIC CLASS JOURNAL ENTRY (FR-LOG-001..004, FR-TT-009..010)
    // =========================================================================

    public async Task<Guid> CreateClassJournalAsync(
        CreateClassJournalCommand command,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        offering.EnsureNotClosed();
        Guard.Ensure(
            offering.Status != CourseOfferingStatus.Draft,
            "JOURNAL_OFFERING_NOT_OPEN",
            "Không thể lập Sổ đầu bài cho Học phần còn ở trạng thái Bản nháp (DRAFT) chưa mở chính thức.");

        ScheduledLesson? linkedScheduledLesson = null;
        if (command.ScheduledLessonId.HasValue)
        {
            linkedScheduledLesson = await academicDb.ScheduledLessons
                .AsNoTracking()
                .FirstOrDefaultAsync(sl => sl.Id == command.ScheduledLessonId.Value, cancellationToken)
                ?? throw new NotFoundAppException("Không tìm thấy buổi học dự kiến được chọn.");

            var alreadyHasJournal = await academicDb.ActualLessons
                .AsNoTracking()
                .AnyAsync(al => al.ScheduledLessonId == linkedScheduledLesson.Id, cancellationToken);

            Guard.Ensure(
                !alreadyHasJournal,
                "JOURNAL_SCHEDULED_SLOT_ALREADY_RECORDED",
                $"Buổi học dự kiến ngày {linkedScheduledLesson.LessonDate:dd/MM/yyyy} (Tiết {linkedScheduledLesson.StartPeriod}–{linkedScheduledLesson.EndPeriod}) đã được lập Sổ đầu bài trước đó.");
        }

        var authorizedLecturerIds = await LoadAuthorizedLecturerIdsForOfferingAndSlotAsync(
            offering.Id,
            linkedScheduledLesson?.Id,
            cancellationToken);

        var actorLecturerId = await RequireAuthorizedWriterLecturerAsync(authorizedLecturerIds, cancellationToken);

        var supportingIds = NormalizeSupportingIds(command.TaughtByLecturerId, command.SupportingLecturerIds);
        ActualLesson.ValidateLecturerAuthorityForOffering(
            command.TaughtByLecturerId,
            supportingIds,
            authorizedLecturerIds);

        await EnsureLecturersExistAndActiveAsync(supportingIds.Prepend(command.TaughtByLecturerId).ToList(), cancellationToken);

        var maxPeriodsPerDay = await LoadMaxPeriodsPerDayAsync(cancellationToken);
        var variancePolicy = await LoadPeriodVariancePolicyAsync(cancellationToken);
        var now = clock.BusinessNow;
        var actorName = currentUser.UserName ?? "system";

        var actualLesson = ActualLesson.Create(
            courseOfferingId: offering.Id,
            classId: offering.ClassId,
            linkedScheduledLesson: linkedScheduledLesson,
            originType: command.OriginType,
            actualDate: command.ActualDate,
            actualStartPeriod: command.ActualStartPeriod,
            actualEndPeriod: command.ActualEndPeriod,
            taughtByLecturerId: command.TaughtByLecturerId,
            isSubstituteTeaching: command.IsSubstituteTeaching,
            replacedLecturerId: command.ReplacedLecturerId,
            substituteOrAdHocReason: command.SubstituteOrAdHocReason,
            actualRoomOrLocationName: command.ActualRoomOrLocationName,
            periodVarianceExplanation: command.PeriodVarianceExplanation,
            variancePolicy: variancePolicy,
            now: now,
            actor: actorName,
            maxPeriodsPerDay: maxPeriodsPerDay);

        var activeRoster = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => s.CourseOfferingId == offering.Id && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        var journalId = Guid.NewGuid();
        var attendanceRecords = BuildValidatedAttendanceRecordsForNewJournal(
            journalId,
            actualLesson.Id,
            offering.Id,
            actualLesson.ActualPeriodCount,
            activeRoster,
            command.AttendanceInputs,
            now,
            actorName);

        var journal = ElectronicClassJournal.CreateDraft(
            actualLessonId: actualLesson.Id,
            courseOfferingId: offering.Id,
            classId: offering.ClassId,
            lessonContent: command.LessonContent,
            contentCompletionStatus: command.ContentCompletionStatus,
            contentAdjustmentOrIncompleteReason: command.ContentAdjustmentOrIncompleteReason,
            learningAndDisciplineRemarks: command.LearningAndDisciplineRemarks,
            generalNotes: command.GeneralNotes,
            attendanceRecords: attendanceRecords,
            expectedActiveRosterCount: activeRoster.Count,
            now: now,
            actor: actorName,
            explicitId: journalId);

        academicDb.ActualLessons.Add(actualLesson);
        academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(
            actualLesson.Id,
            command.TaughtByLecturerId,
            LecturerAssignmentRole.Main));

        foreach (var supId in supportingIds)
        {
            academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(
                actualLesson.Id,
                supId,
                LecturerAssignmentRole.Supporting));
        }

        academicDb.ElectronicClassJournals.Add(journal);
        academicDb.AttendanceRecords.AddRange(attendanceRecords);

        var createdSummaryJson = await BuildJournalVersionSnapshotJsonAsync(
            offering,
            actualLesson,
            supportingIds,
            journal,
            attendanceRecords,
            cancellationToken);

        academicDb.ClassJournalConfirmationEvents.Add(ClassJournalConfirmationEvent.Record(
            electronicClassJournalId: journal.Id,
            courseOfferingId: offering.Id,
            eventType: ClassJournalEventType.Created,
            versionNumber: journal.CurrentVersionNumber,
            fromStatus: null,
            toStatus: journal.Status,
            reasonOrNote: actualLesson.SubstituteOrAdHocReason,
            beforeSummaryJson: null,
            afterSummaryJson: createdSummaryJson,
            occurredAt: now,
            actorUserName: actorName,
            actorUserId: currentUser.UserId));

        if (command.ConfirmImmediately)
        {
            if (actorLecturerId != actualLesson.TaughtByLecturerId)
            {
                throw new ForbiddenAccessException(
                    "Chỉ Giảng viên trực tiếp đứng lớp giảng dạy buổi học mới có quyền xác nhận ngay Sổ đầu bài (FR-LOG-004).");
            }

            var (snapshot, confirmEvent) = journal.ConfirmByLecturer(
                actorLecturerId: actorLecturerId,
                taughtByLecturerIdOnActualLesson: actualLesson.TaughtByLecturerId,
                actorUserId: currentUser.UserId,
                actorName: actorName,
                snapshotPayloadJson: createdSummaryJson,
                now: now);

            academicDb.ClassJournalVersionSnapshots.Add(snapshot);
            academicDb.ClassJournalConfirmationEvents.Add(confirmEvent);
        }

        // Automatically advance CourseOffering from Open -> Teaching when teaching actually begins
        if (offering.Status == CourseOfferingStatus.Open)
        {
            var activeMainCount = await academicDb.CourseOfferingLecturers
                .CountAsync(l => l.CourseOfferingId == offering.Id && l.IsActive && l.Role == LecturerAssignmentRole.Main, cancellationToken);
            if (activeMainCount == 1)
            {
                offering.TransitionTo(CourseOfferingStatus.Teaching, activeMainCount, now, actorName);
            }
        }

        await academicDb.SaveChangesAsync(cancellationToken);

        if (attendanceSynchronizer is not null)
        {
            await attendanceSynchronizer.SynchronizeCourseOfferingSummariesAsync(offering.Id, cancellationToken);
        }

        await auditService.RecordAsync(
            command.ConfirmImmediately ? "CLASS_JOURNAL_CREATED_AND_CONFIRMED" : "CLASS_JOURNAL_CREATED",
            "ElectronicClassJournal",
            journal.Id.ToString(),
            afterState: new
            {
                OfferingCode = offering.Code,
                actualLesson.ScheduledLessonId,
                OriginType = actualLesson.OriginType.ToString(),
                ActualDate = actualLesson.ActualDate.ToString("yyyy-MM-dd"),
                actualLesson.ActualStartPeriod,
                actualLesson.ActualEndPeriod,
                actualLesson.ActualPeriodCount,
                actualLesson.ActualRoomOrLocationName,
                actualLesson.HasScheduleDiscrepancy,
                actualLesson.ExceedsPeriodThreshold,
                journal.RosterCount,
                journal.PresentCount,
                journal.AbsentCount,
                Status = journal.Status.ToString(),
                journal.CurrentVersionNumber
            },
            reason: actualLesson.PeriodVarianceExplanation ?? actualLesson.SubstituteOrAdHocReason,
            cancellationToken: cancellationToken);

        return journal.Id;
    }

    // =========================================================================
    // 7. UPDATE DRAFT OR REOPENED CLASS JOURNAL (FR-LOG-002..003, FR-LOG-011)
    // =========================================================================

    public async Task UpdateClassJournalAsync(
        UpdateClassJournalCommand command,
        CancellationToken cancellationToken = default)
    {
        var journal = await academicDb.ElectronicClassJournals
            .FirstOrDefaultAsync(j => j.Id == command.ElectronicClassJournalId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Sổ đầu bài cần cập nhật.");

        // Enforce post-confirmation immutability immediately before touching anything!
        journal.EnsureEditable();

        var offering = await academicDb.CourseOfferings
            .FirstAsync(o => o.Id == journal.CourseOfferingId, cancellationToken);
        offering.EnsureNotClosed();

        var actualLesson = await academicDb.ActualLessons
            .FirstAsync(al => al.Id == journal.ActualLessonId, cancellationToken);

        ScheduledLesson? linkedScheduledLesson = null;
        if (command.ScheduledLessonId.HasValue)
        {
            linkedScheduledLesson = await academicDb.ScheduledLessons
                .AsNoTracking()
                .FirstOrDefaultAsync(sl => sl.Id == command.ScheduledLessonId.Value, cancellationToken)
                ?? throw new NotFoundAppException("Không tìm thấy buổi học dự kiến được chọn.");

            var usedByOther = await academicDb.ActualLessons
                .AsNoTracking()
                .AnyAsync(al => al.ScheduledLessonId == linkedScheduledLesson.Id && al.Id != actualLesson.Id, cancellationToken);

            Guard.Ensure(
                !usedByOther,
                "JOURNAL_SCHEDULED_SLOT_ALREADY_RECORDED",
                "Buổi học dự kiến này đã được gắn với một Sổ đầu bài khác.");
        }

        var authorizedLecturerIds = await LoadAuthorizedLecturerIdsForOfferingAndSlotAsync(
            offering.Id,
            linkedScheduledLesson?.Id ?? actualLesson.ScheduledLessonId,
            cancellationToken);

        await RequireAuthorizedWriterLecturerAsync(authorizedLecturerIds, cancellationToken);

        var supportingIds = NormalizeSupportingIds(command.TaughtByLecturerId, command.SupportingLecturerIds);
        ActualLesson.ValidateLecturerAuthorityForOffering(
            command.TaughtByLecturerId,
            supportingIds,
            authorizedLecturerIds);

        await EnsureLecturersExistAndActiveAsync(supportingIds.Prepend(command.TaughtByLecturerId).ToList(), cancellationToken);

        var existingLecturers = await academicDb.ActualLessonLecturers
            .Where(x => x.ActualLessonId == actualLesson.Id)
            .ToListAsync(cancellationToken);

        var existingAttendance = await academicDb.AttendanceRecords
            .Where(r => r.ElectronicClassJournalId == journal.Id)
            .OrderBy(r => r.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        var oldSupIds = existingLecturers
            .Where(x => x.Role == LecturerAssignmentRole.Supporting)
            .Select(x => x.LecturerId)
            .ToList();

        var beforeJson = await BuildJournalVersionSnapshotJsonAsync(
            offering,
            actualLesson,
            oldSupIds,
            journal,
            existingAttendance,
            cancellationToken);

        var maxPeriodsPerDay = await LoadMaxPeriodsPerDayAsync(cancellationToken);
        var variancePolicy = await LoadPeriodVariancePolicyAsync(cancellationToken);
        var now = clock.BusinessNow;
        var actorName = currentUser.UserName ?? "system";

        actualLesson.UpdateExecutionDetails(
            linkedScheduledLesson: linkedScheduledLesson,
            originType: command.OriginType,
            actualDate: command.ActualDate,
            actualStartPeriod: command.ActualStartPeriod,
            actualEndPeriod: command.ActualEndPeriod,
            taughtByLecturerId: command.TaughtByLecturerId,
            isSubstituteTeaching: command.IsSubstituteTeaching,
            replacedLecturerId: command.ReplacedLecturerId,
            substituteOrAdHocReason: command.SubstituteOrAdHocReason,
            actualRoomOrLocationName: command.ActualRoomOrLocationName,
            periodVarianceExplanation: command.PeriodVarianceExplanation,
            variancePolicy: variancePolicy,
            now: now,
            actor: actorName,
            maxPeriodsPerDay: maxPeriodsPerDay);

        // Synchronize ActualLessonLecturers
        if (existingLecturers.Count > 0)
        {
            academicDb.ActualLessonLecturers.RemoveRange(existingLecturers);
            await academicDb.SaveChangesAsync(cancellationToken);
        }

        academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(
            actualLesson.Id,
            command.TaughtByLecturerId,
            LecturerAssignmentRole.Main));

        foreach (var supId in supportingIds)
        {
            academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(
                actualLesson.Id,
                supId,
                LecturerAssignmentRole.Supporting));
        }

        // Update AttendanceRecords against active roster
        var activeRoster = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => s.CourseOfferingId == offering.Id && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        Guard.Ensure(
            command.AttendanceInputs.Count == activeRoster.Count,
            "JOURNAL_ATTENDANCE_ROSTER_COUNT_MISMATCH",
            $"Danh sách điểm danh gửi lên ({command.AttendanceInputs.Count} học viên) không khớp với sĩ số học viên đang active của Học phần ({activeRoster.Count} học viên).");

        var inputsByStudent = new Dictionary<Guid, StudentAttendanceInputDto>();
        foreach (var inp in command.AttendanceInputs)
        {
            Guard.Ensure(
                inputsByStudent.TryAdd(inp.StudentId, inp),
                "JOURNAL_DUPLICATE_STUDENT_ATTENDANCE",
                "Danh sách điểm danh chứa học viên bị trùng lặp.");
        }

        var existingByStudent = existingAttendance.ToDictionary(r => r.StudentId);
        var updatedAttendanceList = new List<AttendanceRecord>(activeRoster.Count);

        foreach (var rosterStudent in activeRoster)
        {
            if (!inputsByStudent.TryGetValue(rosterStudent.StudentId, out var input))
            {
                throw new DomainException(
                    "JOURNAL_MISSING_ROSTER_STUDENT_ATTENDANCE",
                    $"Thiếu thông tin điểm danh của học viên '{rosterStudent.SnapshotStudentCode} - {rosterStudent.SnapshotStudentFullName}'.");
            }

            if (existingByStudent.TryGetValue(rosterStudent.StudentId, out var existingRecord))
            {
                existingRecord.UpdateAttendance(
                    journal,
                    actualLesson.ActualPeriodCount,
                    input.Status,
                    input.AttendedPeriods,
                    input.ExcusedAbsentPeriods,
                    input.UnexcusedAbsentPeriods,
                    input.AbsenceReasonOrNote,
                    now,
                    actorName);
                updatedAttendanceList.Add(existingRecord);
            }
            else
            {
                var addedRecord = AttendanceRecord.Create(
                    journal.Id,
                    actualLesson.Id,
                    offering.Id,
                    rosterStudent.StudentId,
                    rosterStudent.RosterOrderNumber,
                    rosterStudent.SnapshotStudentCode,
                    rosterStudent.SnapshotStudentFullName,
                    rosterStudent.SnapshotClassCode,
                    actualLesson.ActualPeriodCount,
                    input.Status,
                    input.AttendedPeriods,
                    input.ExcusedAbsentPeriods,
                    input.UnexcusedAbsentPeriods,
                    input.AbsenceReasonOrNote,
                    now,
                    actorName);
                academicDb.AttendanceRecords.Add(addedRecord);
                updatedAttendanceList.Add(addedRecord);
            }
        }

        var afterJson = await BuildJournalVersionSnapshotJsonAsync(
            offering,
            actualLesson,
            supportingIds,
            journal,
            updatedAttendanceList,
            cancellationToken);

        var updateEvent = journal.UpdateDraftOrReopened(
            lessonContent: command.LessonContent,
            contentCompletionStatus: command.ContentCompletionStatus,
            contentAdjustmentOrIncompleteReason: command.ContentAdjustmentOrIncompleteReason,
            learningAndDisciplineRemarks: command.LearningAndDisciplineRemarks,
            generalNotes: command.GeneralNotes,
            attendanceRecords: updatedAttendanceList,
            expectedActiveRosterCount: activeRoster.Count,
            actorUserId: currentUser.UserId,
            actorName: actorName,
            beforeSummaryJson: beforeJson,
            afterSummaryJson: afterJson,
            now: now);

        academicDb.ClassJournalConfirmationEvents.Add(updateEvent);
        await academicDb.SaveChangesAsync(cancellationToken);

        if (attendanceSynchronizer is not null)
        {
            await attendanceSynchronizer.SynchronizeCourseOfferingSummariesAsync(offering.Id, cancellationToken);
        }

        await auditService.RecordAsync(
            journal.Status == ClassJournalStatus.Reopened ? "CLASS_JOURNAL_UPDATED_AFTER_REOPEN" : "CLASS_JOURNAL_UPDATED",
            "ElectronicClassJournal",
            journal.Id.ToString(),
            beforeState: beforeJson,
            afterState: afterJson,
            reason: journal.LastReopenReason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 8. LECTURER CONFIRMS CLASS JOURNAL (FR-LOG-004, FR-LOG-011..012)
    // =========================================================================

    public async Task ConfirmClassJournalByLecturerAsync(
        ConfirmClassJournalByLecturerCommand command,
        CancellationToken cancellationToken = default)
    {
        var journal = await academicDb.ElectronicClassJournals
            .FirstOrDefaultAsync(j => j.Id == command.ElectronicClassJournalId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Sổ đầu bài cần xác nhận.");

        var offering = await academicDb.CourseOfferings
            .FirstAsync(o => o.Id == journal.CourseOfferingId, cancellationToken);
        offering.EnsureNotClosed();

        var actualLesson = await academicDb.ActualLessons
            .AsNoTracking()
            .FirstAsync(al => al.Id == journal.ActualLessonId, cancellationToken);

        var actorLecturerId = await ResolveCurrentLecturerIdAsync(cancellationToken);
        if (!actorLecturerId.HasValue || actorLecturerId.Value != actualLesson.TaughtByLecturerId)
        {
            throw new ForbiddenAccessException(
                "Chỉ Giảng viên trực tiếp đứng lớp giảng dạy buổi học đó mới được phép xác nhận Sổ đầu bài (FR-LOG-004).");
        }

        journal.EnsureEditable();

        var supportingIds = await academicDb.ActualLessonLecturers
            .AsNoTracking()
            .Where(x => x.ActualLessonId == actualLesson.Id && x.Role == LecturerAssignmentRole.Supporting)
            .Select(x => x.LecturerId)
            .ToListAsync(cancellationToken);

        var attendanceRecords = await academicDb.AttendanceRecords
            .AsNoTracking()
            .Where(r => r.ElectronicClassJournalId == journal.Id)
            .OrderBy(r => r.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        var now = clock.BusinessNow;
        var actorName = currentUser.UserName ?? "system";
        var previousStatus = journal.Status;

        var snapshotPayloadJson = await BuildJournalVersionSnapshotJsonAsync(
            offering,
            actualLesson,
            supportingIds,
            journal,
            attendanceRecords,
            cancellationToken,
            overrideStatusForSnapshot: ClassJournalStatus.LecturerConfirmed,
            overrideVersionForSnapshot: previousStatus == ClassJournalStatus.Reopened
                ? journal.CurrentVersionNumber + 1
                : journal.CurrentVersionNumber);

        var (snapshot, confirmEvent) = journal.ConfirmByLecturer(
            actorLecturerId: actorLecturerId.Value,
            taughtByLecturerIdOnActualLesson: actualLesson.TaughtByLecturerId,
            actorUserId: currentUser.UserId,
            actorName: actorName,
            snapshotPayloadJson: snapshotPayloadJson,
            now: now);

        academicDb.ClassJournalVersionSnapshots.Add(snapshot);
        academicDb.ClassJournalConfirmationEvents.Add(confirmEvent);
        await academicDb.SaveChangesAsync(cancellationToken);

        if (attendanceSynchronizer is not null)
        {
            await attendanceSynchronizer.SynchronizeCourseOfferingSummariesAsync(offering.Id, cancellationToken);
        }

        await auditService.RecordAsync(
            "CLASS_JOURNAL_LECTURER_CONFIRMED",
            "ElectronicClassJournal",
            journal.Id.ToString(),
            beforeState: new { PreviousStatus = previousStatus.ToString() },
            afterState: new
            {
                OfferingCode = offering.Code,
                Status = journal.Status.ToString(),
                VersionNumber = journal.CurrentVersionNumber,
                SnapshotId = snapshot.Id,
                journal.PresentCount,
                journal.AbsentCount
            },
            reason: previousStatus == ClassJournalStatus.Reopened ? journal.LastReopenReason : null,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 9. CLASS MANAGER / HOMEROOM VERIFIES CONFIRMED JOURNAL (FR-LOG-005)
    // =========================================================================

    public async Task VerifyClassJournalByClassManagerAsync(
        VerifyClassJournalByClassManagerCommand command,
        CancellationToken cancellationToken = default)
    {
        var journal = await academicDb.ElectronicClassJournals
            .FirstOrDefaultAsync(j => j.Id == command.ElectronicClassJournalId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Sổ đầu bài cần kiểm tra xác nhận.");

        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var hasClassAuthority = await CanCurrentUserVerifyClassAsync(journal.ClassId, scope, cancellationToken);
        if (!hasClassAuthority)
        {
            throw new ForbiddenAccessException(
                "Bạn không có phân công quản lý / chủ nhiệm hiệu lực đối với lớp của Sổ đầu bài này (FR-IAM-004, FR-LOG-005).");
        }

        var offering = await academicDb.CourseOfferings
            .AsNoTracking()
            .FirstAsync(o => o.Id == journal.CourseOfferingId, cancellationToken);
        offering.EnsureNotClosed();

        var actualLesson = await academicDb.ActualLessons
            .AsNoTracking()
            .FirstAsync(al => al.Id == journal.ActualLessonId, cancellationToken);

        var supportingIds = await academicDb.ActualLessonLecturers
            .AsNoTracking()
            .Where(x => x.ActualLessonId == actualLesson.Id && x.Role == LecturerAssignmentRole.Supporting)
            .Select(x => x.LecturerId)
            .ToListAsync(cancellationToken);

        var attendanceRecords = await academicDb.AttendanceRecords
            .AsNoTracking()
            .Where(r => r.ElectronicClassJournalId == journal.Id)
            .OrderBy(r => r.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        var now = clock.BusinessNow;
        var actorName = currentUser.UserName ?? "system";

        var snapshotPayloadJson = await BuildJournalVersionSnapshotJsonAsync(
            offering,
            actualLesson,
            supportingIds,
            journal,
            attendanceRecords,
            cancellationToken,
            overrideStatusForSnapshot: ClassJournalStatus.ClassManagerVerified,
            overrideVersionForSnapshot: journal.CurrentVersionNumber);

        var (snapshot, verifyEvent) = journal.VerifyByClassManager(
            actorUserId: currentUser.UserId,
            actorName: actorName,
            verificationNote: command.VerificationNote,
            snapshotPayloadJson: snapshotPayloadJson,
            now: now);

        academicDb.ClassJournalVersionSnapshots.Add(snapshot);
        academicDb.ClassJournalConfirmationEvents.Add(verifyEvent);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "CLASS_JOURNAL_MANAGER_VERIFIED",
            "ElectronicClassJournal",
            journal.Id.ToString(),
            beforeState: new { PreviousStatus = ClassJournalStatus.LecturerConfirmed.ToString() },
            afterState: new
            {
                OfferingCode = offering.Code,
                Status = journal.Status.ToString(),
                VersionNumber = journal.CurrentVersionNumber,
                SnapshotId = snapshot.Id
            },
            reason: command.VerificationNote,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 10. CONTROLLED REOPENING BY AUTHORIZED QLĐT (FR-LOG-011, FR-LOG-012)
    // =========================================================================

    public async Task ReopenClassJournalAsync(
        ReopenClassJournalCommand command,
        CancellationToken cancellationToken = default)
    {
        var journal = await academicDb.ElectronicClassJournals
            .FirstOrDefaultAsync(j => j.Id == command.ElectronicClassJournalId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Sổ đầu bài cần mở lại.");

        var offering = await academicDb.CourseOfferings
            .AsNoTracking()
            .FirstAsync(o => o.Id == journal.CourseOfferingId, cancellationToken);
        offering.EnsureNotClosed();

        var previousStatus = journal.Status;
        var previousVersion = journal.CurrentVersionNumber;
        var now = clock.BusinessNow;
        var actorName = currentUser.UserName ?? "system";

        var reopenEvent = journal.Reopen(
            actorUserId: currentUser.UserId,
            actorName: actorName,
            reopenReason: command.Reason,
            now: now);

        academicDb.ClassJournalConfirmationEvents.Add(reopenEvent);
        await academicDb.SaveChangesAsync(cancellationToken);

        if (attendanceSynchronizer is not null)
        {
            await attendanceSynchronizer.SynchronizeCourseOfferingSummariesAsync(offering.Id, cancellationToken);
        }

        await auditService.RecordAsync(
            "CLASS_JOURNAL_REOPENED",
            "ElectronicClassJournal",
            journal.Id.ToString(),
            beforeState: new { Status = previousStatus.ToString(), VersionNumber = previousVersion },
            afterState: new { Status = journal.Status.ToString(), VersionNumber = journal.CurrentVersionNumber },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 11. SOFT-DELETE UNCONFIRMED DRAFT JOURNAL
    // =========================================================================

    public async Task DeleteDraftClassJournalAsync(
        DeleteDraftClassJournalCommand command,
        CancellationToken cancellationToken = default)
    {
        var journal = await academicDb.ElectronicClassJournals
            .FirstOrDefaultAsync(j => j.Id == command.ElectronicClassJournalId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy bản nháp Sổ đầu bài cần xóa.");

        var offering = await academicDb.CourseOfferings
            .AsNoTracking()
            .FirstAsync(o => o.Id == journal.CourseOfferingId, cancellationToken);
        offering.EnsureNotClosed();

        var actualLesson = await academicDb.ActualLessons
            .FirstAsync(al => al.Id == journal.ActualLessonId, cancellationToken);

        var authorizedLecturerIds = await LoadAuthorizedLecturerIdsForOfferingAndSlotAsync(
            offering.Id,
            actualLesson.ScheduledLessonId,
            cancellationToken);

        await RequireAuthorizedWriterLecturerAsync(authorizedLecturerIds, cancellationToken);

        var now = clock.BusinessNow;
        var actorName = currentUser.UserName ?? "system";

        journal.SoftDelete(now, actorName);
        actualLesson.SoftDelete(now, actorName);

        academicDb.ClassJournalConfirmationEvents.Add(ClassJournalConfirmationEvent.Record(
            electronicClassJournalId: journal.Id,
            courseOfferingId: journal.CourseOfferingId,
            eventType: ClassJournalEventType.DraftDeleted,
            versionNumber: journal.CurrentVersionNumber,
            fromStatus: ClassJournalStatus.Draft,
            toStatus: ClassJournalStatus.Draft,
            reasonOrNote: command.Reason,
            beforeSummaryJson: null,
            afterSummaryJson: null,
            occurredAt: now,
            actorUserName: actorName,
            actorUserId: currentUser.UserId));

        await academicDb.SaveChangesAsync(cancellationToken);

        if (attendanceSynchronizer is not null)
        {
            await attendanceSynchronizer.SynchronizeCourseOfferingSummariesAsync(offering.Id, cancellationToken);
        }

        await auditService.RecordAsync(
            "CLASS_JOURNAL_DRAFT_DELETED",
            "ElectronicClassJournal",
            journal.Id.ToString(),
            beforeState: new { OfferingCode = offering.Code, ActualDate = actualLesson.ActualDate.ToString("yyyy-MM-dd") },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // INTERNAL HELPERS & DATA SCOPE ENFORCEMENT
    // =========================================================================

    private sealed class JournalActualPair
    {
        public ElectronicClassJournal Journal { get; init; } = null!;
        public ActualLesson Actual { get; init; } = null!;
    }

    private bool HasInstitutionWideJournalRead(UserDataScopeContext scope)
        => scope.HasInstitutionWideAcademicRead
           || scope.HasInstitutionWideAcademicManage
           || scope.HasInstitutionWideStudentManage
           || currentUser.HasPermission(PermissionCatalog.ClassJournal.Reopen)
           || currentUser.HasPermission(PermissionCatalog.Academic.ManageCourseOfferings);

    private async Task<(IQueryable<CourseOffering> Query, Guid? ResolvedSelfLecturerId)> BuildScopedCourseOfferingsQueryAsync(
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        var baseQuery = academicDb.CourseOfferings.AsNoTracking();
        var myLecturerId = await ResolveCurrentLecturerIdAsync(cancellationToken);

        if (HasInstitutionWideJournalRead(scope))
        {
            return (baseQuery, myLecturerId);
        }

        var allowedFacultyIds = scope.FacultyIds.ToList();
        var allowedClassIds = await ResolveEffectiveHomeroomClassIdsAsync(scope, cancellationToken);
        var assignedOfferingIds = scope.AssignedCourseOfferingIds.ToHashSet();

        if (myLecturerId.HasValue)
        {
            var dbOfferings = await academicDb.CourseOfferingLecturers
                .AsNoTracking()
                .Where(cl => cl.LecturerId == myLecturerId.Value && cl.IsActive)
                .Select(cl => cl.CourseOfferingId)
                .ToListAsync(cancellationToken);

            foreach (var oid in dbOfferings)
            {
                assignedOfferingIds.Add(oid);
            }

            var scheduledSlotOfferings = await (
                from sl in academicDb.ScheduledLessons.AsNoTracking()
                join sll in academicDb.ScheduledLessonLecturers.AsNoTracking() on sl.Id equals sll.ScheduledLessonId
                where sll.LecturerId == myLecturerId.Value
                select sl.CourseOfferingId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var oid in scheduledSlotOfferings)
            {
                assignedOfferingIds.Add(oid);
            }

            var actualTaughtOfferings = await academicDb.ActualLessons
                .AsNoTracking()
                .Where(al => al.TaughtByLecturerId == myLecturerId.Value)
                .Select(al => al.CourseOfferingId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var oid in actualTaughtOfferings)
            {
                assignedOfferingIds.Add(oid);
            }
        }

        var hasFacultyScope = currentUser.Roles.Contains(SystemRoles.Faculty) && allowedFacultyIds.Count > 0;
        var hasHomeroomScope = currentUser.Roles.Contains(SystemRoles.HomeroomTeacher) && allowedClassIds.Count > 0;
        var hasLecturerScope = currentUser.Roles.Contains(SystemRoles.Lecturer) && assignedOfferingIds.Count > 0;

        if (!hasFacultyScope && !hasHomeroomScope && !hasLecturerScope)
        {
            return (baseQuery.Where(_ => false), myLecturerId);
        }

        var offeringIdList = assignedOfferingIds.ToList();

        var filtered = baseQuery.Where(o =>
            (hasFacultyScope && academicDb.Subjects.Any(sub => sub.Id == o.SubjectId && allowedFacultyIds.Contains(sub.FacultyId)))
            || (hasHomeroomScope && allowedClassIds.Contains(o.ClassId))
            || (hasLecturerScope && offeringIdList.Contains(o.Id)));

        return (filtered, myLecturerId);
    }

    private async Task<IQueryable<JournalActualPair>> BuildScopedJournalActualQueryAsync(
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        var (scopedOfferings, _) = await BuildScopedCourseOfferingsQueryAsync(scope, cancellationToken);
        var visibleOfferingIds = scopedOfferings.Select(o => o.Id);

        return from j in academicDb.ElectronicClassJournals.AsNoTracking()
               join al in academicDb.ActualLessons.AsNoTracking() on j.ActualLessonId equals al.Id
               where visibleOfferingIds.Contains(j.CourseOfferingId)
               select new JournalActualPair
               {
                   Journal = j,
                   Actual = al
               };
    }

    private async Task<Guid?> ResolveCurrentLecturerIdAsync(CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return null;
        }

        var selfUserId = currentUser.UserId.Value;
        return await (
            from l in personnelDb.Lecturers.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
            where s.UserId == selfUserId && l.IsActive && s.IsActive
            select (Guid?)l.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<List<Guid>> ResolveEffectiveHomeroomClassIdsAsync(
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        var set = scope.HomeroomClassIds.ToHashSet();
        if (currentUser.UserId.HasValue && currentUser.Roles.Contains(SystemRoles.HomeroomTeacher))
        {
            var selfUserId = currentUser.UserId.Value;
            var liveAssigned = await (
                from ha in personnelDb.HomeroomAssignments.AsNoTracking()
                join st in personnelDb.Staff.AsNoTracking() on ha.StaffId equals st.Id
                where st.UserId == selfUserId && ha.EndAt == null
                select ha.ClassId)
                .ToListAsync(cancellationToken);

            foreach (var cid in liveAssigned)
            {
                set.Add(cid);
            }
        }

        return set.ToList();
    }

    private async Task<bool> CanCurrentUserVerifyClassAsync(
        Guid classId,
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        if (scope.HasInstitutionWideAcademicManage
            || currentUser.Roles.Contains(SystemRoles.AcademicAffairs))
        {
            return true;
        }

        if (!currentUser.UserId.HasValue)
        {
            return false;
        }

        var selfUserId = currentUser.UserId.Value;
        var hasActiveHomeroom = await (
            from ha in personnelDb.HomeroomAssignments.AsNoTracking()
            join st in personnelDb.Staff.AsNoTracking() on ha.StaffId equals st.Id
            where st.UserId == selfUserId && ha.ClassId == classId && ha.EndAt == null && st.IsActive
            select ha.Id)
            .AnyAsync(cancellationToken);

        return hasActiveHomeroom || scope.HomeroomClassIds.Contains(classId);
    }

    /// <summary>
    /// Enforces DEC-ADR-018 (BQ-3B-01 Option A): returns the exact set of LecturerIds authorized for this CourseOffering
    /// (active CourseOfferingLecturers UNION ScheduledLessonLecturers on the linked scheduled slot).
    /// </summary>
    private async Task<HashSet<Guid>> LoadAuthorizedLecturerIdsForOfferingAndSlotAsync(
        Guid courseOfferingId,
        Guid? scheduledLessonId,
        CancellationToken cancellationToken)
    {
        var offeringLecturers = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => l.CourseOfferingId == courseOfferingId && l.IsActive)
            .Select(l => l.LecturerId)
            .ToListAsync(cancellationToken);

        var set = offeringLecturers.ToHashSet();

        if (scheduledLessonId.HasValue)
        {
            var slotLecturers = await academicDb.ScheduledLessonLecturers
                .AsNoTracking()
                .Where(sll => sll.ScheduledLessonId == scheduledLessonId.Value)
                .Select(sll => sll.LecturerId)
                .ToListAsync(cancellationToken);

            foreach (var lid in slotLecturers)
            {
                set.Add(lid);
            }
        }

        return set;
    }

    private async Task<Guid> RequireAuthorizedWriterLecturerAsync(
        IReadOnlySet<Guid> authorizedLecturerIds,
        CancellationToken cancellationToken)
    {
        var actorLecturerId = await ResolveCurrentLecturerIdAsync(cancellationToken);
        if (!actorLecturerId.HasValue || !authorizedLecturerIds.Contains(actorLecturerId.Value))
        {
            throw new ForbiddenAccessException(
                "Bạn không thuộc danh sách Giảng viên được phân công giảng dạy Học phần hoặc buổi học này nên không có quyền lập/sửa Sổ đầu bài (DEC-ADR-018 / BQ-3B-01).");
        }

        return actorLecturerId.Value;
    }

    private async Task EnsureLecturersExistAndActiveAsync(
        IReadOnlyCollection<Guid> lecturerIds,
        CancellationToken cancellationToken)
    {
        var distinct = lecturerIds.Distinct().ToList();
        var validCount = await personnelDb.Lecturers
            .AsNoTracking()
            .CountAsync(l => distinct.Contains(l.Id) && l.IsActive, cancellationToken);

        Guard.Ensure(
            validCount == distinct.Count,
            "JOURNAL_INVALID_OR_INACTIVE_LECTURER",
            "Một hoặc nhiều giảng viên được chọn không tồn tại hoặc đang ngừng hoạt động.");
    }

    private static List<AttendanceRecord> BuildValidatedAttendanceRecordsForNewJournal(
        Guid journalId,
        Guid actualLessonId,
        Guid courseOfferingId,
        int actualPeriodCount,
        IReadOnlyList<CourseOfferingStudent> activeRoster,
        IReadOnlyList<StudentAttendanceInputDto>? attendanceInputs,
        DateTimeOffset now,
        string actorName)
    {
        var records = new List<AttendanceRecord>(activeRoster.Count);

        if (attendanceInputs is null || attendanceInputs.Count == 0)
        {
            foreach (var st in activeRoster)
            {
                records.Add(AttendanceRecord.Create(
                    electronicClassJournalId: journalId,
                    actualLessonId: actualLessonId,
                    courseOfferingId: courseOfferingId,
                    studentId: st.StudentId,
                    rosterOrderNumber: st.RosterOrderNumber,
                    snapshotStudentCode: st.SnapshotStudentCode,
                    snapshotStudentFullName: st.SnapshotStudentFullName,
                    snapshotClassCode: st.SnapshotClassCode,
                    actualLessonPeriodCount: actualPeriodCount,
                    status: LessonAttendanceStatus.Present,
                    attendedPeriods: actualPeriodCount,
                    excusedAbsentPeriods: 0,
                    unexcusedAbsentPeriods: 0,
                    absenceReasonOrNote: null,
                    now: now,
                    actor: actorName));
            }

            return records;
        }

        Guard.Ensure(
            attendanceInputs.Count == activeRoster.Count,
            "JOURNAL_ATTENDANCE_ROSTER_COUNT_MISMATCH",
            $"Danh sách điểm danh gửi lên ({attendanceInputs.Count} học viên) phải khớp chính xác với sĩ số học viên active trong Học phần ({activeRoster.Count} học viên).");

        var inputMap = new Dictionary<Guid, StudentAttendanceInputDto>();
        foreach (var inp in attendanceInputs)
        {
            Guard.Ensure(
                inputMap.TryAdd(inp.StudentId, inp),
                "JOURNAL_DUPLICATE_STUDENT_ATTENDANCE",
                "Danh sách điểm danh có học viên bị trùng lặp.");
        }

        foreach (var st in activeRoster)
        {
            if (!inputMap.TryGetValue(st.StudentId, out var inp))
            {
                throw new DomainException(
                    "JOURNAL_FOREIGN_OR_MISSING_STUDENT",
                    $"Thiếu thông tin điểm danh của học viên '{st.SnapshotStudentCode} - {st.SnapshotStudentFullName}' thuộc Học phần.");
            }

            records.Add(AttendanceRecord.Create(
                electronicClassJournalId: journalId,
                actualLessonId: actualLessonId,
                courseOfferingId: courseOfferingId,
                studentId: st.StudentId,
                rosterOrderNumber: st.RosterOrderNumber,
                snapshotStudentCode: st.SnapshotStudentCode,
                snapshotStudentFullName: st.SnapshotStudentFullName,
                snapshotClassCode: st.SnapshotClassCode,
                actualLessonPeriodCount: actualPeriodCount,
                status: inp.Status,
                attendedPeriods: inp.AttendedPeriods,
                excusedAbsentPeriods: inp.ExcusedAbsentPeriods,
                unexcusedAbsentPeriods: inp.UnexcusedAbsentPeriods,
                absenceReasonOrNote: inp.AbsenceReasonOrNote,
                now: now,
                actor: actorName));
        }

        return records;
    }

    private async Task<string> BuildJournalVersionSnapshotJsonAsync(
        CourseOffering offering,
        ActualLesson actualLesson,
        IReadOnlyCollection<Guid> supportingLecturerIds,
        ElectronicClassJournal journal,
        IReadOnlyCollection<AttendanceRecord> attendanceRecords,
        CancellationToken cancellationToken,
        ClassJournalStatus? overrideStatusForSnapshot = null,
        int? overrideVersionForSnapshot = null)
    {
        var lecIds = supportingLecturerIds.Append(actualLesson.TaughtByLecturerId).Distinct().ToList();
        var lecMap = await LoadLecturerDisplayMapAsync(lecIds, cancellationToken);
        lecMap.TryGetValue(actualLesson.TaughtByLecturerId, out var mainInfo);

        var supNames = supportingLecturerIds
            .Select(id => lecMap.TryGetValue(id, out var info) ? $"{info.StaffCode} - {info.FullName}" : id.ToString())
            .ToList();

        var payload = new
        {
            JournalId = journal.Id,
            VersionNumber = overrideVersionForSnapshot ?? journal.CurrentVersionNumber,
            Status = (overrideStatusForSnapshot ?? journal.Status).ToString(),
            CourseOfferingCode = offering.Code,
            ActualDate = actualLesson.ActualDate.ToString("dd/MM/yyyy"),
            actualLesson.ActualStartPeriod,
            actualLesson.ActualEndPeriod,
            actualLesson.ActualPeriodCount,
            actualLesson.ScheduledLessonId,
            OriginType = actualLesson.OriginType.ToString(),
            Room = actualLesson.ActualRoomOrLocationName,
            TaughtByLecturer = $"{mainInfo.StaffCode} - {mainInfo.FullName}",
            SupportingLecturers = supNames,
            actualLesson.IsSubstituteTeaching,
            actualLesson.SubstituteOrAdHocReason,
            actualLesson.HasScheduleDiscrepancy,
            actualLesson.DiscrepancySummary,
            actualLesson.ExceedsPeriodThreshold,
            actualLesson.PeriodVarianceExplanation,
            journal.LessonContent,
            ContentCompletionStatus = journal.ContentCompletionStatus.ToString(),
            journal.ContentAdjustmentOrIncompleteReason,
            journal.LearningAndDisciplineRemarks,
            journal.GeneralNotes,
            journal.RosterCount,
            journal.PresentCount,
            journal.ExcusedAbsentCount,
            journal.UnexcusedAbsentCount,
            Attendance = attendanceRecords
                .OrderBy(r => r.RosterOrderNumber)
                .Select(r => new
                {
                    r.StudentId,
                    r.SnapshotStudentCode,
                    r.SnapshotStudentFullName,
                    Status = r.Status.ToString(),
                    r.AttendedPeriods,
                    r.ExcusedAbsentPeriods,
                    r.UnexcusedAbsentPeriods,
                    r.AbsenceReasonOrNote
                })
                .ToList()
        };

        return JsonSerializer.Serialize(payload, SnapshotJsonOptions);
    }

    private async Task<IReadOnlyList<ClassJournalListItemDto>> BuildJournalListItemDtosAsync(
        IReadOnlyList<JournalActualPair> rows,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        var offeringIds = rows.Select(x => x.Journal.CourseOfferingId).Distinct().ToList();
        var classIds = rows.Select(x => x.Journal.ClassId).Distinct().ToList();
        var scheduledIds = rows
            .Where(x => x.Actual.ScheduledLessonId.HasValue)
            .Select(x => x.Actual.ScheduledLessonId!.Value)
            .Distinct()
            .ToList();
        var lecturerIds = rows.Select(x => x.Actual.TaughtByLecturerId).Distinct().ToList();

        var offerings = await academicDb.CourseOfferings
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(o => offeringIds.Contains(o.Id))
            .ToDictionaryAsync(o => o.Id, cancellationToken);

        var semesterIds = offerings.Values.Select(o => o.SemesterId).Distinct().ToList();
        var subjectIds = offerings.Values.Select(o => o.SubjectId).Distinct().ToList();

        var semesters = await (
            from s in academicDb.Semesters.AsNoTracking().IgnoreQueryFilters()
            join y in academicDb.AcademicYears.AsNoTracking().IgnoreQueryFilters() on s.AcademicYearId equals y.Id
            where semesterIds.Contains(s.Id)
            select new { s.Id, s.Code, YearCode = y.Code })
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

        var plannedPeriodsMap = scheduledIds.Count == 0
            ? []
            : await academicDb.ScheduledLessons
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Where(sl => scheduledIds.Contains(sl.Id))
                .ToDictionaryAsync(sl => sl.Id, sl => sl.PeriodCount, cancellationToken);

        var lecturerMap = await LoadLecturerDisplayMapAsync(lecturerIds, cancellationToken);

        return rows.Select(pair =>
        {
            var j = pair.Journal;
            var al = pair.Actual;

            offerings.TryGetValue(j.CourseOfferingId, out var off);
            Subject? sub = null;
            Faculty? fac = null;
            if (off is not null && subjects.TryGetValue(off.SubjectId, out sub))
            {
                faculties.TryGetValue(sub.FacultyId, out fac);
            }

            var semInfo = off is not null && semesters.TryGetValue(off.SemesterId, out var sm) ? sm : null;
            classes.TryGetValue(j.ClassId, out var cls);
            lecturerMap.TryGetValue(al.TaughtByLecturerId, out var lec);
            int? plannedPeriods = al.ScheduledLessonId.HasValue
                                  && plannedPeriodsMap.TryGetValue(al.ScheduledLessonId.Value, out var pp)
                ? pp
                : null;

            return new ClassJournalListItemDto(
                ElectronicClassJournalId: j.Id,
                ActualLessonId: al.Id,
                CourseOfferingId: j.CourseOfferingId,
                CourseOfferingCode: off?.Code ?? "—",
                SubjectId: sub?.Id ?? Guid.Empty,
                SubjectCode: sub?.Code ?? "—",
                SubjectName: sub?.Name ?? "—",
                FacultyId: fac?.Id ?? Guid.Empty,
                FacultyName: fac?.Name ?? "—",
                SemesterId: off?.SemesterId ?? Guid.Empty,
                SemesterCode: semInfo?.Code ?? "—",
                AcademicYearCode: semInfo?.YearCode ?? "—",
                ClassId: j.ClassId,
                ClassCode: cls?.Code ?? "—",
                ClassName: cls?.Name ?? "—",
                ClassType: cls?.Type ?? ClassType.Platoon,
                ScheduledLessonId: al.ScheduledLessonId,
                OriginType: al.OriginType,
                ActualDate: al.ActualDate,
                ActualStartPeriod: al.ActualStartPeriod,
                ActualEndPeriod: al.ActualEndPeriod,
                ActualPeriodCount: al.ActualPeriodCount,
                PlannedPeriodCount: plannedPeriods,
                TaughtByLecturerId: al.TaughtByLecturerId,
                TaughtByLecturerCode: lec.StaffCode ?? "—",
                TaughtByLecturerName: lec.FullName ?? "—",
                IsSubstituteTeaching: al.IsSubstituteTeaching,
                ActualRoomOrLocationName: al.ActualRoomOrLocationName,
                LessonContent: j.LessonContent,
                ContentCompletionStatus: j.ContentCompletionStatus,
                RosterCount: j.RosterCount,
                PresentCount: j.PresentCount,
                AbsentCount: j.AbsentCount,
                ExcusedAbsentCount: j.ExcusedAbsentCount,
                UnexcusedAbsentCount: j.UnexcusedAbsentCount,
                Status: j.Status,
                CurrentVersionNumber: j.CurrentVersionNumber,
                HasScheduleDiscrepancy: al.HasScheduleDiscrepancy,
                DiscrepancySummary: al.DiscrepancySummary,
                ExceedsPeriodThreshold: al.ExceedsPeriodThreshold,
                PeriodVarianceExplanation: al.PeriodVarianceExplanation,
                LecturerConfirmedAt: j.LecturerConfirmedAt,
                LecturerConfirmedBy: j.LecturerConfirmedBy,
                ClassManagerVerifiedAt: j.ClassManagerVerifiedAt,
                ClassManagerVerifiedBy: j.ClassManagerVerifiedBy,
                CreatedAt: j.CreatedAt);
        }).ToList();
    }

    private static List<Guid> NormalizeSupportingIds(Guid taughtByLecturerId, IReadOnlyList<Guid>? rawSupportingIds)
        => (rawSupportingIds ?? [])
            .Where(id => id != Guid.Empty && id != taughtByLecturerId)
            .Distinct()
            .ToList();

    private async Task<Dictionary<Guid, (string StaffCode, string FullName)>> LoadLecturerDisplayMapAsync(
        IReadOnlyCollection<Guid> lecturerIds,
        CancellationToken cancellationToken)
    {
        if (lecturerIds.Count == 0)
        {
            return [];
        }

        var list = lecturerIds.Distinct().ToList();
        return await (
            from l in personnelDb.Lecturers.AsNoTracking().IgnoreQueryFilters()
            join s in personnelDb.Staff.AsNoTracking().IgnoreQueryFilters() on l.StaffId equals s.Id
            where list.Contains(l.Id)
            select new { l.Id, s.StaffCode, s.FullName })
            .ToDictionaryAsync(x => x.Id, x => (x.StaffCode, x.FullName), cancellationToken);
    }

    private async Task<int> LoadMaxPeriodsPerDayAsync(CancellationToken cancellationToken)
    {
        var configJson = await auditDb.BusinessConfigurations
            .AsNoTracking()
            .Where(c => c.Key == "Teaching.MaxPeriodsPerDay")
            .Select(c => c.ValueJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(configJson)
            && int.TryParse(configJson.Trim('"', ' '), out var parsed)
            && parsed is >= 6 and <= 24)
        {
            return parsed;
        }

        return ScheduledLesson.DefaultMaxPeriodsPerDay;
    }

    private async Task<ClassJournalPeriodVariancePolicy> LoadPeriodVariancePolicyAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            var json = await auditDb.BusinessConfigurations
                .AsNoTracking()
                .Where(c => c.Key == ClassJournalPeriodVariancePolicy.BusinessConfigurationKey)
                .Select(c => c.ValueJson)
                .FirstOrDefaultAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(json))
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                int maxExtra = root.TryGetProperty("maxExtraPeriodsOverScheduled", out var p1) && p1.TryGetInt32(out var v1)
                    ? v1
                    : ClassJournalPeriodVariancePolicy.Default.MaxExtraPeriodsOverScheduled;

                int maxAdHoc = root.TryGetProperty("maxAdHocPeriodsWithoutExplanation", out var p2) && p2.TryGetInt32(out var v2)
                    ? v2
                    : ClassJournalPeriodVariancePolicy.Default.MaxAdHocPeriodsWithoutExplanation;

                int absMax = root.TryGetProperty("absoluteMaxPeriodsPerSession", out var p3) && p3.TryGetInt32(out var v3)
                    ? v3
                    : ClassJournalPeriodVariancePolicy.Default.AbsoluteMaxPeriodsPerSession;

                return new ClassJournalPeriodVariancePolicy(maxExtra, maxAdHoc, absMax);
            }
        }
        catch
        {
            // Fallback to safe defaults
        }

        return ClassJournalPeriodVariancePolicy.Default;
    }
}
