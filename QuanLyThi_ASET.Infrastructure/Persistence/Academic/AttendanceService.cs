using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

/// <summary>
/// Implements Slice 3C: Student Course Attendance Summary, Session History, Institutional/Faculty/Class Statistics,
/// Abnormal Attendance Alerts, and In-Memory Excel/PDF Export (SRS FR-ATT-001..007, DEC-ADR-017, DEC-ADR-018).
/// Strictly delegates all percentage calculations to <see cref="AttendanceEligibilityEvaluator"/> and synchronizes
/// from Slice 3B ElectronicClassJournals + Slice 3A TeachingSchedules with zero duplicate attendance calculation logic.
/// </summary>
public sealed class AttendanceService(
    AcademicDbContext academicDb,
    PersonnelDbContext personnelDb,
    AuditDbContext auditDb,
    ICurrentUserService currentUser,
    IDataScopeService dataScopeService,
    IAuditService auditService,
    IBusinessClock clock) : IAttendanceService, IAttendanceSummarySynchronizer
{
    // =========================================================================
    // 1. WRITE-SIDE TRANSACTIONAL SYNCHRONIZATION (FR-ATT-001, FR-ATT-002, FR-ATT-007)
    // =========================================================================

    public async Task SynchronizeCourseOfferingSummariesAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default)
    {
        if (courseOfferingId == Guid.Empty)
        {
            return;
        }

        var offering = await academicDb.CourseOfferings
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == courseOfferingId, cancellationToken);

        if (offering is null)
        {
            return;
        }

        var policy = await LoadAttendanceEligibilityPolicyAsync(cancellationToken);
        await SynchronizeSingleOfferingCoreAsync(offering, policy, cancellationToken);
        await academicDb.SaveChangesAsync(cancellationToken);
    }

    public async Task SynchronizeAllMissingSummariesAsync(CancellationToken cancellationToken = default)
    {
        var offerings = await academicDb.CourseOfferings
            .AsNoTracking()
            .Where(o => o.Status != CourseOfferingStatus.Draft)
            .ToListAsync(cancellationToken);

        if (offerings.Count == 0)
        {
            return;
        }

        var policy = await LoadAttendanceEligibilityPolicyAsync(cancellationToken);
        await EnsureOfferingsReconciledAsync(offerings, policy, cancellationToken);
    }

    // =========================================================================
    // 2. OVERVIEW KPI QUERY
    // =========================================================================

    public async Task<AttendanceOverviewKpiDto> GetAttendanceOverviewKpisAsync(
        GetAttendanceOverviewQuery query,
        CancellationToken cancellationToken = default)
    {
        var policy = await LoadAttendanceEligibilityPolicyAsync(cancellationToken);
        var (scopedQuery, isStudentSelfOnly) = await BuildAndReconcileScopedSummariesQueryAsync(
            policy,
            query.AcademicYearIdFilter,
            query.SemesterIdFilter,
            query.FacultyIdFilter,
            query.ClassIdFilter,
            classTypeFilter: null,
            query.CourseOfferingIdFilter,
            cancellationToken);

        var rows = await scopedQuery
            .Select(s => new
            {
                s.EligibilityResult,
                s.WarningLevel,
                s.UnexcusedAbsentPeriods
            })
            .ToListAsync(cancellationToken);

        int total = rows.Count;
        int eligible = rows.Count(r => r.EligibilityResult == AttendanceEligibilityOutcome.Eligible);
        int exceeded = rows.Count(r => r.EligibilityResult == AttendanceEligibilityOutcome.Ineligible);
        int approaching = rows.Count(r => r.WarningLevel == AttendanceWarningLevel.ApproachingThreshold);
        int missing = rows.Count(r => r.EligibilityResult == AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods);
        int unexcused = rows.Count(r => r.UnexcusedAbsentPeriods > 0);

        return new AttendanceOverviewKpiDto(
            TotalStudentCourseRecords: total,
            EligibleRecordsCount: eligible,
            ExceededIneligibleCount: exceeded,
            ApproachingThresholdCount: approaching,
            MissingPlannedPeriodsCount: missing,
            UnexcusedAbsenceRecordsCount: unexcused,
            CurrentMaxAllowedAbsenceRatePercent: Math.Round(policy.MaxAllowedAbsenceRate * 100m, 2, MidpointRounding.AwayFromZero),
            IncludeExcusedAbsencesInRate: policy.IncludeExcusedAbsencesInEligibilityRate,
            IsStudentSelfView: isStudentSelfOnly);
    }

    // =========================================================================
    // 3. PAGED STUDENT ATTENDANCE SUMMARIES QUERY
    // =========================================================================

    public async Task<PagedResult<StudentCourseAttendanceItemDto>> GetStudentAttendanceSummariesPagedAsync(
        GetStudentAttendanceSummariesPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var policy = await LoadAttendanceEligibilityPolicyAsync(cancellationToken);
        var (summariesQuery, _) = await BuildAndReconcileScopedSummariesQueryAsync(
            policy,
            query.AcademicYearIdFilter,
            query.SemesterIdFilter,
            query.FacultyIdFilter,
            query.ClassIdFilter,
            query.ClassTypeFilter,
            query.CourseOfferingIdFilter,
            cancellationToken);

        if (query.EligibilityFilter.HasValue)
        {
            summariesQuery = summariesQuery.Where(s => s.EligibilityResult == query.EligibilityFilter.Value);
        }

        if (query.WarningLevelFilter.HasValue)
        {
            summariesQuery = summariesQuery.Where(s => s.WarningLevel == query.WarningLevelFilter.Value);
        }

        if (query.OnlyWithUnexcusedAbsences)
        {
            summariesQuery = summariesQuery.Where(s => s.UnexcusedAbsentPeriods > 0);
        }

        if (query.OnlyAbnormalWarnings)
        {
            summariesQuery = summariesQuery.Where(s => s.HasAbnormalWarning);
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            summariesQuery = summariesQuery.Where(s =>
                s.SnapshotStudentCode.Contains(term)
                || s.SnapshotStudentFullName.Contains(term)
                || s.SnapshotClassCode.Contains(term)
                || academicDb.CourseOfferings.Any(co =>
                    co.Id == s.CourseOfferingId
                    && (co.Code.Contains(term)
                        || academicDb.Subjects.Any(sub => sub.Id == co.SubjectId && (sub.Code.Contains(term) || sub.Name.Contains(term))))));
        }

        var totalCount = await summariesQuery.CountAsync(cancellationToken);

        var entities = await summariesQuery
            .OrderByDescending(s => s.ExceedsAbsenceLimit)
            .ThenByDescending(s => s.AttendanceRate)
            .ThenBy(s => s.CourseOfferingId)
            .ThenBy(s => s.RosterOrderNumber)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        var dtos = await BuildSummaryItemDtosAsync(entities, cancellationToken);

        return new PagedResult<StudentCourseAttendanceItemDto>(
            dtos,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }

    // =========================================================================
    // 4. STUDENT SESSION-BY-SESSION ATTENDANCE HISTORY DETAIL (FR-ATT-001..003)
    // =========================================================================

    public async Task<StudentCourseAttendanceDetailDto> GetStudentCourseAttendanceDetailAsync(
        Guid courseOfferingId,
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var policy = await LoadAttendanceEligibilityPolicyAsync(cancellationToken);
        var (scopedQuery, _) = await BuildAndReconcileScopedSummariesQueryAsync(
            policy,
            academicYearIdFilter: null,
            semesterIdFilter: null,
            facultyIdFilter: null,
            classIdFilter: null,
            classTypeFilter: null,
            courseOfferingIdFilter: courseOfferingId,
            cancellationToken: cancellationToken);

        var summaryEntity = await scopedQuery
            .FirstOrDefaultAsync(
                s => s.CourseOfferingId == courseOfferingId && s.StudentId == studentId,
                cancellationToken);

        if (summaryEntity is null)
        {
            var rawExists = await academicDb.CourseOfferingStudents
                .AsNoTracking()
                .AnyAsync(
                    cos => cos.CourseOfferingId == courseOfferingId
                           && cos.StudentId == studentId
                           && cos.EnrollmentStatus == RosterEnrollmentStatus.Active,
                    cancellationToken);

            if (rawExists)
            {
                throw new ForbiddenAccessException(
                    "Hồ sơ chuyên cần của học viên này không nằm trong phạm vi dữ liệu được phân quyền (FR-IAM-004).");
            }

            throw new NotFoundAppException("Không tìm thấy hồ sơ chuyên cần của Học viên trong Học phần đã chọn.");
        }

        var summaryDto = (await BuildSummaryItemDtosAsync([summaryEntity], cancellationToken)).Single();

        // Strictly load ONLY session attendance records belonging to THIS exact (CourseOfferingId, StudentId)!
        var sessionRows = await (
            from ar in academicDb.AttendanceRecords.AsNoTracking()
            join j in academicDb.ElectronicClassJournals.AsNoTracking() on ar.ElectronicClassJournalId equals j.Id
            join al in academicDb.ActualLessons.AsNoTracking() on j.ActualLessonId equals al.Id
            where ar.CourseOfferingId == courseOfferingId
                  && j.CourseOfferingId == courseOfferingId
                  && al.CourseOfferingId == courseOfferingId
                  && ar.StudentId == studentId
            orderby al.ActualDate descending, al.ActualStartPeriod descending
            select new
            {
                Record = ar,
                Journal = j,
                Actual = al
            })
            .ToListAsync(cancellationToken);

        var lecturerIds = sessionRows.Select(x => x.Actual.TaughtByLecturerId).Distinct().ToList();
        var lecturerMap = await LoadLecturerDisplayMapAsync(lecturerIds, cancellationToken);

        var historyDtos = sessionRows.Select(x =>
        {
            lecturerMap.TryGetValue(x.Actual.TaughtByLecturerId, out var lecInfo);
            return new StudentSessionAttendanceHistoryItemDto(
                AttendanceRecordId: x.Record.Id,
                ElectronicClassJournalId: x.Journal.Id,
                ActualLessonId: x.Actual.Id,
                ScheduledLessonId: x.Actual.ScheduledLessonId,
                ActualDate: x.Actual.ActualDate,
                ActualStartPeriod: x.Actual.ActualStartPeriod,
                ActualEndPeriod: x.Actual.ActualEndPeriod,
                ActualPeriodCount: x.Actual.ActualPeriodCount,
                OriginType: x.Actual.OriginType,
                RoomOrLocationName: x.Actual.ActualRoomOrLocationName,
                TaughtByLecturerName: lecInfo.FullName ?? "—",
                LessonContent: x.Journal.LessonContent,
                JournalStatus: x.Journal.Status,
                JournalVersionNumber: x.Journal.CurrentVersionNumber,
                IsCountedInOfficialSummary: x.Journal.IsOfficiallyConfirmed,
                AttendanceStatus: x.Record.Status,
                AttendedPeriods: x.Record.AttendedPeriods,
                ExcusedAbsentPeriods: x.Record.ExcusedAbsentPeriods,
                UnexcusedAbsentPeriods: x.Record.UnexcusedAbsentPeriods,
                TotalSessionAbsentPeriods: x.Record.TotalAbsentPeriods,
                AbsenceReasonOrNote: x.Record.AbsenceReasonOrNote,
                LecturerConfirmedAt: x.Journal.LecturerConfirmedAt);
        }).ToList();

        return new StudentCourseAttendanceDetailDto(
            Summary: summaryDto,
            SessionHistory: historyDtos);
    }

    // =========================================================================
    // 5. GROUPED ATTENDANCE STATISTICS BY OFFERING / CLASS / FACULTY (FR-ATT-004)
    // =========================================================================

    public async Task<IReadOnlyList<AttendanceStatisticsRowDto>> GetAttendanceStatisticsAsync(
        GetAttendanceStatisticsQuery query,
        CancellationToken cancellationToken = default)
    {
        var policy = await LoadAttendanceEligibilityPolicyAsync(cancellationToken);
        var (scopedQuery, _) = await BuildAndReconcileScopedSummariesQueryAsync(
            policy,
            query.AcademicYearIdFilter,
            query.SemesterIdFilter,
            query.FacultyIdFilter,
            query.ClassIdFilter,
            query.ClassTypeFilter,
            courseOfferingIdFilter: null,
            cancellationToken: cancellationToken);

        var entities = await scopedQuery.ToListAsync(cancellationToken);
        if (entities.Count == 0)
        {
            return [];
        }

        var dtos = await BuildSummaryItemDtosAsync(entities, cancellationToken);
        return BuildGroupedStatisticsFromDtos(dtos, query.GroupBy);
    }

    // =========================================================================
    // 6. ABNORMAL ATTENDANCE ALERTS QUERY (FR-ATT-005, FR-ATT-007)
    // =========================================================================

    public async Task<IReadOnlyList<AbnormalAttendanceAlertItemDto>> GetAbnormalAttendanceAlertsAsync(
        GetAbnormalAttendanceAlertsQuery query,
        CancellationToken cancellationToken = default)
    {
        var policy = await LoadAttendanceEligibilityPolicyAsync(cancellationToken);
        var (scopedQuery, _) = await BuildAndReconcileScopedSummariesQueryAsync(
            policy,
            academicYearIdFilter: null,
            semesterIdFilter: query.SemesterIdFilter,
            facultyIdFilter: query.FacultyIdFilter,
            classIdFilter: query.ClassIdFilter,
            classTypeFilter: null,
            courseOfferingIdFilter: query.CourseOfferingIdFilter,
            cancellationToken: cancellationToken);

        var abnormalEntities = await scopedQuery
            .Where(s => s.HasAbnormalWarning)
            .OrderByDescending(s => s.ExceedsAbsenceLimit)
            .ThenByDescending(s => s.AttendanceRate)
            .ThenBy(s => s.RosterOrderNumber)
            .Take(250)
            .ToListAsync(cancellationToken);

        if (abnormalEntities.Count == 0)
        {
            return [];
        }

        var itemDtos = await BuildSummaryItemDtosAsync(abnormalEntities, cancellationToken);
        var alerts = new List<AbnormalAttendanceAlertItemDto>();
        var emittedMissingOfferingIds = new HashSet<Guid>();

        foreach (var item in itemDtos)
        {
            if (item.EligibilityResult == AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods)
            {
                // Collapse missing-planned-periods alert to 1 concise alert per CourseOffering (unless student self-view)
                if (emittedMissingOfferingIds.Add(item.CourseOfferingId))
                {
                    alerts.Add(new AbnormalAttendanceAlertItemDto(
                        AlertKind: AttendanceAlertKind.MissingPlannedPeriodsForOffering,
                        CourseOfferingId: item.CourseOfferingId,
                        CourseOfferingCode: item.CourseOfferingCode,
                        SubjectName: item.SubjectName,
                        ClassId: item.ClassId,
                        ClassCode: item.ClassCode,
                        ClassType: item.ClassType,
                        StudentId: null,
                        StudentCode: null,
                        StudentFullName: null,
                        TotalPlannedPeriods: 0,
                        TotalAbsentPeriods: item.TotalAbsentPeriods,
                        ExcusedAbsentPeriods: item.ExcusedAbsentPeriods,
                        UnexcusedAbsentPeriods: item.UnexcusedAbsentPeriods,
                        AttendanceRatePercentage: null,
                        EligibilityResult: item.EligibilityResult,
                        AlertDescription: $"Học phần {item.CourseOfferingCode} ({item.ClassCode}) chưa xác lập tổng số tiết kế hoạch nên chưa thể kết luận điều kiện chuyên cần (chờ bổ sung dữ liệu).",
                        AssessedAt: item.LastCalculatedAt));
                }
            }
            else if (item.EligibilityResult == AttendanceEligibilityOutcome.Ineligible)
            {
                alerts.Add(new AbnormalAttendanceAlertItemDto(
                    AlertKind: AttendanceAlertKind.ExceededLimitIneligible,
                    CourseOfferingId: item.CourseOfferingId,
                    CourseOfferingCode: item.CourseOfferingCode,
                    SubjectName: item.SubjectName,
                    ClassId: item.ClassId,
                    ClassCode: item.ClassCode,
                    ClassType: item.ClassType,
                    StudentId: item.StudentId,
                    StudentCode: item.StudentCode,
                    StudentFullName: item.StudentFullName,
                    TotalPlannedPeriods: item.TotalPlannedPeriods,
                    TotalAbsentPeriods: item.TotalAbsentPeriods,
                    ExcusedAbsentPeriods: item.ExcusedAbsentPeriods,
                    UnexcusedAbsentPeriods: item.UnexcusedAbsentPeriods,
                    AttendanceRatePercentage: item.AttendanceRatePercentage,
                    EligibilityResult: item.EligibilityResult,
                    AlertDescription: item.ReasonSummary,
                    AssessedAt: item.LastCalculatedAt));
            }
            else if (item.WarningLevel == AttendanceWarningLevel.ApproachingThreshold)
            {
                alerts.Add(new AbnormalAttendanceAlertItemDto(
                    AlertKind: AttendanceAlertKind.ApproachingLimitWarning,
                    CourseOfferingId: item.CourseOfferingId,
                    CourseOfferingCode: item.CourseOfferingCode,
                    SubjectName: item.SubjectName,
                    ClassId: item.ClassId,
                    ClassCode: item.ClassCode,
                    ClassType: item.ClassType,
                    StudentId: item.StudentId,
                    StudentCode: item.StudentCode,
                    StudentFullName: item.StudentFullName,
                    TotalPlannedPeriods: item.TotalPlannedPeriods,
                    TotalAbsentPeriods: item.TotalAbsentPeriods,
                    ExcusedAbsentPeriods: item.ExcusedAbsentPeriods,
                    UnexcusedAbsentPeriods: item.UnexcusedAbsentPeriods,
                    AttendanceRatePercentage: item.AttendanceRatePercentage,
                    EligibilityResult: item.EligibilityResult,
                    AlertDescription: $"Học viên đã vắng {item.EvaluatedAbsentPeriods}/{item.TotalPlannedPeriods} tiết kế hoạch ({item.AttendanceRatePercentage:0.##}%), chỉ còn tối đa {item.RemainingAllowedAbsentPeriods ?? 0} tiết trước khi vượt mốc 20%.",
                    AssessedAt: item.LastCalculatedAt));
            }

            if (item.UnexcusedAbsentPeriods > 0
                && item.EligibilityResult != AttendanceEligibilityOutcome.Ineligible)
            {
                alerts.Add(new AbnormalAttendanceAlertItemDto(
                    AlertKind: AttendanceAlertKind.UnexcusedAbsenceDetected,
                    CourseOfferingId: item.CourseOfferingId,
                    CourseOfferingCode: item.CourseOfferingCode,
                    SubjectName: item.SubjectName,
                    ClassId: item.ClassId,
                    ClassCode: item.ClassCode,
                    ClassType: item.ClassType,
                    StudentId: item.StudentId,
                    StudentCode: item.StudentCode,
                    StudentFullName: item.StudentFullName,
                    TotalPlannedPeriods: item.TotalPlannedPeriods,
                    TotalAbsentPeriods: item.TotalAbsentPeriods,
                    ExcusedAbsentPeriods: item.ExcusedAbsentPeriods,
                    UnexcusedAbsentPeriods: item.UnexcusedAbsentPeriods,
                    AttendanceRatePercentage: item.AttendanceRatePercentage,
                    EligibilityResult: item.EligibilityResult,
                    AlertDescription: $"Ghi nhận {item.UnexcusedAbsentPeriods} tiết vắng không lý do ({item.UnexcusedAbsentSessionsCount} buổi) trên Sổ đầu bài đã xác nhận.",
                    AssessedAt: item.LastCalculatedAt));
            }
        }

        if (query.AlertKindFilter.HasValue)
        {
            alerts = alerts.Where(a => a.AlertKind == query.AlertKindFilter.Value).ToList();
        }

        return alerts
            .OrderBy(a => a.AlertKind)
            .ThenByDescending(a => a.AttendanceRatePercentage ?? 0m)
            .Take(150)
            .ToList();
    }

    // =========================================================================
    // 7. EXPORT ATTENDANCE REPORT TO EXCEL (.XLSX) OR PDF IN-MEMORY
    // =========================================================================

    public async Task<ExportedFileDto> ExportAttendanceReportAsync(
        ExportAttendanceReportQuery query,
        CancellationToken cancellationToken = default)
    {
        var policy = await LoadAttendanceEligibilityPolicyAsync(cancellationToken);
        var (summariesQuery, _) = await BuildAndReconcileScopedSummariesQueryAsync(
            policy,
            query.AcademicYearIdFilter,
            query.SemesterIdFilter,
            query.FacultyIdFilter,
            query.ClassIdFilter,
            query.ClassTypeFilter,
            query.CourseOfferingIdFilter,
            cancellationToken);

        if (query.EligibilityFilter.HasValue)
        {
            summariesQuery = summariesQuery.Where(s => s.EligibilityResult == query.EligibilityFilter.Value);
        }

        if (query.OnlyAbnormalWarnings)
        {
            summariesQuery = summariesQuery.Where(s => s.HasAbnormalWarning);
        }

        var entities = await summariesQuery
            .OrderBy(s => s.CourseOfferingId)
            .ThenBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        var itemDtos = await BuildSummaryItemDtosAsync(entities, cancellationToken);
        var classStats = BuildGroupedStatisticsFromDtos(itemDtos, AttendanceStatisticsGroupBy.ByClassOrPlatoon);

        var now = clock.BusinessNow;
        var actor = currentUser.FullName ?? currentUser.UserName ?? "system";
        var stamp = now.ToString("yyyyMMdd_HHmm");

        ExportedFileDto exported = query.Format == AttendanceReportExportFormat.ExcelXlsx
            ? new ExportedFileDto(
                FileName: $"ChuyenCan_ASET_{stamp}.xlsx",
                ContentType: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                Content: AttendanceReportExporter.BuildExcelWorkbook(itemDtos, classStats, now, actor))
            : new ExportedFileDto(
                FileName: $"ChuyenCan_ASET_{stamp}.pdf",
                ContentType: "application/pdf",
                Content: AttendanceReportExporter.BuildTabularPdf(itemDtos, now, actor));

        await auditService.RecordAsync(
            "ATTENDANCE_REPORT_EXPORTED",
            "StudentCourseAttendanceReport",
            query.CourseOfferingIdFilter?.ToString() ?? "ScopedBatch",
            afterState: new
            {
                Format = query.Format.ToString(),
                ExportedRecordsCount = itemDtos.Count,
                exported.FileName
            },
            cancellationToken: cancellationToken);

        return exported;
    }

    // =========================================================================
    // INTERNAL SYNCHRONIZATION, DATA SCOPE & PROJECTION HELPERS
    // =========================================================================

    private async Task<(IQueryable<StudentCourseAttendanceSummary> Query, bool IsStudentSelfOnly)> BuildAndReconcileScopedSummariesQueryAsync(
        AttendanceEligibilityPolicyOptions policy,
        Guid? academicYearIdFilter,
        Guid? semesterIdFilter,
        Guid? facultyIdFilter,
        Guid? classIdFilter,
        ClassType? classTypeFilter,
        Guid? courseOfferingIdFilter,
        CancellationToken cancellationToken)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var isInstitutionWide = HasInstitutionWideAttendanceRead(scope);

        var offeringsQuery = academicDb.CourseOfferings
            .AsNoTracking()
            .Where(o => o.Status != CourseOfferingStatus.Draft);

        bool hasAnyStaffScope = false;
        var staffScopedOfferingIds = new List<Guid>();
        Guid? selfStudentId = null;

        if (!isInstitutionWide)
        {
            var allowedFacultyIds = scope.FacultyIds.ToList();
            var allowedClassIds = await ResolveEffectiveHomeroomClassIdsAsync(scope, cancellationToken);
            var assignedOfferingIds = await ResolveEffectiveLecturerOfferingIdsAsync(scope, cancellationToken);

            if (currentUser.Roles.Contains(SystemRoles.Student))
            {
                selfStudentId = await ResolveCurrentStudentIdAsync(scope, cancellationToken);
            }

            bool hasFacultyScope = currentUser.Roles.Contains(SystemRoles.Faculty) && allowedFacultyIds.Count > 0;
            bool hasHomeroomScope = currentUser.Roles.Contains(SystemRoles.HomeroomTeacher) && allowedClassIds.Count > 0;
            bool hasLecturerScope = currentUser.Roles.Contains(SystemRoles.Lecturer) && assignedOfferingIds.Count > 0;

            hasAnyStaffScope = hasFacultyScope || hasHomeroomScope || hasLecturerScope;

            if (!hasAnyStaffScope && !selfStudentId.HasValue)
            {
                return (academicDb.StudentCourseAttendanceSummaries.AsNoTracking().Where(_ => false), false);
            }

            if (hasAnyStaffScope)
            {
                staffScopedOfferingIds = await academicDb.CourseOfferings
                    .AsNoTracking()
                    .Where(o => o.Status != CourseOfferingStatus.Draft
                                && ((hasFacultyScope && academicDb.Subjects.Any(sub => sub.Id == o.SubjectId && allowedFacultyIds.Contains(sub.FacultyId)))
                                    || (hasHomeroomScope && allowedClassIds.Contains(o.ClassId))
                                    || (hasLecturerScope && assignedOfferingIds.Contains(o.Id))))
                    .Select(o => o.Id)
                    .ToListAsync(cancellationToken);
            }

            var selfStu = selfStudentId ?? Guid.Empty;
            bool hasStu = selfStudentId.HasValue;

            offeringsQuery = offeringsQuery.Where(o =>
                (hasAnyStaffScope && staffScopedOfferingIds.Contains(o.Id))
                || (hasStu && academicDb.CourseOfferingStudents.Any(cos =>
                    cos.CourseOfferingId == o.Id
                    && cos.StudentId == selfStu
                    && cos.EnrollmentStatus == RosterEnrollmentStatus.Active)));
        }

        if (courseOfferingIdFilter.HasValue)
        {
            offeringsQuery = offeringsQuery.Where(o => o.Id == courseOfferingIdFilter.Value);
        }

        if (classIdFilter.HasValue)
        {
            offeringsQuery = offeringsQuery.Where(o => o.ClassId == classIdFilter.Value);
        }

        if (classTypeFilter.HasValue)
        {
            var matchingClassIds = await personnelDb.Classes
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Where(c => c.Type == classTypeFilter.Value)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            offeringsQuery = offeringsQuery.Where(o => matchingClassIds.Contains(o.ClassId));
        }

        if (semesterIdFilter.HasValue)
        {
            offeringsQuery = offeringsQuery.Where(o => o.SemesterId == semesterIdFilter.Value);
        }

        if (academicYearIdFilter.HasValue)
        {
            var yearId = academicYearIdFilter.Value;
            offeringsQuery = offeringsQuery.Where(o =>
                academicDb.Semesters.Any(sem => sem.Id == o.SemesterId && sem.AcademicYearId == yearId));
        }

        if (facultyIdFilter.HasValue)
        {
            var facId = facultyIdFilter.Value;
            offeringsQuery = offeringsQuery.Where(o =>
                academicDb.Subjects.Any(sub => sub.Id == o.SubjectId && sub.FacultyId == facId));
        }

        var visibleOfferings = await offeringsQuery.ToListAsync(cancellationToken);
        if (visibleOfferings.Count == 0)
        {
            bool studentOnlyEmpty = !isInstitutionWide && !hasAnyStaffScope && selfStudentId.HasValue;
            return (academicDb.StudentCourseAttendanceSummaries.AsNoTracking().Where(_ => false), studentOnlyEmpty);
        }

        // Automatically reconcile any offering whose roster, planned schedule periods, or attendance policy drifted
        await EnsureOfferingsReconciledAsync(visibleOfferings, policy, cancellationToken);

        var visibleOfferingIds = visibleOfferings.Select(o => o.Id).ToList();

        var summariesQuery = academicDb.StudentCourseAttendanceSummaries
            .AsNoTracking()
            .Where(s => visibleOfferingIds.Contains(s.CourseOfferingId)
                        && s.EnrollmentStatus == RosterEnrollmentStatus.Active);

        bool isStudentSelfOnly = !isInstitutionWide && !hasAnyStaffScope && selfStudentId.HasValue;

        if (!isInstitutionWide)
        {
            if (isStudentSelfOnly)
            {
                var myStudentId = selfStudentId!.Value;
                summariesQuery = summariesQuery.Where(s => s.StudentId == myStudentId);
            }
            else if (selfStudentId.HasValue)
            {
                // Multi-role edge case: staff scope offerings UNION own student record
                var myStudentId = selfStudentId.Value;
                summariesQuery = summariesQuery.Where(s =>
                    staffScopedOfferingIds.Contains(s.CourseOfferingId)
                    || s.StudentId == myStudentId);
            }
            else
            {
                summariesQuery = summariesQuery.Where(s => staffScopedOfferingIds.Contains(s.CourseOfferingId));
            }
        }

        return (summariesQuery, isStudentSelfOnly);
    }

    private async Task EnsureOfferingsReconciledAsync(
        IReadOnlyList<CourseOffering> offerings,
        AttendanceEligibilityPolicyOptions policy,
        CancellationToken cancellationToken)
    {
        if (offerings.Count == 0)
        {
            return;
        }

        var offeringIds = offerings.Select(o => o.Id).ToList();

        var activeRosterCounts = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => offeringIds.Contains(s.CourseOfferingId) && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .GroupBy(s => s.CourseOfferingId)
            .Select(g => new { OfferingId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.OfferingId, x => x.Count, cancellationToken);

        var schedules = await academicDb.TeachingSchedules
            .AsNoTracking()
            .Where(ts => offeringIds.Contains(ts.CourseOfferingId))
            .ToDictionaryAsync(ts => ts.CourseOfferingId, cancellationToken);

        var scheduledLessons = await academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(sl => offeringIds.Contains(sl.CourseOfferingId))
            .ToListAsync(cancellationToken);
        var lessonsByOffering = scheduledLessons.ToLookup(sl => sl.CourseOfferingId);

        var summaryStats = await academicDb.StudentCourseAttendanceSummaries
            .AsNoTracking()
            .Where(s => offeringIds.Contains(s.CourseOfferingId) && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .GroupBy(s => s.CourseOfferingId)
            .Select(g => new
            {
                OfferingId = g.Key,
                ActiveCount = g.Count(),
                MinPlanned = g.Min(x => x.TotalPlannedPeriods),
                MaxPlanned = g.Max(x => x.TotalPlannedPeriods),
                MinMaxRate = g.Min(x => x.MaxAllowedAbsenceRate),
                MaxMaxRate = g.Max(x => x.MaxAllowedAbsenceRate),
                AnyDifferentExcusedFlag = g.Any(x => x.IncludeExcusedAbsencesInRate != policy.IncludeExcusedAbsencesInEligibilityRate)
            })
            .ToDictionaryAsync(x => x.OfferingId, cancellationToken);

        bool anySynchronized = false;
        foreach (var off in offerings)
        {
            int expectedActiveCount = activeRosterCounts.GetValueOrDefault(off.Id, 0);
            schedules.TryGetValue(off.Id, out var sch);
            int expectedPlannedPeriods = AttendanceEligibilityEvaluator.ResolvePlannedPeriodsFromSchedule(
                sch,
                lessonsByOffering[off.Id]);

            bool needsSync;
            if (expectedActiveCount == 0)
            {
                needsSync = summaryStats.TryGetValue(off.Id, out var st0) && st0.ActiveCount > 0;
            }
            else if (!summaryStats.TryGetValue(off.Id, out var st))
            {
                needsSync = true;
            }
            else
            {
                needsSync = st.ActiveCount != expectedActiveCount
                            || st.MinPlanned != expectedPlannedPeriods
                            || st.MaxPlanned != expectedPlannedPeriods
                            || st.MinMaxRate != policy.MaxAllowedAbsenceRate
                            || st.MaxMaxRate != policy.MaxAllowedAbsenceRate
                            || st.AnyDifferentExcusedFlag;
            }

            if (needsSync)
            {
                await SynchronizeSingleOfferingCoreAsync(off, policy, cancellationToken);
                anySynchronized = true;
            }
        }

        if (anySynchronized)
        {
            await academicDb.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SynchronizeSingleOfferingCoreAsync(
        CourseOffering offering,
        AttendanceEligibilityPolicyOptions policy,
        CancellationToken cancellationToken)
    {
        var schedule = await academicDb.TeachingSchedules
            .AsNoTracking()
            .FirstOrDefaultAsync(ts => ts.CourseOfferingId == offering.Id, cancellationToken);

        var scheduledLessons = await academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(sl => sl.CourseOfferingId == offering.Id)
            .ToListAsync(cancellationToken);

        int totalPlannedPeriods = AttendanceEligibilityEvaluator.ResolvePlannedPeriodsFromSchedule(
            schedule,
            scheduledLessons);

        var rosterStudents = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => s.CourseOfferingId == offering.Id)
            .OrderBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        var activeJournals = await (
            from j in academicDb.ElectronicClassJournals.AsNoTracking()
            join al in academicDb.ActualLessons.AsNoTracking() on j.ActualLessonId equals al.Id
            where j.CourseOfferingId == offering.Id && al.CourseOfferingId == offering.Id
            select new
            {
                JournalId = j.Id,
                ActualLessonId = al.Id,
                al.ActualPeriodCount,
                IsConfirmed = j.Status == ClassJournalStatus.LecturerConfirmed
                              || j.Status == ClassJournalStatus.ClassManagerVerified
            })
            .ToListAsync(cancellationToken);

        var journalMetaMap = activeJournals.ToDictionary(x => x.JournalId);
        var activeJournalIds = journalMetaMap.Keys.ToList();

        var attendanceRecords = activeJournalIds.Count == 0
            ? []
            : await academicDb.AttendanceRecords
                .AsNoTracking()
                .Where(r => r.CourseOfferingId == offering.Id && activeJournalIds.Contains(r.ElectronicClassJournalId))
                .ToListAsync(cancellationToken);

        var recordsByStudent = attendanceRecords.ToLookup(r => r.StudentId);

        var existingSummaries = await academicDb.StudentCourseAttendanceSummaries
            .Where(s => s.CourseOfferingId == offering.Id)
            .ToDictionaryAsync(s => s.StudentId, cancellationToken);

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";

        foreach (var rosterStudent in rosterStudents)
        {
            var studentRecords = recordsByStudent[rosterStudent.StudentId];
            var sessionEntries = new List<TeachingSessionStudentAttendanceEntry>();
            int excusedSessions = 0;
            int unexcusedSessions = 0;

            foreach (var rec in studentRecords)
            {
                if (!journalMetaMap.TryGetValue(rec.ElectronicClassJournalId, out var meta))
                {
                    continue;
                }

                sessionEntries.Add(rec.ToEligibilitySessionEntry(meta.IsConfirmed));

                if (meta.IsConfirmed)
                {
                    if (rec.ExcusedAbsentPeriods > 0)
                    {
                        excusedSessions++;
                    }

                    if (rec.UnexcusedAbsentPeriods > 0)
                    {
                        unexcusedSessions++;
                    }
                }
            }

            var evaluation = AttendanceEligibilityEvaluator.EvaluateFromSessions(
                courseOfferingId: offering.Id,
                studentId: rosterStudent.StudentId,
                totalPlannedPeriods: totalPlannedPeriods,
                sessionEntries: sessionEntries,
                assessedAt: now,
                policyOptions: policy);

            if (existingSummaries.TryGetValue(rosterStudent.StudentId, out var existing))
            {
                existing.ApplyEvaluation(
                    classId: offering.ClassId,
                    rosterStudent: rosterStudent,
                    evaluationSnapshot: evaluation,
                    excusedAbsentSessionsCount: excusedSessions,
                    unexcusedAbsentSessionsCount: unexcusedSessions,
                    now: now,
                    actor: actor);
            }
            else
            {
                var created = StudentCourseAttendanceSummary.CreateFromEvaluation(
                    courseOfferingId: offering.Id,
                    classId: offering.ClassId,
                    rosterStudent: rosterStudent,
                    evaluationSnapshot: evaluation,
                    excusedAbsentSessionsCount: excusedSessions,
                    unexcusedAbsentSessionsCount: unexcusedSessions,
                    now: now,
                    actor: actor);

                academicDb.StudentCourseAttendanceSummaries.Add(created);
            }
        }
    }

    private async Task<IReadOnlyList<StudentCourseAttendanceItemDto>> BuildSummaryItemDtosAsync(
        IReadOnlyList<StudentCourseAttendanceSummary> entities,
        CancellationToken cancellationToken)
    {
        if (entities.Count == 0)
        {
            return [];
        }

        var offeringIds = entities.Select(x => x.CourseOfferingId).Distinct().ToList();
        var classIds = entities.Select(x => x.ClassId).Distinct().ToList();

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

        return entities.Select(s =>
        {
            offerings.TryGetValue(s.CourseOfferingId, out var off);
            Subject? sub = null;
            Faculty? fac = null;
            if (off is not null && subjects.TryGetValue(off.SubjectId, out sub))
            {
                faculties.TryGetValue(sub.FacultyId, out fac);
            }

            var semInfo = off is not null && semesters.TryGetValue(off.SemesterId, out var sm) ? sm : null;
            classes.TryGetValue(s.ClassId, out var cls);

            decimal? ratePct = s.AttendanceRate.HasValue
                ? Math.Round(s.AttendanceRate.Value * 100m, 2, MidpointRounding.AwayFromZero)
                : null;
            decimal maxPct = Math.Round(s.MaxAllowedAbsenceRate * 100m, 2, MidpointRounding.AwayFromZero);

            return new StudentCourseAttendanceItemDto(
                SummaryId: s.Id,
                CourseOfferingId: s.CourseOfferingId,
                CourseOfferingCode: off?.Code ?? "—",
                CourseOfferingStatus: off?.Status ?? CourseOfferingStatus.Open,
                SubjectId: sub?.Id ?? Guid.Empty,
                SubjectCode: sub?.Code ?? "—",
                SubjectName: sub?.Name ?? "—",
                FacultyId: fac?.Id ?? Guid.Empty,
                FacultyCode: fac?.Code ?? "—",
                FacultyName: fac?.Name ?? "—",
                SemesterId: off?.SemesterId ?? Guid.Empty,
                SemesterCode: semInfo?.Code ?? "—",
                AcademicYearCode: semInfo?.YearCode ?? "—",
                ClassId: s.ClassId,
                ClassCode: cls?.Code ?? s.SnapshotClassCode,
                ClassName: cls?.Name ?? s.SnapshotClassCode,
                ClassType: cls?.Type ?? ClassType.Platoon,
                StudentId: s.StudentId,
                RosterOrderNumber: s.RosterOrderNumber,
                StudentCode: s.SnapshotStudentCode,
                StudentFullName: s.SnapshotStudentFullName,
                SnapshotClassCode: s.SnapshotClassCode,
                TotalPlannedPeriods: s.TotalPlannedPeriods,
                ConfirmedSessionsCount: s.ConfirmedSessionsCount,
                UnconfirmedSessionsCount: s.UnconfirmedSessionsCount,
                TotalConfirmedPeriods: s.TotalConfirmedPeriods,
                TotalAttendedPeriods: s.TotalAttendedPeriods,
                ExcusedAbsentSessionsCount: s.ExcusedAbsentSessionsCount,
                UnexcusedAbsentSessionsCount: s.UnexcusedAbsentSessionsCount,
                ExcusedAbsentPeriods: s.ExcusedAbsentPeriods,
                UnexcusedAbsentPeriods: s.UnexcusedAbsentPeriods,
                TotalAbsentPeriods: s.TotalAbsentPeriods,
                EvaluatedAbsentPeriods: s.EvaluatedAbsentPeriods,
                AttendanceRate: s.AttendanceRate,
                AttendanceRatePercentage: ratePct,
                MaxAllowedAbsenceRatePercentage: maxPct,
                MaxAllowedAbsentPeriods: s.MaxAllowedAbsentPeriods,
                RemainingAllowedAbsentPeriods: s.RemainingAllowedAbsentPeriods,
                IncludeExcusedAbsencesInRate: s.IncludeExcusedAbsencesInRate,
                EligibilityResult: s.EligibilityResult,
                WarningLevel: s.WarningLevel,
                ExceedsAbsenceLimit: s.ExceedsAbsenceLimit,
                HasAbnormalWarning: s.HasAbnormalWarning,
                ReasonCode: s.ReasonCode,
                ReasonSummary: s.ReasonSummary,
                LastCalculatedAt: s.LastCalculatedAt);
        }).ToList();
    }

    private static IReadOnlyList<AttendanceStatisticsRowDto> BuildGroupedStatisticsFromDtos(
        IReadOnlyList<StudentCourseAttendanceItemDto> dtos,
        AttendanceStatisticsGroupBy groupBy)
    {
        if (dtos.Count == 0)
        {
            return [];
        }

        return groupBy switch
        {
            AttendanceStatisticsGroupBy.ByClassOrPlatoon => dtos
                .GroupBy(x => x.ClassId)
                .Select(g =>
                {
                    var f = g.First();
                    return AggregateStatisticsGroup(
                        groupEntityId: g.Key,
                        groupBy: groupBy,
                        groupCode: f.ClassCode,
                        groupName: f.ClassName,
                        secondaryLabel: f.ClassType == ClassType.Platoon ? "Lớp Trung đội (PLATOON)" : "Lớp Học phần / Tùy chọn (CUSTOM)",
                        classType: f.ClassType,
                        rows: g);
                })
                .OrderByDescending(x => x.ExceededIneligibleCount)
                .ThenBy(x => x.GroupCode)
                .ToList(),

            AttendanceStatisticsGroupBy.ByFaculty => dtos
                .GroupBy(x => x.FacultyId)
                .Select(g =>
                {
                    var f = g.First();
                    return AggregateStatisticsGroup(
                        groupEntityId: g.Key,
                        groupBy: groupBy,
                        groupCode: f.FacultyCode,
                        groupName: f.FacultyName,
                        secondaryLabel: null,
                        classType: null,
                        rows: g);
                })
                .OrderByDescending(x => x.ExceededIneligibleCount)
                .ThenBy(x => x.GroupCode)
                .ToList(),

            _ => dtos
                .GroupBy(x => x.CourseOfferingId)
                .Select(g =>
                {
                    var f = g.First();
                    return AggregateStatisticsGroup(
                        groupEntityId: g.Key,
                        groupBy: AttendanceStatisticsGroupBy.ByCourseOffering,
                        groupCode: f.CourseOfferingCode,
                        groupName: f.SubjectName,
                        secondaryLabel: $"{f.ClassCode} ({f.ClassType}) · {f.FacultyName}",
                        classType: f.ClassType,
                        rows: g);
                })
                .OrderByDescending(x => x.ExceededIneligibleCount)
                .ThenBy(x => x.GroupCode)
                .ToList()
        };
    }

    private static AttendanceStatisticsRowDto AggregateStatisticsGroup(
        Guid groupEntityId,
        AttendanceStatisticsGroupBy groupBy,
        string groupCode,
        string groupName,
        string? secondaryLabel,
        ClassType? classType,
        IEnumerable<StudentCourseAttendanceItemDto> rows)
    {
        var list = rows.ToList();
        int totalPlanned = list.Sum(x => x.TotalPlannedPeriods);
        int totalAttended = list.Sum(x => x.TotalAttendedPeriods);
        int totalExcused = list.Sum(x => x.ExcusedAbsentPeriods);
        int totalUnexcused = list.Sum(x => x.UnexcusedAbsentPeriods);
        int totalAbsent = list.Sum(x => x.TotalAbsentPeriods);

        decimal? overallRatePct = totalPlanned > 0
            ? Math.Round((decimal)totalAbsent / totalPlanned * 100m, 2, MidpointRounding.AwayFromZero)
            : null;

        return new AttendanceStatisticsRowDto(
            GroupEntityId: groupEntityId,
            GroupBy: groupBy,
            GroupCode: groupCode,
            GroupName: groupName,
            SecondaryLabel: secondaryLabel,
            ClassType: classType,
            DistinctCourseOfferingsCount: list.Select(x => x.CourseOfferingId).Distinct().Count(),
            TotalStudentCourseRecords: list.Count,
            TotalPlannedStudentPeriods: totalPlanned,
            TotalConfirmedAttendedPeriods: totalAttended,
            TotalExcusedAbsentPeriods: totalExcused,
            TotalUnexcusedAbsentPeriods: totalUnexcused,
            TotalAbsentPeriods: totalAbsent,
            OverallAbsenceRatePercentage: overallRatePct,
            EligibleRecordsCount: list.Count(x => x.EligibilityResult == AttendanceEligibilityOutcome.Eligible),
            ExceededIneligibleCount: list.Count(x => x.EligibilityResult == AttendanceEligibilityOutcome.Ineligible),
            ApproachingThresholdCount: list.Count(x => x.WarningLevel == AttendanceWarningLevel.ApproachingThreshold),
            MissingPlannedPeriodsCount: list.Count(x => x.EligibilityResult == AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods));
    }

    private bool HasInstitutionWideAttendanceRead(UserDataScopeContext scope)
        => scope.HasInstitutionWideAcademicRead
           || scope.HasInstitutionWideAcademicManage
           || scope.HasInstitutionWideStudentManage
           || currentUser.Roles.Contains(SystemRoles.BoardOfDirectors)
           || currentUser.Roles.Contains(SystemRoles.AcademicAffairs)
           || currentUser.Roles.Contains(SystemRoles.StudentAffairs);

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

    private async Task<List<Guid>> ResolveEffectiveLecturerOfferingIdsAsync(
        UserDataScopeContext scope,
        CancellationToken cancellationToken)
    {
        var set = scope.AssignedCourseOfferingIds.ToHashSet();
        if (!currentUser.UserId.HasValue)
        {
            return set.ToList();
        }

        var selfUserId = currentUser.UserId.Value;
        var myLecturerId = await (
            from l in personnelDb.Lecturers.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
            where s.UserId == selfUserId && l.IsActive && s.IsActive
            select (Guid?)l.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (myLecturerId.HasValue)
        {
            var assignedOfferings = await academicDb.CourseOfferingLecturers
                .AsNoTracking()
                .Where(cl => cl.LecturerId == myLecturerId.Value && cl.IsActive)
                .Select(cl => cl.CourseOfferingId)
                .ToListAsync(cancellationToken);

            foreach (var oid in assignedOfferings)
            {
                set.Add(oid);
            }

            var scheduledOfferings = await (
                from sl in academicDb.ScheduledLessons.AsNoTracking()
                join sll in academicDb.ScheduledLessonLecturers.AsNoTracking() on sl.Id equals sll.ScheduledLessonId
                where sll.LecturerId == myLecturerId.Value
                select sl.CourseOfferingId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var oid in scheduledOfferings)
            {
                set.Add(oid);
            }

            var actualTaughtOfferings = await academicDb.ActualLessons
                .AsNoTracking()
                .Where(al => al.TaughtByLecturerId == myLecturerId.Value)
                .Select(al => al.CourseOfferingId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var oid in actualTaughtOfferings)
            {
                set.Add(oid);
            }
        }

        return set.ToList();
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

    private async Task<AttendanceEligibilityPolicyOptions> LoadAttendanceEligibilityPolicyAsync(
        CancellationToken cancellationToken)
    {
        try
        {
            var json = await auditDb.BusinessConfigurations
                .AsNoTracking()
                .Where(c => c.Key == AttendanceEligibilityEvaluator.BusinessConfigurationKey)
                .Select(c => c.ValueJson)
                .FirstOrDefaultAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(json))
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                decimal maxRate = root.TryGetProperty("maxAllowedAbsenceRate", out var pRate) && pRate.TryGetDecimal(out var parsedRate)
                    ? parsedRate
                    : AttendanceEligibilityEvaluator.DefaultMaxAllowedAbsenceRate;

                bool includeExcused = AttendanceEligibilityPolicyOptions.Default.IncludeExcusedAbsencesInEligibilityRate;
                if (root.TryGetProperty("includeExcusedAbsences", out var pExc1) && pExc1.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    includeExcused = pExc1.GetBoolean();
                }
                else if (root.TryGetProperty("includeExcusedAbsencesInEligibilityRate", out var pExc2) && pExc2.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    includeExcused = pExc2.GetBoolean();
                }

                var policy = new AttendanceEligibilityPolicyOptions(maxRate, includeExcused);
                policy.Validate();
                return policy;
            }
        }
        catch
        {
            // Fallback to safe confirmed 20% baseline
        }

        return AttendanceEligibilityPolicyOptions.Default;
    }
}
