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
/// Implements Slice 3A: Teaching Schedule & Timetable Management (SRS FR-TT-001..009),
/// including Week/Month/Semester Calendar views, 4-dimension Conflict Detection (Lecturer, Class,
/// Cross-Class PLATOON/CUSTOM Student Roster, Room), Make-up/Substitute/Cancel workflows,
/// Period Progress Statistics, and immutable ScheduleChangeHistory with Affected Roster Snapshots.
/// </summary>
public sealed class TeachingScheduleService(
    AcademicDbContext academicDb,
    PersonnelDbContext personnelDb,
    AuditDbContext auditDb,
    ICurrentUserService currentUser,
    IDataScopeService dataScopeService,
    IAuditService auditService,
    IBusinessClock clock) : ITeachingScheduleService
{
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new()
    {
        WriteIndented = false
    };

    // =========================================================================
    // 1. CALENDAR QUERY (WEEK / MONTH / SEMESTER) (FR-TT-001)
    // =========================================================================

    public async Task<TeachingScheduleCalendarResultDto> GetCalendarAsync(
        GetTeachingScheduleCalendarQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var (rangeStart, rangeEnd) = await ResolveCalendarRangeAsync(query, cancellationToken);

        var (scopedOfferingsQuery, myLecturerId) = await BuildScopedCourseOfferingsQueryAsync(scope, cancellationToken);
        var visibleOfferingIdsQuery = scopedOfferingsQuery.Select(o => o.Id);

        var lessonsQuery = academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(l => l.LessonDate >= rangeStart && l.LessonDate <= rangeEnd);

        // Allow a Lecturer to see both their assigned CourseOfferings' lessons AND any individual substitute lesson assigned directly to them!
        if (myLecturerId.HasValue && !CanSeeAllAcademicSchedules(scope))
        {
            var lecId = myLecturerId.Value;
            lessonsQuery = lessonsQuery.Where(l =>
                visibleOfferingIdsQuery.Contains(l.CourseOfferingId)
                || academicDb.ScheduledLessonLecturers.Any(sll => sll.ScheduledLessonId == l.Id && sll.LecturerId == lecId));
        }
        else
        {
            lessonsQuery = lessonsQuery.Where(l => visibleOfferingIdsQuery.Contains(l.CourseOfferingId));
        }

        if (!query.IncludeCancelled)
        {
            lessonsQuery = lessonsQuery.Where(l =>
                l.Status == ScheduledLessonStatus.Draft || l.Status == ScheduledLessonStatus.Scheduled);
        }

        if (query.CourseOfferingIdFilter.HasValue)
        {
            lessonsQuery = lessonsQuery.Where(l => l.CourseOfferingId == query.CourseOfferingIdFilter.Value);
        }

        if (query.ClassIdFilter.HasValue)
        {
            lessonsQuery = lessonsQuery.Where(l => l.ClassId == query.ClassIdFilter.Value);
        }

        if (query.SemesterIdFilter.HasValue)
        {
            var semId = query.SemesterIdFilter.Value;
            lessonsQuery = lessonsQuery.Where(l =>
                academicDb.CourseOfferings.Any(co => co.Id == l.CourseOfferingId && co.SemesterId == semId));
        }

        if (query.AcademicYearIdFilter.HasValue)
        {
            var yearId = query.AcademicYearIdFilter.Value;
            lessonsQuery = lessonsQuery.Where(l =>
                academicDb.CourseOfferings.Any(co =>
                    co.Id == l.CourseOfferingId
                    && academicDb.Semesters.Any(s => s.Id == co.SemesterId && s.AcademicYearId == yearId)));
        }

        if (query.FacultyIdFilter.HasValue)
        {
            var facId = query.FacultyIdFilter.Value;
            lessonsQuery = lessonsQuery.Where(l =>
                academicDb.CourseOfferings.Any(co =>
                    co.Id == l.CourseOfferingId
                    && academicDb.Subjects.Any(sub => sub.Id == co.SubjectId && sub.FacultyId == facId)));
        }

        if (query.LecturerIdFilter.HasValue)
        {
            var filterLecId = query.LecturerIdFilter.Value;
            lessonsQuery = lessonsQuery.Where(l =>
                l.MainLecturerId == filterLecId
                || academicDb.ScheduledLessonLecturers.Any(sll =>
                    sll.ScheduledLessonId == l.Id && sll.LecturerId == filterLecId));
        }

        var lessons = await lessonsQuery
            .OrderBy(l => l.LessonDate)
            .ThenBy(l => l.StartPeriod)
            .ThenBy(l => l.ClassId)
            .ToListAsync(cancellationToken);

        var dtos = await BuildScheduledLessonItemDtosAsync(lessons, cancellationToken);

        var activeLessons = lessons
            .Where(l => l.Status is ScheduledLessonStatus.Draft or ScheduledLessonStatus.Scheduled)
            .ToList();

        return new TeachingScheduleCalendarResultDto(
            ViewMode: query.ViewMode,
            RangeStartDate: rangeStart,
            RangeEndDate: rangeEnd,
            Lessons: dtos,
            TotalActiveLessons: activeLessons.Count,
            TotalPlannedPeriodsInRange: activeLessons.Sum(x => x.PeriodCount));
    }

    // =========================================================================
    // 2. COURSE TEACHING PROGRESS & PERIOD TRACKING (FR-TT-006, FR-TT-007)
    // =========================================================================

    public async Task<PagedResult<CourseTeachingProgressItemDto>> GetCourseTeachingProgressPagedAsync(
        GetCourseTeachingProgressPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var (dbQuery, _) = await BuildScopedCourseOfferingsQueryAsync(scope, cancellationToken);

        if (query.CourseOfferingIdFilter.HasValue)
        {
            dbQuery = dbQuery.Where(o => o.Id == query.CourseOfferingIdFilter.Value);
        }

        if (query.SemesterIdFilter.HasValue)
        {
            dbQuery = dbQuery.Where(o => o.SemesterId == query.SemesterIdFilter.Value);
        }

        if (query.AcademicYearIdFilter.HasValue)
        {
            var yearId = query.AcademicYearIdFilter.Value;
            dbQuery = dbQuery.Where(o =>
                academicDb.Semesters.Any(s => s.Id == o.SemesterId && s.AcademicYearId == yearId));
        }

        if (query.ClassIdFilter.HasValue)
        {
            dbQuery = dbQuery.Where(o => o.ClassId == query.ClassIdFilter.Value);
        }

        if (query.FacultyIdFilter.HasValue)
        {
            var facId = query.FacultyIdFilter.Value;
            dbQuery = dbQuery.Where(o =>
                academicDb.Subjects.Any(sub => sub.Id == o.SubjectId && sub.FacultyId == facId));
        }

        if (query.ScheduleStatusFilter.HasValue)
        {
            var st = query.ScheduleStatusFilter.Value;
            dbQuery = dbQuery.Where(o =>
                academicDb.TeachingSchedules.Any(ts => ts.CourseOfferingId == o.Id && ts.Status == st));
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

        var dtos = await BuildCourseProgressDtosAsync(offerings, cancellationToken);

        return new PagedResult<CourseTeachingProgressItemDto>(
            dtos,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }

    // =========================================================================
    // 3. SCHEDULE CHANGE HISTORY QUERY (FR-TT-008)
    // =========================================================================

    public async Task<IReadOnlyList<ScheduleChangeHistoryItemDto>> GetScheduleChangeHistoriesAsync(
        Guid courseOfferingId,
        Guid? scheduledLessonId = null,
        CancellationToken cancellationToken = default)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var (scopedOfferings, _) = await BuildScopedCourseOfferingsQueryAsync(scope, cancellationToken);

        var offering = await scopedOfferings.FirstOrDefaultAsync(o => o.Id == courseOfferingId, cancellationToken);
        if (offering is null)
        {
            var exists = await academicDb.CourseOfferings.AsNoTracking().AnyAsync(o => o.Id == courseOfferingId, cancellationToken);
            if (exists)
            {
                throw new ForbiddenAccessException("Lịch sử thời khóa biểu của học phần này nằm ngoài phạm vi dữ liệu được phân quyền.");
            }

            throw new NotFoundAppException("Không tìm thấy Học phần.");
        }

        var historiesQuery = academicDb.ScheduleChangeHistories
            .AsNoTracking()
            .Where(h => h.CourseOfferingId == courseOfferingId);

        if (scheduledLessonId.HasValue)
        {
            var lessonId = scheduledLessonId.Value;
            historiesQuery = historiesQuery.Where(h =>
                h.ScheduledLessonId == lessonId || h.RelatedScheduledLessonId == lessonId);
        }

        var rows = await historiesQuery
            .OrderByDescending(h => h.ChangedAt)
            .ToListAsync(cancellationToken);

        var isStudentActor = currentUser.Roles.Contains(SystemRoles.Student) && !CanSeeAllAcademicSchedules(scope);
        var selfStudentId = isStudentActor ? await ResolveCurrentStudentIdAsync(scope, cancellationToken) : null;

        return rows.Select(h =>
        {
            IReadOnlyList<AffectedStudentSnapshotItemDto> students = [];
            try
            {
                var parsed = JsonSerializer.Deserialize<List<AffectedStudentSnapshotItemDto>>(h.AffectedStudentsSnapshotJson, SnapshotJsonOptions);
                if (parsed is not null)
                {
                    // Least-privilege privacy: Student actor only sees their own identity in the affected snapshot list
                    students = isStudentActor
                        ? parsed.Where(s => selfStudentId.HasValue && s.StudentId == selfStudentId.Value).ToList()
                        : parsed;
                }
            }
            catch
            {
                students = [];
            }

            return new ScheduleChangeHistoryItemDto(
                Id: h.Id,
                TeachingScheduleId: h.TeachingScheduleId,
                CourseOfferingId: h.CourseOfferingId,
                CourseOfferingCode: offering.Code,
                ScheduledLessonId: h.ScheduledLessonId,
                RelatedScheduledLessonId: h.RelatedScheduledLessonId,
                ChangeType: h.ChangeType,
                BeforeSnapshotJson: h.BeforeSnapshotJson,
                AfterSnapshotJson: h.AfterSnapshotJson,
                Reason: h.Reason,
                AffectedClassId: h.AffectedClassId,
                AffectedClassCode: h.AffectedClassCode,
                AffectedStudentCount: h.AffectedStudentCount,
                AffectedStudents: students,
                ChangedAt: h.ChangedAt,
                ChangedBy: h.ChangedBy);
        }).ToList();
    }

    // =========================================================================
    // 4. PRE-SAVE CONFLICT DETECTION (FR-TT-005)
    // =========================================================================

    public async Task<IReadOnlyList<ScheduleConflictItemDto>> CheckConflictsAsync(
        CheckScheduledLessonConflictsQuery query,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == query.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        var allLecturerIds = (query.SupportingLecturerIds ?? [])
            .Where(id => id != Guid.Empty && id != query.MainLecturerId)
            .Distinct()
            .Prepend(query.MainLecturerId)
            .ToList();

        var normalizedRoom = ScheduledLesson.NormalizeLocationKey(query.RoomOrLocationName);

        return await DetectConflictsInternalAsync(
            targetOffering: offering,
            lessonDate: query.LessonDate,
            startPeriod: query.StartPeriod,
            endPeriod: query.EndPeriod,
            requestedLecturerIds: allLecturerIds,
            normalizedRoomKey: normalizedRoom,
            excludeLessonId: query.ExcludeScheduledLessonId,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 5. UPSERT SCHEDULE PLAN HEADER (FR-TT-001, FR-TT-006)
    // =========================================================================

    public async Task<Guid> UpsertTeachingSchedulePlanAsync(
        UpsertTeachingSchedulePlanCommand command,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        offering.EnsureNotClosed();

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        var schedule = await academicDb.TeachingSchedules
            .FirstOrDefaultAsync(s => s.CourseOfferingId == offering.Id, cancellationToken);

        if (schedule is null)
        {
            schedule = TeachingSchedule.Create(
                offering.Id,
                offering.SemesterId,
                offering.ClassId,
                command.TargetPlannedPeriods,
                command.Notes,
                now,
                actor);

            academicDb.TeachingSchedules.Add(schedule);
            await academicDb.SaveChangesAsync(cancellationToken);

            var (classCode, affectedCount, affectedJson) = await CaptureAffectedRosterSnapshotAsync(offering.Id, offering.ClassId, cancellationToken);
            academicDb.ScheduleChangeHistories.Add(ScheduleChangeHistory.Record(
                schedule.Id,
                offering.Id,
                scheduledLessonId: null,
                relatedScheduledLessonId: null,
                ScheduleChangeType.ScheduleCreated,
                beforeSnapshotJson: null,
                afterSnapshotJson: JsonSerializer.Serialize(new { schedule.Status, schedule.TargetPlannedPeriods, schedule.Notes }, SnapshotJsonOptions),
                reason: string.IsNullOrWhiteSpace(command.Notes) ? "Khởi tạo kế hoạch thời khóa biểu học phần" : command.Notes!,
                offering.ClassId,
                classCode,
                affectedCount,
                affectedJson,
                now,
                actor,
                currentUser.UserId));
            await academicDb.SaveChangesAsync(cancellationToken);
        }
        else
        {
            var before = new { schedule.TargetPlannedPeriods, schedule.Notes };
            schedule.UpdatePlanHeader(command.TargetPlannedPeriods, command.Notes, now, actor);
            await academicDb.SaveChangesAsync(cancellationToken);

            await auditService.RecordAsync(
                "TEACHING_SCHEDULE_PLAN_UPDATED",
                "TeachingSchedule",
                schedule.Id.ToString(),
                beforeState: before,
                afterState: new { schedule.TargetPlannedPeriods, schedule.Notes },
                reason: command.Notes,
                cancellationToken: cancellationToken);

            return schedule.Id;
        }

        await auditService.RecordAsync(
            "TEACHING_SCHEDULE_CREATED",
            "TeachingSchedule",
            schedule.Id.ToString(),
            afterState: new { OfferingCode = offering.Code, schedule.TargetPlannedPeriods, schedule.Notes },
            reason: command.Notes,
            cancellationToken: cancellationToken);

        return schedule.Id;
    }

    // =========================================================================
    // 6. CREATE SCHEDULED LESSONS (SINGLE OR RECURRING WEEKLY) (FR-TT-001..005)
    // =========================================================================

    public async Task<IReadOnlyList<Guid>> CreateScheduledLessonsAsync(
        CreateScheduledLessonCommand command,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        offering.EnsureNotClosed();

        var semester = await academicDb.Semesters
            .AsNoTracking()
            .FirstAsync(s => s.Id == offering.SemesterId, cancellationToken);

        var maxPeriodsPerDay = await LoadMaxPeriodsPerDayAsync(cancellationToken);

        var supportingIds = NormalizeSupportingIds(command.MainLecturerId, command.SupportingLecturerIds);
        var allRequestedLecturerIds = supportingIds.Prepend(command.MainLecturerId).ToList();

        await ValidateLecturersExistAndMatchOfferingAsync(
            offering.Id,
            command.MainLecturerId,
            supportingIds,
            command.IsAuthorizedAssignmentOverride,
            command.AssignmentOverrideReason,
            cancellationToken);

        var repeatCount = Math.Clamp(command.RepeatWeeksCount, 1, 25);
        var generatedDates = new List<DateOnly>(repeatCount);

        for (int weekIndex = 0; weekIndex < repeatCount; weekIndex++)
        {
            var candidateDate = command.FirstLessonDate.AddDays(weekIndex * 7);

            // Regular lessons must fall within Semester boundaries; MakeUp lessons allow post-semester extension when reason is supplied
            if (command.LessonKind == ScheduledLessonKind.Regular
                && (candidateDate < semester.StartDate || candidateDate > semester.EndDate))
            {
                if (weekIndex == 0)
                {
                    throw new DomainException(
                        "LESSON_DATE_OUTSIDE_SEMESTER",
                        $"Ngày học dự kiến ({candidateDate:dd/MM/yyyy}) nằm ngoài khung thời gian của học kỳ '{semester.Code}' ({semester.StartDate:dd/MM/yyyy} – {semester.EndDate:dd/MM/yyyy}).");
                }

                // Stop generating recurring weekly slots once reaching end of Semester
                break;
            }

            generatedDates.Add(candidateDate);
        }

        await ScheduleDateLock.AcquireAsync(academicDb, generatedDates, cancellationToken);

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";
        var schedule = await GetOrCreateScheduleForOfferingAsync(offering, now, actor, cancellationToken);
        schedule.EnsureEditable();

        var initialSlotStatus = schedule.Status == TeachingScheduleStatus.Published
            ? ScheduledLessonStatus.Scheduled
            : ScheduledLessonStatus.Scheduled; // Active planned slots immediately participate in timetable & conflict checks

        var normalizedRoom = ScheduledLesson.NormalizeLocationKey(command.RoomOrLocationName);

        foreach (var candidateDate in generatedDates)
        {
            // Enforce FR-TT-005 conflict checks for every generated date BEFORE writing
            var conflicts = await DetectConflictsInternalAsync(
                offering,
                candidateDate,
                command.StartPeriod,
                command.EndPeriod,
                allRequestedLecturerIds,
                normalizedRoom,
                excludeLessonId: null,
                cancellationToken: cancellationToken);

            EnsureZeroConflicts(conflicts);
        }

        var (classCode, affectedCount, affectedJson) = await CaptureAffectedRosterSnapshotAsync(offering.Id, offering.ClassId, cancellationToken);
        var lecturerDisplayMap = await LoadLecturerDisplayMapAsync(allRequestedLecturerIds, cancellationToken);
        var createdIds = new List<Guid>(generatedDates.Count);

        var changeType = command.LessonKind switch
        {
            ScheduledLessonKind.MakeUp => ScheduleChangeType.MakeUpScheduled,
            ScheduledLessonKind.Substitute => ScheduleChangeType.SubstituteScheduled,
            _ => ScheduleChangeType.LessonCreated
        };

        var historyReason = !string.IsNullOrWhiteSpace(command.NotesOrReason)
            ? command.NotesOrReason!
            : (command.IsAuthorizedAssignmentOverride && !string.IsNullOrWhiteSpace(command.AssignmentOverrideReason)
                ? command.AssignmentOverrideReason!
                : $"Lập lịch dự kiến cho học phần '{offering.Code}'");

        foreach (var date in generatedDates)
        {
            var lesson = ScheduledLesson.Create(
                teachingScheduleId: schedule.Id,
                courseOfferingId: offering.Id,
                classId: offering.ClassId,
                lessonDate: date,
                startPeriod: command.StartPeriod,
                endPeriod: command.EndPeriod,
                lessonKind: command.LessonKind,
                initialStatus: initialSlotStatus,
                mainLecturerId: command.MainLecturerId,
                roomOrLocationName: command.RoomOrLocationName,
                plannedContent: command.PlannedContent,
                isAuthorizedAssignmentOverride: command.IsAuthorizedAssignmentOverride,
                assignmentOverrideReason: command.AssignmentOverrideReason,
                referenceScheduledLessonId: null,
                changeOrMakeUpReason: command.NotesOrReason,
                now: now,
                actor: actor,
                maxPeriodsPerDay: maxPeriodsPerDay);

            academicDb.ScheduledLessons.Add(lesson);

            academicDb.ScheduledLessonLecturers.Add(ScheduledLessonLecturer.Create(
                lesson.Id,
                command.MainLecturerId,
                LecturerAssignmentRole.Main));

            foreach (var supId in supportingIds)
            {
                academicDb.ScheduledLessonLecturers.Add(ScheduledLessonLecturer.Create(
                    lesson.Id,
                    supId,
                    LecturerAssignmentRole.Supporting));
            }

            var afterSnapshot = BuildLessonSnapshotJson(lesson, command.MainLecturerId, supportingIds, lecturerDisplayMap);

            academicDb.ScheduleChangeHistories.Add(ScheduleChangeHistory.Record(
                teachingScheduleId: schedule.Id,
                courseOfferingId: offering.Id,
                scheduledLessonId: lesson.Id,
                relatedScheduledLessonId: null,
                changeType: changeType,
                beforeSnapshotJson: null,
                afterSnapshotJson: afterSnapshot,
                reason: historyReason,
                affectedClassId: offering.ClassId,
                affectedClassCode: classCode,
                affectedStudentCount: affectedCount,
                affectedStudentsSnapshotJson: affectedJson,
                changedAt: now,
                changedBy: actor,
                changedByUserId: currentUser.UserId));

            createdIds.Add(lesson.Id);
        }

        schedule.MarkUpdated(now, actor);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "SCHEDULED_LESSONS_CREATED",
            "TeachingSchedule",
            schedule.Id.ToString(),
            afterState: new
            {
                OfferingCode = offering.Code,
                ClassCode = classCode,
                CreatedLessonsCount = createdIds.Count,
                FirstDate = generatedDates.First().ToString("yyyy-MM-dd"),
                LastDate = generatedDates.Last().ToString("yyyy-MM-dd"),
                command.StartPeriod,
                command.EndPeriod,
                Room = command.RoomOrLocationName,
                MainLecturerId = command.MainLecturerId,
                SupportingLecturersCount = supportingIds.Count
            },
            reason: historyReason,
            cancellationToken: cancellationToken);

        return createdIds;
    }

    // =========================================================================
    // 7. ADJUST / UPDATE SCHEDULED LESSON (TIME / ROOM / LECTURER) (FR-TT-004..008)
    // =========================================================================

    public async Task UpdateScheduledLessonAsync(
        UpdateScheduledLessonCommand command,
        CancellationToken cancellationToken = default)
    {
        var beforeWaiting = await academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(l => l.Id == command.ScheduledLessonId)
            .Select(l => new { l.LessonDate, l.RowVersion })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy buổi học dự kiến cần điều chỉnh.");

        await ScheduleDateLock.AcquireAsync(academicDb, [beforeWaiting.LessonDate, command.NewLessonDate], cancellationToken);

        // Another officer may have changed this lesson while we waited for the day: never overwrite their change
        var lesson = await academicDb.ScheduledLessons
            .FirstOrDefaultAsync(l => l.Id == command.ScheduledLessonId, cancellationToken);
        if (lesson is null || !lesson.RowVersion.SequenceEqual(beforeWaiting.RowVersion))
        {
            throw new ConcurrencyAppException("Buổi học này vừa được người khác thay đổi. Vui lòng tải lại lịch và thực hiện lại thao tác.");
        }

        var offering = await academicDb.CourseOfferings
            .FirstAsync(o => o.Id == lesson.CourseOfferingId, cancellationToken);
        offering.EnsureNotClosed();

        var schedule = await academicDb.TeachingSchedules
            .FirstAsync(s => s.Id == lesson.TeachingScheduleId, cancellationToken);
        schedule.EnsureEditable();

        var maxPeriodsPerDay = await LoadMaxPeriodsPerDayAsync(cancellationToken);
        var newSupportingIds = NormalizeSupportingIds(command.NewMainLecturerId, command.NewSupportingLecturerIds);
        var allNewLecturerIds = newSupportingIds.Prepend(command.NewMainLecturerId).ToList();

        await ValidateLecturersExistAndMatchOfferingAsync(
            offering.Id,
            command.NewMainLecturerId,
            newSupportingIds,
            command.IsAuthorizedAssignmentOverride,
            command.AssignmentOverrideReason,
            cancellationToken);

        var existingLessonLecturers = await academicDb.ScheduledLessonLecturers
            .Where(x => x.ScheduledLessonId == lesson.Id)
            .ToListAsync(cancellationToken);

        var oldSupportingIds = existingLessonLecturers
            .Where(x => x.Role == LecturerAssignmentRole.Supporting)
            .Select(x => x.LecturerId)
            .OrderBy(x => x)
            .ToList();

        var allInvolvedLecturerIds = allNewLecturerIds
            .Concat(existingLessonLecturers.Select(x => x.LecturerId))
            .Distinct()
            .ToList();
        var lecturerDisplayMap = await LoadLecturerDisplayMapAsync(allInvolvedLecturerIds, cancellationToken);

        var beforeSnapshot = BuildLessonSnapshotJson(lesson, lesson.MainLecturerId, oldSupportingIds, lecturerDisplayMap);

        var timeChanged = lesson.LessonDate != command.NewLessonDate
                          || lesson.StartPeriod != command.NewStartPeriod
                          || lesson.EndPeriod != command.NewEndPeriod;
        var newNormalizedRoom = ScheduledLesson.NormalizeLocationKey(command.NewRoomOrLocationName);
        var roomChanged = !string.Equals(lesson.NormalizedLocationKey, newNormalizedRoom, StringComparison.OrdinalIgnoreCase)
                          || !string.Equals(lesson.RoomOrLocationName, command.NewRoomOrLocationName.Trim(), StringComparison.Ordinal);
        var lecturerChanged = lesson.MainLecturerId != command.NewMainLecturerId
                              || !oldSupportingIds.SequenceEqual(newSupportingIds.OrderBy(x => x));

        // Enforce FR-TT-005 conflict detection (excluding the lesson itself!)
        var conflicts = await DetectConflictsInternalAsync(
            offering,
            command.NewLessonDate,
            command.NewStartPeriod,
            command.NewEndPeriod,
            allNewLecturerIds,
            newNormalizedRoom,
            excludeLessonId: lesson.Id,
            cancellationToken: cancellationToken);

        EnsureZeroConflicts(conflicts);

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        var changeType = command.LessonKind == ScheduledLessonKind.Substitute
            ? ScheduleChangeType.SubstituteScheduled
            : timeChanged
                ? ScheduleChangeType.TimeAdjusted
                : lecturerChanged
                    ? ScheduleChangeType.LecturerChanged
                    : roomChanged
                        ? ScheduleChangeType.RoomChanged
                        : ScheduleChangeType.TimeAdjusted;

        lesson.AdjustLesson(
            command.NewLessonDate,
            command.NewStartPeriod,
            command.NewEndPeriod,
            command.LessonKind,
            command.NewMainLecturerId,
            command.NewRoomOrLocationName,
            command.NewPlannedContent,
            command.IsAuthorizedAssignmentOverride,
            command.AssignmentOverrideReason,
            command.ChangeReason,
            now,
            actor,
            maxPeriodsPerDay);

        // Replace ScheduledLessonLecturers rows cleanly
        if (existingLessonLecturers.Count > 0)
        {
            academicDb.ScheduledLessonLecturers.RemoveRange(existingLessonLecturers);
            await academicDb.SaveChangesAsync(cancellationToken);
        }

        academicDb.ScheduledLessonLecturers.Add(ScheduledLessonLecturer.Create(
            lesson.Id,
            command.NewMainLecturerId,
            LecturerAssignmentRole.Main));

        foreach (var supId in newSupportingIds)
        {
            academicDb.ScheduledLessonLecturers.Add(ScheduledLessonLecturer.Create(
                lesson.Id,
                supId,
                LecturerAssignmentRole.Supporting));
        }

        var afterSnapshot = BuildLessonSnapshotJson(lesson, command.NewMainLecturerId, newSupportingIds, lecturerDisplayMap);
        var (classCode, affectedCount, affectedJson) = await CaptureAffectedRosterSnapshotAsync(offering.Id, offering.ClassId, cancellationToken);

        academicDb.ScheduleChangeHistories.Add(ScheduleChangeHistory.Record(
            teachingScheduleId: schedule.Id,
            courseOfferingId: offering.Id,
            scheduledLessonId: lesson.Id,
            relatedScheduledLessonId: lesson.ReferenceScheduledLessonId,
            changeType: changeType,
            beforeSnapshotJson: beforeSnapshot,
            afterSnapshotJson: afterSnapshot,
            reason: command.ChangeReason,
            affectedClassId: offering.ClassId,
            affectedClassCode: classCode,
            affectedStudentCount: affectedCount,
            affectedStudentsSnapshotJson: affectedJson,
            changedAt: now,
            changedBy: actor,
            changedByUserId: currentUser.UserId));

        schedule.MarkUpdated(now, actor);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "SCHEDULED_LESSON_UPDATED",
            "ScheduledLesson",
            lesson.Id.ToString(),
            beforeState: beforeSnapshot,
            afterState: afterSnapshot,
            reason: command.ChangeReason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 8. CANCEL SCHEDULED LESSON (FR-TT-004, FR-TT-008)
    // =========================================================================

    public async Task CancelScheduledLessonAsync(
        CancelScheduledLessonCommand command,
        CancellationToken cancellationToken = default)
    {
        var lesson = await academicDb.ScheduledLessons
            .FirstOrDefaultAsync(l => l.Id == command.ScheduledLessonId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy buổi học dự kiến cần hủy.");

        var offering = await academicDb.CourseOfferings
            .FirstAsync(o => o.Id == lesson.CourseOfferingId, cancellationToken);
        offering.EnsureNotClosed();

        var schedule = await academicDb.TeachingSchedules
            .FirstAsync(s => s.Id == lesson.TeachingScheduleId, cancellationToken);
        schedule.EnsureEditable();

        var lessonLecturers = await academicDb.ScheduledLessonLecturers
            .AsNoTracking()
            .Where(x => x.ScheduledLessonId == lesson.Id)
            .ToListAsync(cancellationToken);

        var supportingIds = lessonLecturers
            .Where(x => x.Role == LecturerAssignmentRole.Supporting)
            .Select(x => x.LecturerId)
            .ToList();

        var lecturerMap = await LoadLecturerDisplayMapAsync(
            lessonLecturers.Select(x => x.LecturerId).Append(lesson.MainLecturerId).Distinct().ToList(),
            cancellationToken);

        var beforeSnapshot = BuildLessonSnapshotJson(lesson, lesson.MainLecturerId, supportingIds, lecturerMap);

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        lesson.CancelLesson(now, actor, command.Reason);

        var afterSnapshot = BuildLessonSnapshotJson(lesson, lesson.MainLecturerId, supportingIds, lecturerMap);
        var (classCode, affectedCount, affectedJson) = await CaptureAffectedRosterSnapshotAsync(offering.Id, offering.ClassId, cancellationToken);

        academicDb.ScheduleChangeHistories.Add(ScheduleChangeHistory.Record(
            teachingScheduleId: schedule.Id,
            courseOfferingId: offering.Id,
            scheduledLessonId: lesson.Id,
            relatedScheduledLessonId: null,
            changeType: ScheduleChangeType.LessonCancelled,
            beforeSnapshotJson: beforeSnapshot,
            afterSnapshotJson: afterSnapshot,
            reason: command.Reason,
            affectedClassId: offering.ClassId,
            affectedClassCode: classCode,
            affectedStudentCount: affectedCount,
            affectedStudentsSnapshotJson: affectedJson,
            changedAt: now,
            changedBy: actor,
            changedByUserId: currentUser.UserId));

        schedule.MarkUpdated(now, actor);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "SCHEDULED_LESSON_CANCELLED",
            "ScheduledLesson",
            lesson.Id.ToString(),
            beforeState: beforeSnapshot,
            afterState: afterSnapshot,
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // 9. CREATE MAKE-UP SCHEDULED LESSON LINKED TO ORIGINAL SLOT (FR-TT-004..008)
    // =========================================================================

    public async Task<Guid> CreateMakeUpScheduledLessonAsync(
        CreateMakeUpScheduledLessonCommand command,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        offering.EnsureNotClosed();

        var maxPeriodsPerDay = await LoadMaxPeriodsPerDayAsync(cancellationToken);
        var supportingIds = NormalizeSupportingIds(command.MainLecturerId, command.SupportingLecturerIds);
        var allRequestedLecturerIds = supportingIds.Prepend(command.MainLecturerId).ToList();

        await ValidateLecturersExistAndMatchOfferingAsync(
            offering.Id,
            command.MainLecturerId,
            supportingIds,
            command.IsAuthorizedAssignmentOverride,
            command.AssignmentOverrideReason,
            cancellationToken);

        await ScheduleDateLock.AcquireAsync(academicDb, [command.MakeUpDate], cancellationToken);

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";
        var schedule = await GetOrCreateScheduleForOfferingAsync(offering, now, actor, cancellationToken);
        schedule.EnsureEditable();

        ScheduledLesson? originalLesson = null;
        string? originalBeforeSnapshot = null;

        if (command.ReferenceOriginalLessonId.HasValue)
        {
            originalLesson = await academicDb.ScheduledLessons
                .FirstOrDefaultAsync(
                    l => l.Id == command.ReferenceOriginalLessonId.Value && l.CourseOfferingId == offering.Id,
                    cancellationToken)
                ?? throw new NotFoundAppException("Không tìm thấy buổi học gốc được chọn để xếp lịch học bù.");

            if (command.CancelOrRescheduleOriginalIfActive && originalLesson.IsEffectiveSlot)
            {
                var origLecs = await academicDb.ScheduledLessonLecturers
                    .AsNoTracking()
                    .Where(x => x.ScheduledLessonId == originalLesson.Id && x.Role == LecturerAssignmentRole.Supporting)
                    .Select(x => x.LecturerId)
                    .ToListAsync(cancellationToken);

                var origMap = await LoadLecturerDisplayMapAsync(
                    origLecs.Append(originalLesson.MainLecturerId).Distinct().ToList(),
                    cancellationToken);

                originalBeforeSnapshot = BuildLessonSnapshotJson(originalLesson, originalLesson.MainLecturerId, origLecs, origMap);
                originalLesson.MarkRescheduledOut(now, actor, $"Chuyển sang buổi học bù ngày {command.MakeUpDate:dd/MM/yyyy}: {command.Reason}");
                await academicDb.SaveChangesAsync(cancellationToken);
            }
        }

        // Check conflicts on the new make-up date/period window (after vacating originalLesson if applicable)
        var normalizedRoom = ScheduledLesson.NormalizeLocationKey(command.RoomOrLocationName);
        var conflicts = await DetectConflictsInternalAsync(
            offering,
            command.MakeUpDate,
            command.StartPeriod,
            command.EndPeriod,
            allRequestedLecturerIds,
            normalizedRoom,
            excludeLessonId: originalLesson?.Id,
            cancellationToken: cancellationToken);

        EnsureZeroConflicts(conflicts);

        var makeUpLesson = ScheduledLesson.Create(
            teachingScheduleId: schedule.Id,
            courseOfferingId: offering.Id,
            classId: offering.ClassId,
            lessonDate: command.MakeUpDate,
            startPeriod: command.StartPeriod,
            endPeriod: command.EndPeriod,
            lessonKind: ScheduledLessonKind.MakeUp,
            initialStatus: ScheduledLessonStatus.Scheduled,
            mainLecturerId: command.MainLecturerId,
            roomOrLocationName: command.RoomOrLocationName,
            plannedContent: command.PlannedContent,
            isAuthorizedAssignmentOverride: command.IsAuthorizedAssignmentOverride,
            assignmentOverrideReason: command.AssignmentOverrideReason,
            referenceScheduledLessonId: originalLesson?.Id,
            changeOrMakeUpReason: command.Reason,
            now: now,
            actor: actor,
            maxPeriodsPerDay: maxPeriodsPerDay);

        academicDb.ScheduledLessons.Add(makeUpLesson);
        academicDb.ScheduledLessonLecturers.Add(ScheduledLessonLecturer.Create(
            makeUpLesson.Id,
            command.MainLecturerId,
            LecturerAssignmentRole.Main));

        foreach (var supId in supportingIds)
        {
            academicDb.ScheduledLessonLecturers.Add(ScheduledLessonLecturer.Create(
                makeUpLesson.Id,
                supId,
                LecturerAssignmentRole.Supporting));
        }

        var lecturerDisplayMap = await LoadLecturerDisplayMapAsync(allRequestedLecturerIds, cancellationToken);
        var afterSnapshot = BuildLessonSnapshotJson(makeUpLesson, command.MainLecturerId, supportingIds, lecturerDisplayMap);
        var (classCode, affectedCount, affectedJson) = await CaptureAffectedRosterSnapshotAsync(offering.Id, offering.ClassId, cancellationToken);

        academicDb.ScheduleChangeHistories.Add(ScheduleChangeHistory.Record(
            teachingScheduleId: schedule.Id,
            courseOfferingId: offering.Id,
            scheduledLessonId: makeUpLesson.Id,
            relatedScheduledLessonId: originalLesson?.Id,
            changeType: ScheduleChangeType.MakeUpScheduled,
            beforeSnapshotJson: originalBeforeSnapshot,
            afterSnapshotJson: afterSnapshot,
            reason: command.Reason,
            affectedClassId: offering.ClassId,
            affectedClassCode: classCode,
            affectedStudentCount: affectedCount,
            affectedStudentsSnapshotJson: affectedJson,
            changedAt: now,
            changedBy: actor,
            changedByUserId: currentUser.UserId));

        schedule.MarkUpdated(now, actor);
        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "MAKEUP_LESSON_SCHEDULED",
            "ScheduledLesson",
            makeUpLesson.Id.ToString(),
            beforeState: originalBeforeSnapshot,
            afterState: afterSnapshot,
            reason: command.Reason,
            cancellationToken: cancellationToken);

        return makeUpLesson.Id;
    }

    // =========================================================================
    // 10. PUBLISH TEACHING SCHEDULE (FR-TT-005)
    // =========================================================================

    public async Task PublishTeachingScheduleAsync(
        PublishTeachingScheduleCommand command,
        CancellationToken cancellationToken = default)
    {
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == command.CourseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Học phần.");

        offering.EnsureNotClosed();

        var schedule = await academicDb.TeachingSchedules
            .FirstOrDefaultAsync(s => s.CourseOfferingId == offering.Id, cancellationToken)
            ?? throw new NotFoundAppException("Học phần này chưa được lập kế hoạch thời khóa biểu.");

        var activeLessons = await academicDb.ScheduledLessons
            .Where(l => l.TeachingScheduleId == schedule.Id
                        && (l.Status == ScheduledLessonStatus.Draft || l.Status == ScheduledLessonStatus.Scheduled))
            .OrderBy(l => l.LessonDate)
            .ThenBy(l => l.StartPeriod)
            .ToListAsync(cancellationToken);

        Guard.Ensure(
            activeLessons.Count > 0,
            "SCHEDULE_PUBLISH_REQUIRES_LESSONS",
            "Không thể công bố thời khóa biểu trống (chưa có buổi học dự kiến nào đang hiệu lực).");

        var lessonIds = activeLessons.Select(l => l.Id).ToList();
        var lessonLecturers = await academicDb.ScheduledLessonLecturers
            .AsNoTracking()
            .Where(x => lessonIds.Contains(x.ScheduledLessonId))
            .ToListAsync(cancellationToken);
        var lecturersByLesson = lessonLecturers.ToLookup(x => x.ScheduledLessonId, x => x.LecturerId);

        // Re-verify zero conflicts across every active slot prior to formal publication (FR-TT-005)
        foreach (var slot in activeLessons)
        {
            var slotLecturerIds = lecturersByLesson[slot.Id].Append(slot.MainLecturerId).Distinct().ToList();
            var conflicts = await DetectConflictsInternalAsync(
                offering,
                slot.LessonDate,
                slot.StartPeriod,
                slot.EndPeriod,
                slotLecturerIds,
                slot.NormalizedLocationKey,
                excludeLessonId: slot.Id,
                cancellationToken: cancellationToken);

            EnsureZeroConflicts(conflicts);
        }

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        foreach (var slot in activeLessons)
        {
            slot.PromoteDraftToScheduled(now, actor);
        }

        schedule.Publish(now, actor);

        var (classCode, affectedCount, affectedJson) = await CaptureAffectedRosterSnapshotAsync(offering.Id, offering.ClassId, cancellationToken);
        var reason = string.IsNullOrWhiteSpace(command.ReasonOrNotes)
            ? $"Công bố chính thức thời khóa biểu học phần '{offering.Code}' ({activeLessons.Count} buổi, {activeLessons.Sum(x => x.PeriodCount)} tiết)"
            : command.ReasonOrNotes!;

        academicDb.ScheduleChangeHistories.Add(ScheduleChangeHistory.Record(
            teachingScheduleId: schedule.Id,
            courseOfferingId: offering.Id,
            scheduledLessonId: null,
            relatedScheduledLessonId: null,
            changeType: ScheduleChangeType.SchedulePublished,
            beforeSnapshotJson: null,
            afterSnapshotJson: JsonSerializer.Serialize(new
            {
                Status = schedule.Status.ToString(),
                ActiveLessonsCount = activeLessons.Count,
                TotalPlannedPeriods = activeLessons.Sum(x => x.PeriodCount),
                schedule.TargetPlannedPeriods
            }, SnapshotJsonOptions),
            reason: reason,
            affectedClassId: offering.ClassId,
            affectedClassCode: classCode,
            affectedStudentCount: affectedCount,
            affectedStudentsSnapshotJson: affectedJson,
            changedAt: now,
            changedBy: actor,
            changedByUserId: currentUser.UserId));

        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "TEACHING_SCHEDULE_PUBLISHED",
            "TeachingSchedule",
            schedule.Id.ToString(),
            afterState: new
            {
                OfferingCode = offering.Code,
                ClassCode = classCode,
                ActiveLessonsCount = activeLessons.Count,
                PlannedPeriods = activeLessons.Sum(x => x.PeriodCount)
            },
            reason: reason,
            cancellationToken: cancellationToken);
    }

    // =========================================================================
    // PRIVATE CONFLICT ENGINE, SNAPSHOT & DATA SCOPE HELPERS
    // =========================================================================

    private async Task<IReadOnlyList<ScheduleConflictItemDto>> DetectConflictsInternalAsync(
        CourseOffering targetOffering,
        DateOnly lessonDate,
        int startPeriod,
        int endPeriod,
        IReadOnlyCollection<Guid> requestedLecturerIds,
        string? normalizedRoomKey,
        Guid? excludeLessonId,
        CancellationToken cancellationToken)
    {
        var overlappingQuery = academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(l =>
                l.LessonDate == lessonDate
                && (l.Status == ScheduledLessonStatus.Draft || l.Status == ScheduledLessonStatus.Scheduled)
                && l.StartPeriod <= endPeriod
                && startPeriod <= l.EndPeriod);

        if (excludeLessonId.HasValue)
        {
            var exId = excludeLessonId.Value;
            overlappingQuery = overlappingQuery.Where(l => l.Id != exId);
        }

        var overlappingLessons = await overlappingQuery.ToListAsync(cancellationToken);
        if (overlappingLessons.Count == 0)
        {
            return [];
        }

        var otherLessonIds = overlappingLessons.Select(l => l.Id).ToList();
        var otherOfferingIds = overlappingLessons.Select(l => l.CourseOfferingId).Distinct().ToList();
        var otherClassIds = overlappingLessons.Select(l => l.ClassId).Append(targetOffering.ClassId).Distinct().ToList();

        var otherLessonLecturers = await academicDb.ScheduledLessonLecturers
            .AsNoTracking()
            .Where(x => otherLessonIds.Contains(x.ScheduledLessonId))
            .ToListAsync(cancellationToken);
        var lecturersByOtherLesson = otherLessonLecturers.ToLookup(x => x.ScheduledLessonId, x => x.LecturerId);

        var otherOfferings = await (
            from co in academicDb.CourseOfferings.AsNoTracking().IgnoreQueryFilters()
            join sub in academicDb.Subjects.AsNoTracking().IgnoreQueryFilters() on co.SubjectId equals sub.Id
            where otherOfferingIds.Contains(co.Id)
            select new { co.Id, co.Code, SubjectName = sub.Name })
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var classes = await personnelDb.Classes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(c => otherClassIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        var allCheckedLecturerIds = requestedLecturerIds
            .Concat(otherLessonLecturers.Select(x => x.LecturerId))
            .Concat(overlappingLessons.Select(x => x.MainLecturerId))
            .Distinct()
            .ToList();
        var lecturerNames = await LoadLecturerDisplayMapAsync(allCheckedLecturerIds, cancellationToken);

        // Load active student rosters for cross-class PLATOON <-> CUSTOM conflict check!
        var targetActiveStudents = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(r => r.CourseOfferingId == targetOffering.Id && r.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .Select(r => new { r.StudentId, r.SnapshotStudentCode })
            .ToDictionaryAsync(x => x.StudentId, x => x.SnapshotStudentCode, cancellationToken);

        var crossOfferingIds = overlappingLessons
            .Where(l => l.ClassId != targetOffering.ClassId)
            .Select(l => l.CourseOfferingId)
            .Distinct()
            .ToList();

        ILookup<Guid, Guid>? crossOfferingStudents = null;
        if (targetActiveStudents.Count > 0 && crossOfferingIds.Count > 0)
        {
            var crossRows = await academicDb.CourseOfferingStudents
                .AsNoTracking()
                .Where(r => crossOfferingIds.Contains(r.CourseOfferingId)
                            && r.EnrollmentStatus == RosterEnrollmentStatus.Active)
                .Select(r => new { r.CourseOfferingId, r.StudentId })
                .ToListAsync(cancellationToken);

            crossOfferingStudents = crossRows.ToLookup(x => x.CourseOfferingId, x => x.StudentId);
        }

        var conflicts = new List<ScheduleConflictItemDto>();
        var requestedLecSet = requestedLecturerIds.ToHashSet();

        foreach (var other in overlappingLessons)
        {
            otherOfferings.TryGetValue(other.CourseOfferingId, out var otherOff);
            var otherOffCode = otherOff?.Code ?? "—";
            var otherSubName = otherOff?.SubjectName ?? "—";
            var otherClassCode = classes.GetValueOrDefault(other.ClassId, "—");
            var periodLabel = $"ngày {other.LessonDate:dd/MM/yyyy} (tiết {other.StartPeriod}–{other.EndPeriod})";

            // 1. Lecturer Conflict
            var otherLecIds = lecturersByOtherLesson[other.Id].Append(other.MainLecturerId).Distinct();
            var sharedLecturers = otherLecIds.Where(requestedLecSet.Contains).ToList();
            foreach (var sharedLecId in sharedLecturers)
            {
                var lecDisplay = lecturerNames.TryGetValue(sharedLecId, out var info)
                    ? $"{info.FullName} ({info.StaffCode})"
                    : sharedLecId.ToString();

                conflicts.Add(new ScheduleConflictItemDto(
                    ScheduleConflictKind.LecturerConflict,
                    other.Id,
                    other.CourseOfferingId,
                    otherOffCode,
                    otherSubName,
                    otherClassCode,
                    other.LessonDate,
                    other.StartPeriod,
                    other.EndPeriod,
                    $"Giảng viên {lecDisplay} đã có lịch dạy học phần '{otherOffCode}' ({otherSubName}) lớp '{otherClassCode}' vào {periodLabel}."));
            }

            // 2. Same Class Conflict
            if (other.ClassId == targetOffering.ClassId)
            {
                conflicts.Add(new ScheduleConflictItemDto(
                    ScheduleConflictKind.ClassConflict,
                    other.Id,
                    other.CourseOfferingId,
                    otherOffCode,
                    otherSubName,
                    otherClassCode,
                    other.LessonDate,
                    other.StartPeriod,
                    other.EndPeriod,
                    $"Lớp '{otherClassCode}' đã có lịch học học phần '{otherOffCode}' ({otherSubName}) vào {periodLabel}."));
            }
            // 3. Cross-Class Student Roster Conflict (e.g. PLATOON vs CUSTOM class sharing active students!)
            else if (crossOfferingStudents is not null && targetActiveStudents.Count > 0)
            {
                var overlappingStudentCodes = crossOfferingStudents[other.CourseOfferingId]
                    .Where(targetActiveStudents.ContainsKey)
                    .Select(id => targetActiveStudents[id])
                    .Distinct()
                    .OrderBy(c => c)
                    .ToList();

                if (overlappingStudentCodes.Count > 0)
                {
                    var sample = string.Join(", ", overlappingStudentCodes.Take(3));
                    var suffix = overlappingStudentCodes.Count > 3 ? ", ..." : string.Empty;

                    conflicts.Add(new ScheduleConflictItemDto(
                        ScheduleConflictKind.CrossClassStudentRosterConflict,
                        other.Id,
                        other.CourseOfferingId,
                        otherOffCode,
                        otherSubName,
                        otherClassCode,
                        other.LessonDate,
                        other.StartPeriod,
                        other.EndPeriod,
                        $"Có {overlappingStudentCodes.Count} học viên ({sample}{suffix}) đồng thời thuộc học phần '{otherOffCode}' lớp '{otherClassCode}' vào {periodLabel}."));
                }
            }

            // 4. Room / Location Conflict
            if (!string.IsNullOrWhiteSpace(normalizedRoomKey)
                && string.Equals(other.NormalizedLocationKey, normalizedRoomKey, StringComparison.OrdinalIgnoreCase))
            {
                conflicts.Add(new ScheduleConflictItemDto(
                    ScheduleConflictKind.RoomConflict,
                    other.Id,
                    other.CourseOfferingId,
                    otherOffCode,
                    otherSubName,
                    otherClassCode,
                    other.LessonDate,
                    other.StartPeriod,
                    other.EndPeriod,
                    $"Phòng/địa điểm '{other.RoomOrLocationName}' đã được xếp cho học phần '{otherOffCode}' lớp '{otherClassCode}' vào {periodLabel}."));
            }
        }

        return conflicts;
    }

    private static void EnsureZeroConflicts(IReadOnlyList<ScheduleConflictItemDto> conflicts)
    {
        if (conflicts.Count == 0)
        {
            return;
        }

        var summary = string.Join(" | ", conflicts.Select(c => c.Description));
        throw new DomainException(
            "SCHEDULE_CONFLICT_DETECTED",
            $"Phát hiện {conflicts.Count} xung đột thời khóa biểu (FR-TT-005): {summary}");
    }

    private async Task ValidateLecturersExistAndMatchOfferingAsync(
        Guid courseOfferingId,
        Guid mainLecturerId,
        IReadOnlyCollection<Guid> supportingLecturerIds,
        bool isAuthorizedOverride,
        string? overrideReason,
        CancellationToken cancellationToken)
    {
        var allRequestedIds = supportingLecturerIds.Prepend(mainLecturerId).Distinct().ToList();
        var validCount = await personnelDb.Lecturers
            .AsNoTracking()
            .CountAsync(l => allRequestedIds.Contains(l.Id) && l.IsActive, cancellationToken);

        Guard.Ensure(
            validCount == allRequestedIds.Count,
            "LESSON_INVALID_LECTURER",
            "Một hoặc nhiều giảng viên được phân công không tồn tại hoặc đang ngừng giảng dạy.");

        var activeOfferingLecturerIds = (await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => l.CourseOfferingId == courseOfferingId && l.IsActive)
            .Select(l => l.LecturerId)
            .ToListAsync(cancellationToken))
            .ToHashSet();

        ScheduledLesson.ValidateLecturerAssignmentAgainstOffering(
            mainLecturerId,
            supportingLecturerIds,
            activeOfferingLecturerIds,
            isAuthorizedOverride,
            overrideReason);
    }

    private async Task<TeachingSchedule> GetOrCreateScheduleForOfferingAsync(
        CourseOffering offering,
        DateTimeOffset now,
        string actor,
        CancellationToken cancellationToken)
    {
        var schedule = await academicDb.TeachingSchedules
            .FirstOrDefaultAsync(s => s.CourseOfferingId == offering.Id, cancellationToken);

        if (schedule is not null)
        {
            return schedule;
        }

        schedule = TeachingSchedule.Create(
            offering.Id,
            offering.SemesterId,
            offering.ClassId,
            targetPlannedPeriods: null,
            notes: null,
            now,
            actor);

        academicDb.TeachingSchedules.Add(schedule);
        await academicDb.SaveChangesAsync(cancellationToken);
        return schedule;
    }

    private async Task<(string ClassCode, int AffectedCount, string AffectedStudentsJson)> CaptureAffectedRosterSnapshotAsync(
        Guid courseOfferingId,
        Guid classId,
        CancellationToken cancellationToken)
    {
        var classCode = await personnelDb.Classes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(c => c.Id == classId)
            .Select(c => c.Code)
            .FirstOrDefaultAsync(cancellationToken) ?? "—";

        var activeRoster = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(r => r.CourseOfferingId == courseOfferingId && r.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(r => r.RosterOrderNumber)
            .Select(r => new AffectedStudentSnapshotItemDto(
                r.StudentId,
                r.SnapshotStudentCode,
                r.SnapshotStudentFullName))
            .ToListAsync(cancellationToken);

        var json = JsonSerializer.Serialize(activeRoster, SnapshotJsonOptions);
        return (classCode, activeRoster.Count, json);
    }

    private static string BuildLessonSnapshotJson(
        ScheduledLesson lesson,
        Guid mainLecturerId,
        IReadOnlyCollection<Guid> supportingLecturerIds,
        IReadOnlyDictionary<Guid, (string StaffCode, string FullName)> lecturerDisplayMap)
    {
        lecturerDisplayMap.TryGetValue(mainLecturerId, out var mainInfo);
        var supportingNames = supportingLecturerIds
            .Select(id => lecturerDisplayMap.TryGetValue(id, out var sup) ? $"{sup.FullName} ({sup.StaffCode})" : id.ToString())
            .ToList();

        var snapshot = new
        {
            LessonDate = lesson.LessonDate.ToString("dd/MM/yyyy"),
            lesson.StartPeriod,
            lesson.EndPeriod,
            lesson.PeriodCount,
            LessonKind = lesson.LessonKind.ToVietnamese(),
            Status = lesson.Status.ToVietnamese(),
            Room = lesson.RoomOrLocationName,
            MainLecturer = mainInfo.FullName is not null ? $"{mainInfo.FullName} ({mainInfo.StaffCode})" : mainLecturerId.ToString(),
            SupportingLecturers = supportingNames,
            lesson.PlannedContent,
            lesson.IsAuthorizedAssignmentOverride,
            lesson.AssignmentOverrideReason
        };

        return JsonSerializer.Serialize(snapshot, SnapshotJsonOptions);
    }

    private static List<Guid> NormalizeSupportingIds(Guid mainLecturerId, IReadOnlyList<Guid>? rawSupportingIds)
        => (rawSupportingIds ?? [])
            .Where(id => id != Guid.Empty && id != mainLecturerId)
            .Distinct()
            .ToList();

    private async Task<int> LoadMaxPeriodsPerDayAsync(CancellationToken cancellationToken)
    {
        var configJson = await auditDb.BusinessConfigurations
            .AsNoTracking()
            .Where(c => c.Key == "Teaching.MaxPeriodsPerDay")
            .Select(c => c.ValueJson)
            .FirstOrDefaultAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(configJson) && int.TryParse(configJson.Trim('"', ' '), out var parsed) && parsed is >= 6 and <= 24)
        {
            return parsed;
        }

        return ScheduledLesson.DefaultMaxPeriodsPerDay;
    }

    private async Task<(DateOnly Start, DateOnly End)> ResolveCalendarRangeAsync(
        GetTeachingScheduleCalendarQuery query,
        CancellationToken cancellationToken)
    {
        var anchor = query.AnchorDate == default
            ? DateOnly.FromDateTime(clock.BusinessNow.DateTime)
            : query.AnchorDate;

        switch (query.ViewMode)
        {
            case ScheduleCalendarViewMode.Week:
            {
                // Monday-based Vietnamese academic week (Thứ 2 -> Chủ nhật)
                var diffFromMonday = ((int)anchor.DayOfWeek + 6) % 7;
                var monday = anchor.AddDays(-diffFromMonday);
                return (monday, monday.AddDays(6));
            }
            case ScheduleCalendarViewMode.Month:
            {
                var firstDay = new DateOnly(anchor.Year, anchor.Month, 1);
                var lastDay = firstDay.AddMonths(1).AddDays(-1);
                return (firstDay, lastDay);
            }
            case ScheduleCalendarViewMode.Semester:
            default:
            {
                Semester? semester = null;
                if (query.SemesterIdFilter.HasValue)
                {
                    semester = await academicDb.Semesters
                        .AsNoTracking()
                        .FirstOrDefaultAsync(s => s.Id == query.SemesterIdFilter.Value, cancellationToken);
                }
                else if (query.CourseOfferingIdFilter.HasValue)
                {
                    semester = await (
                        from co in academicDb.CourseOfferings.AsNoTracking()
                        join s in academicDb.Semesters.AsNoTracking() on co.SemesterId equals s.Id
                        where co.Id == query.CourseOfferingIdFilter.Value
                        select s)
                        .FirstOrDefaultAsync(cancellationToken);
                }
                else
                {
                    semester = await academicDb.Semesters
                        .AsNoTracking()
                        .OrderByDescending(s => s.IsCurrent)
                        .ThenByDescending(s => s.StartDate)
                        .FirstOrDefaultAsync(cancellationToken);
                }

                return semester is not null
                    ? (semester.StartDate, semester.EndDate)
                    : (anchor.AddDays(-60), anchor.AddDays(120));
            }
        }
    }

    private bool CanSeeAllAcademicSchedules(UserDataScopeContext scope)
        => scope.HasInstitutionWideAcademicRead
           || scope.HasInstitutionWideAcademicManage
           || scope.HasInstitutionWideStudentManage
           || currentUser.HasPermission(PermissionCatalog.TeachingSchedule.Manage)
           || currentUser.HasPermission(PermissionCatalog.Academic.ManageCourseOfferings);

    private async Task<(IQueryable<CourseOffering> Query, Guid? ResolvedSelfLecturerId)> BuildScopedCourseOfferingsQueryAsync(
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        var baseQuery = academicDb.CourseOfferings.AsNoTracking();
        if (CanSeeAllAcademicSchedules(scope))
        {
            return (baseQuery, scope.SelfLecturerId);
        }

        var allowedFacultyIds = scope.FacultyIds.ToList();
        var allowedClassIds = scope.HomeroomClassIds.ToList();
        var assignedOfferingIds = scope.AssignedCourseOfferingIds.ToHashSet();

        Guid? myLecturerId = null;
        if (currentUser.UserId.HasValue && currentUser.Roles.Contains(SystemRoles.Lecturer))
        {
            var selfUserId = currentUser.UserId.Value;
            myLecturerId = await (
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

                // Also include offerings where this lecturer has a substitute/override lesson scheduled!
                var lessonAssignedOfferings = await (
                    from sl in academicDb.ScheduledLessons.AsNoTracking()
                    join sll in academicDb.ScheduledLessonLecturers.AsNoTracking() on sl.Id equals sll.ScheduledLessonId
                    where sll.LecturerId == myLecturerId.Value
                    select sl.CourseOfferingId)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                foreach (var oid in lessonAssignedOfferings)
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
            return (baseQuery.Where(_ => false), myLecturerId);
        }

        var offeringIdList = assignedOfferingIds.ToList();
        var stuId = selfStudentId ?? Guid.Empty;

        var filtered = baseQuery.Where(o =>
            (hasFacultyScope && academicDb.Subjects.Any(sub => sub.Id == o.SubjectId && allowedFacultyIds.Contains(sub.FacultyId)))
            || (hasHomeroomScope && allowedClassIds.Contains(o.ClassId))
            || (hasLecturerScope && offeringIdList.Contains(o.Id))
            || (hasStudentScope && academicDb.CourseOfferingStudents.Any(cos =>
                cos.CourseOfferingId == o.Id
                && cos.StudentId == stuId
                && cos.EnrollmentStatus == RosterEnrollmentStatus.Active)));

        return (filtered, myLecturerId);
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

    private async Task<IReadOnlyList<ScheduledLessonItemDto>> BuildScheduledLessonItemDtosAsync(
        IReadOnlyList<ScheduledLesson> lessons,
        CancellationToken cancellationToken)
    {
        if (lessons.Count == 0)
        {
            return [];
        }

        var lessonIds = lessons.Select(l => l.Id).ToList();
        var scheduleIds = lessons.Select(l => l.TeachingScheduleId).Distinct().ToList();
        var offeringIds = lessons.Select(l => l.CourseOfferingId).Distinct().ToList();
        var classIds = lessons.Select(l => l.ClassId).Distinct().ToList();
        var refLessonIds = lessons
            .Where(l => l.ReferenceScheduledLessonId.HasValue)
            .Select(l => l.ReferenceScheduledLessonId!.Value)
            .Distinct()
            .ToList();

        var schedules = await academicDb.TeachingSchedules
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(s => scheduleIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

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

        var lessonLecturers = await academicDb.ScheduledLessonLecturers
            .AsNoTracking()
            .Where(x => lessonIds.Contains(x.ScheduledLessonId))
            .ToListAsync(cancellationToken);

        var allLecturerIds = lessonLecturers
            .Select(x => x.LecturerId)
            .Concat(lessons.Select(l => l.MainLecturerId))
            .Distinct()
            .ToList();
        var lecturerMap = await LoadLecturerDisplayMapAsync(allLecturerIds, cancellationToken);
        var lecturersByLesson = lessonLecturers.ToLookup(x => x.ScheduledLessonId);

        Dictionary<Guid, string> refSummaries = [];
        if (refLessonIds.Count > 0)
        {
            var refLessons = await academicDb.ScheduledLessons
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Where(r => refLessonIds.Contains(r.Id))
                .Select(r => new { r.Id, r.LessonDate, r.StartPeriod, r.EndPeriod })
                .ToListAsync(cancellationToken);

            refSummaries = refLessons.ToDictionary(
                r => r.Id,
                r => $"{r.LessonDate:dd/MM/yyyy} (Tiết {r.StartPeriod}–{r.EndPeriod})");
        }

        return lessons.Select(l =>
        {
            schedules.TryGetValue(l.TeachingScheduleId, out var sch);
            offerings.TryGetValue(l.CourseOfferingId, out var off);
            Subject? sub = null;
            Faculty? fac = null;
            if (off is not null && subjects.TryGetValue(off.SubjectId, out sub))
            {
                faculties.TryGetValue(sub.FacultyId, out fac);
            }

            var semInfo = off is not null && semesters.TryGetValue(off.SemesterId, out var sm) ? sm : null;
            classes.TryGetValue(l.ClassId, out var cls);
            lecturerMap.TryGetValue(l.MainLecturerId, out var mainLec);

            var supDtos = lecturersByLesson[l.Id]
                .Where(x => x.Role == LecturerAssignmentRole.Supporting)
                .Select(x =>
                {
                    lecturerMap.TryGetValue(x.LecturerId, out var supInfo);
                    return new ScheduledLessonLecturerItemDto(
                        x.LecturerId,
                        supInfo.StaffCode ?? "—",
                        supInfo.FullName ?? "—",
                        x.Role);
                })
                .ToList();

            var refText = l.ReferenceScheduledLessonId.HasValue
                ? refSummaries.GetValueOrDefault(l.ReferenceScheduledLessonId.Value)
                : null;

            return new ScheduledLessonItemDto(
                Id: l.Id,
                TeachingScheduleId: l.TeachingScheduleId,
                ScheduleStatus: sch?.Status ?? TeachingScheduleStatus.Draft,
                CourseOfferingId: l.CourseOfferingId,
                CourseOfferingCode: off?.Code ?? "—",
                SubjectId: sub?.Id ?? Guid.Empty,
                SubjectCode: sub?.Code ?? "—",
                SubjectName: sub?.Name ?? "—",
                FacultyId: fac?.Id ?? Guid.Empty,
                FacultyName: fac?.Name ?? "—",
                SemesterId: off?.SemesterId ?? Guid.Empty,
                SemesterCode: semInfo?.Code ?? "—",
                AcademicYearCode: semInfo?.YearCode ?? "—",
                ClassId: l.ClassId,
                ClassCode: cls?.Code ?? "—",
                ClassName: cls?.Name ?? "—",
                ClassType: cls?.Type ?? ClassType.Platoon,
                LessonDate: l.LessonDate,
                StartPeriod: l.StartPeriod,
                EndPeriod: l.EndPeriod,
                PeriodCount: l.PeriodCount,
                LessonKind: l.LessonKind,
                Status: l.Status,
                ReferenceScheduledLessonId: l.ReferenceScheduledLessonId,
                ReferenceLessonSummary: refText,
                MainLecturerId: l.MainLecturerId,
                MainLecturerCode: mainLec.StaffCode ?? "—",
                MainLecturerName: mainLec.FullName ?? "—",
                SupportingLecturers: supDtos,
                RoomOrLocationName: l.RoomOrLocationName,
                NormalizedLocationKey: l.NormalizedLocationKey,
                PlannedContent: l.PlannedContent,
                IsAuthorizedAssignmentOverride: l.IsAuthorizedAssignmentOverride,
                AssignmentOverrideReason: l.AssignmentOverrideReason,
                CancellationOrChangeReason: l.CancellationOrChangeReason,
                CreatedAt: l.CreatedAt,
                UpdatedAt: l.UpdatedAt);
        }).ToList();
    }

    private async Task<IReadOnlyList<CourseTeachingProgressItemDto>> BuildCourseProgressDtosAsync(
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

        var mainLecturers = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => offeringIds.Contains(l.CourseOfferingId) && l.IsActive && l.Role == LecturerAssignmentRole.Main)
            .ToDictionaryAsync(l => l.CourseOfferingId, l => l.LecturerId, cancellationToken);

        var lecturerMap = await LoadLecturerDisplayMapAsync(mainLecturers.Values.Distinct().ToList(), cancellationToken);

        var activeStudentCounts = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(r => offeringIds.Contains(r.CourseOfferingId) && r.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .GroupBy(r => r.CourseOfferingId)
            .Select(g => new { CourseOfferingId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CourseOfferingId, x => x.Count, cancellationToken);

        var schedules = await academicDb.TeachingSchedules
            .AsNoTracking()
            .Where(ts => offeringIds.Contains(ts.CourseOfferingId))
            .ToDictionaryAsync(ts => ts.CourseOfferingId, cancellationToken);

        var lessonAggregates = await academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(l => offeringIds.Contains(l.CourseOfferingId))
            .GroupBy(l => l.CourseOfferingId)
            .Select(g => new
            {
                CourseOfferingId = g.Key,
                ScheduledPlannedPeriods = g
                    .Where(x => x.Status == ScheduledLessonStatus.Draft || x.Status == ScheduledLessonStatus.Scheduled)
                    .Sum(x => (int?)x.PeriodCount) ?? 0,
                ActiveLessonsCount = g.Count(x => x.Status == ScheduledLessonStatus.Draft || x.Status == ScheduledLessonStatus.Scheduled),
                CancelledLessonsCount = g.Count(x => x.Status == ScheduledLessonStatus.Cancelled || x.Status == ScheduledLessonStatus.RescheduledOut),
                MakeUpLessonsCount = g.Count(x =>
                    x.LessonKind == ScheduledLessonKind.MakeUp
                    && (x.Status == ScheduledLessonStatus.Draft || x.Status == ScheduledLessonStatus.Scheduled))
            })
            .ToDictionaryAsync(x => x.CourseOfferingId, cancellationToken);

        var actualJournalAggregates = await (
            from j in academicDb.ElectronicClassJournals.AsNoTracking()
            join al in academicDb.ActualLessons.AsNoTracking() on j.ActualLessonId equals al.Id
            where offeringIds.Contains(j.CourseOfferingId)
            group new { j, al } by j.CourseOfferingId into g
            select new
            {
                CourseOfferingId = g.Key,
                ConfirmedActualPeriods = g
                    .Where(x => x.j.Status == ClassJournalStatus.LecturerConfirmed || x.j.Status == ClassJournalStatus.ClassManagerVerified)
                    .Sum(x => (int?)x.al.ActualPeriodCount) ?? 0,
                UnconfirmedDraftActualPeriods = g
                    .Where(x => x.j.Status == ClassJournalStatus.Draft || x.j.Status == ClassJournalStatus.Reopened)
                    .Sum(x => (int?)x.al.ActualPeriodCount) ?? 0
            })
            .ToDictionaryAsync(x => x.CourseOfferingId, cancellationToken);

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
            Guid? mainLecId = mainLecturers.TryGetValue(o.Id, out var mlid) ? mlid : null;
            var mainLecName = mainLecId.HasValue && lecturerMap.TryGetValue(mainLecId.Value, out var ml) ? ml.FullName : null;

            schedules.TryGetValue(o.Id, out var sch);
            lessonAggregates.TryGetValue(o.Id, out var agg);
            actualJournalAggregates.TryGetValue(o.Id, out var actualAgg);

            // DEC-ADR-018 (BQ-3B-02 & BQ-3B-04): Live ConfirmedActualPeriods & UnconfirmedDraftActualPeriods from ElectronicClassJournals
            var progress = CoursePeriodProgressSummary.Calculate(
                targetPlannedPeriods: sch?.TargetPlannedPeriods,
                scheduledPlannedPeriods: agg?.ScheduledPlannedPeriods ?? 0,
                confirmedActualPeriods: actualAgg?.ConfirmedActualPeriods ?? 0,
                unconfirmedDraftActualPeriods: actualAgg?.UnconfirmedDraftActualPeriods ?? 0);

            return new CourseTeachingProgressItemDto(
                CourseOfferingId: o.Id,
                CourseOfferingCode: o.Code,
                SemesterId: o.SemesterId,
                SemesterCode: sem?.Code ?? "—",
                AcademicYearCode: sem?.YearCode ?? "—",
                SubjectId: o.SubjectId,
                SubjectCode: sub?.Code ?? "—",
                SubjectName: sub?.Name ?? "—",
                FacultyId: fac?.Id ?? Guid.Empty,
                FacultyName: fac?.Name ?? "—",
                ClassId: o.ClassId,
                ClassCode: cls?.Code ?? "—",
                ClassName: cls?.Name ?? "—",
                ClassType: cls?.Type ?? ClassType.Platoon,
                CourseOfferingStatus: o.Status,
                DefaultMainLecturerId: mainLecId,
                DefaultMainLecturerName: mainLecName,
                ActiveStudentsCount: activeStudentCounts.GetValueOrDefault(o.Id, 0),
                TeachingScheduleId: sch?.Id,
                ScheduleStatus: sch?.Status,
                TargetPlannedPeriods: progress.TargetPlannedPeriods,
                ScheduledPlannedPeriods: progress.ScheduledPlannedPeriods,
                EffectivePlannedPeriods: progress.EffectivePlannedPeriods,
                ActiveLessonsCount: agg?.ActiveLessonsCount ?? 0,
                CancelledLessonsCount: agg?.CancelledLessonsCount ?? 0,
                MakeUpLessonsCount: agg?.MakeUpLessonsCount ?? 0,
                ConfirmedActualPeriods: progress.ConfirmedActualPeriods,
                UnconfirmedDraftActualPeriods: progress.UnconfirmedDraftActualPeriods,
                RemainingPeriods: progress.RemainingPeriods,
                UnscheduledPeriods: progress.UnscheduledPeriods,
                CompletionPercentage: progress.CompletionPercentage,
                PublishedAt: sch?.PublishedAt,
                Notes: sch?.Notes);
        }).ToList();
    }
}
