using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Grade;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Notification;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

/// <summary>
/// Implements Slice 3D: Exam Eligibility Assessment, Homeroom Final Approval, Immutable ApprovalSnapshot
/// persistence, Versioned Re-evaluation, Excel/PDF Document Export, and Approved Candidate feed for Slice 5
/// (SRS FR-ELG-001..011, FR-EX-015..016, DEC-ADR-016, DEC-ADR-017).
/// </summary>
public sealed class ExamEligibilityService(
    AcademicDbContext academicDb,
    PersonnelDbContext personnelDb,
    AuditDbContext auditDb,
    NotificationDbContext notificationDb,
    IComponentGradeReadProvider componentGradeProvider,
    IAttendanceSummarySynchronizer attendanceSynchronizer,
    ICurrentUserService currentUser,
    IDataScopeService dataScopeService,
    IAuditService auditService,
    ICorrelationContext correlationContext,
    IBusinessClock clock) : IExamEligibilityService, IEligibilityApprovedCandidateProvider
{
    public const string DefaultInstitutionName = "Học viện Kỹ thuật và Công nghệ An ninh";

    // =========================================================================
    // 1. OVERVIEW KPIs & MANAGEABLE OFFERINGS LOOKUP
    // =========================================================================

    public async Task<EligibilityOverviewKpiDto> GetOverviewKpisAsync(
        GetEligibilityOverviewQuery query,
        CancellationToken cancellationToken = default)
    {
        var policy = await LoadEligibilityPolicyAsync(cancellationToken);
        var scopedOfferingIds = await ResolveScopedCourseOfferingIdsAsync(
            query.AcademicYearIdFilter,
            query.SemesterIdFilter,
            query.FacultyIdFilter,
            query.ClassIdFilter,
            classTypeFilter: null,
            courseOfferingIdFilter: null,
            cancellationToken);

        if (scopedOfferingIds.Count == 0)
        {
            return new EligibilityOverviewKpiDto(
                TotalApprovalRecordsCount: 0,
                DraftOrReturnedRecordsCount: 0,
                PendingHomeroomApprovalCount: 0,
                ApprovedLatestRecordsCount: 0,
                OfferingsWithoutReviewCount: 0,
                TotalApprovedEligibleStudentsCount: 0,
                CurrentMaxAllowedAbsenceRatePercent: Math.Round(policy.EffectiveAttendancePolicy.MaxAllowedAbsenceRate * 100m, 2, MidpointRounding.AwayFromZero),
                CurrentMinRequiredBp: policy.MinRequiredBp);
        }

        var records = await academicDb.ExamEligibilityApprovalRecords
            .AsNoTracking()
            .Where(r => scopedOfferingIds.Contains(r.CourseOfferingId))
            .Select(r => new
            {
                r.Id,
                r.CourseOfferingId,
                r.VersionNumber,
                r.Status,
                r.EligibleCount
            })
            .ToListAsync(cancellationToken);

        var offeringsWithRecords = records.Select(r => r.CourseOfferingId).Distinct().Count();
        var activeOfferingsTotal = await academicDb.CourseOfferings
            .AsNoTracking()
            .CountAsync(o => scopedOfferingIds.Contains(o.Id) && o.Status != CourseOfferingStatus.Draft, cancellationToken);

        var approvedActive = records.Where(r => r.Status == EligibilityApprovalStatus.Approved).ToList();

        return new EligibilityOverviewKpiDto(
            TotalApprovalRecordsCount: records.Count,
            DraftOrReturnedRecordsCount: records.Count(r => r.Status is EligibilityApprovalStatus.Draft or EligibilityApprovalStatus.Returned),
            PendingHomeroomApprovalCount: records.Count(r => r.Status == EligibilityApprovalStatus.PendingApproval),
            ApprovedLatestRecordsCount: approvedActive.Count,
            OfferingsWithoutReviewCount: Math.Max(0, activeOfferingsTotal - offeringsWithRecords),
            TotalApprovedEligibleStudentsCount: approvedActive.Sum(r => r.EligibleCount),
            CurrentMaxAllowedAbsenceRatePercent: Math.Round(policy.EffectiveAttendancePolicy.MaxAllowedAbsenceRate * 100m, 2, MidpointRounding.AwayFromZero),
            CurrentMinRequiredBp: policy.MinRequiredBp);
    }

    public async Task<IReadOnlyList<EligibilityCourseCandidateOptionDto>> GetManageableCourseOfferingsForEligibilityAsync(
        Guid? semesterIdFilter,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission(PermissionCatalog.Eligibility.Manage))
        {
            return [];
        }

        var myVerifiedHomeroomClassIds = await ResolveCurrentUserVerifiedHomeroomClassIdsAsync(clock.BusinessNow, cancellationToken);
        if (myVerifiedHomeroomClassIds.Count == 0)
        {
            return [];
        }

        var offeringsQuery =
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            join sem in academicDb.Semesters.AsNoTracking() on co.SemesterId equals sem.Id
            where myVerifiedHomeroomClassIds.Contains(co.ClassId)
                  && co.Status != CourseOfferingStatus.Draft
                  && co.Status != CourseOfferingStatus.Closed
            select new { Offering = co, Subject = sub, Semester = sem };

        if (semesterIdFilter.HasValue)
        {
            offeringsQuery = offeringsQuery.Where(x => x.Offering.SemesterId == semesterIdFilter.Value);
        }

        var offerings = await offeringsQuery
            .OrderByDescending(x => x.Semester.StartDate)
            .ThenBy(x => x.Offering.Code)
            .Take(300)
            .ToListAsync(cancellationToken);

        if (offerings.Count == 0)
        {
            return [];
        }

        var offeringIds = offerings.Select(x => x.Offering.Id).ToList();
        var classIds = offerings.Select(x => x.Offering.ClassId).Distinct().ToList();
        var facultyIds = offerings.Select(x => x.Subject.FacultyId).Distinct().ToList();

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

        var existingRecords = await academicDb.ExamEligibilityApprovalRecords
            .AsNoTracking()
            .Where(r => offeringIds.Contains(r.CourseOfferingId))
            .OrderByDescending(r => r.VersionNumber)
            .ToListAsync(cancellationToken);

        var latestByOffering = existingRecords
            .GroupBy(r => r.CourseOfferingId)
            .ToDictionary(g => g.Key, g => g.First());

        var results = new List<EligibilityCourseCandidateOptionDto>(offerings.Count);
        foreach (var row in offerings)
        {
            classesMap.TryGetValue(row.Offering.ClassId, out var cls);
            facultiesMap.TryGetValue(row.Subject.FacultyId, out var fac);
            latestByOffering.TryGetValue(row.Offering.Id, out var latest);
            int activeCount = rosterCounts.GetValueOrDefault(row.Offering.Id, 0);

            var statusSuffix = latest is null
                ? "Chưa lập biên bản"
                : $"Hiện có v{latest.VersionNumber} – {latest.Status.ToVietnamese()}";

            var classCode = cls?.Code ?? "—";
            results.Add(new EligibilityCourseCandidateOptionDto(
                CourseOfferingId: row.Offering.Id,
                CourseOfferingCode: row.Offering.Code,
                SubjectCode: row.Subject.Code,
                SubjectName: row.Subject.Name,
                SemesterCode: row.Semester.Code,
                SemesterName: row.Semester.Name,
                FacultyName: fac?.Name ?? "—",
                ClassId: row.Offering.ClassId,
                ClassCode: classCode,
                ClassName: cls?.Name ?? "—",
                ClassType: cls?.Type ?? ClassType.Platoon,
                ActiveStudentsCount: activeCount,
                LatestApprovalRecordId: latest?.Id,
                LatestVersionNumber: latest?.VersionNumber,
                LatestStatus: latest?.Status,
                DisplayLabel: $"{row.Offering.Code} – {row.Subject.Name} (Lớp {classCode} · {activeCount} HV · {statusSuffix})"));
        }

        return results;
    }

    // =========================================================================
    // 2. PAGED REVIEWS, DETAIL & FROZEN SNAPSHOT QUERIES
    // =========================================================================

    public async Task<PagedResult<EligibilityApprovalListItemDto>> GetEligibilityReviewsPagedAsync(
        GetEligibilityReviewsPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var scopedOfferingIds = await ResolveScopedCourseOfferingIdsAsync(
            query.AcademicYearIdFilter,
            query.SemesterIdFilter,
            query.FacultyIdFilter,
            query.ClassIdFilter,
            query.ClassTypeFilter,
            query.CourseOfferingIdFilter,
            cancellationToken);

        if (scopedOfferingIds.Count == 0)
        {
            return new PagedResult<EligibilityApprovalListItemDto>(
                [],
                0,
                query.NormalizedPageIndex,
                query.NormalizedPageSize);
        }

        var dbQuery = academicDb.ExamEligibilityApprovalRecords
            .AsNoTracking()
            .Where(r => scopedOfferingIds.Contains(r.CourseOfferingId));

        if (query.StatusFilter.HasValue)
        {
            dbQuery = dbQuery.Where(r => r.Status == query.StatusFilter.Value);
        }

        if (query.OnlyLatestVersion)
        {
            dbQuery = dbQuery.Where(r =>
                !academicDb.ExamEligibilityApprovalRecords.Any(other =>
                    other.CourseOfferingId == r.CourseOfferingId
                    && other.VersionNumber > r.VersionNumber));
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            var matchingClassIds = await personnelDb.Classes
                .AsNoTracking()
                .Where(c => c.Code.Contains(term) || c.Name.Contains(term))
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            dbQuery = dbQuery.Where(r =>
                r.Code.Contains(term)
                || r.PreparedByFullName.Contains(term)
                || (r.ApprovedByFullName != null && r.ApprovedByFullName.Contains(term))
                || matchingClassIds.Contains(r.ClassId)
                || academicDb.CourseOfferings.Any(co =>
                    co.Id == r.CourseOfferingId
                    && (co.Code.Contains(term)
                        || academicDb.Subjects.Any(sub => sub.Id == co.SubjectId && (sub.Code.Contains(term) || sub.Name.Contains(term))))));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var entities = await dbQuery
            .OrderByDescending(r => r.Status == EligibilityApprovalStatus.PendingApproval)
            .ThenByDescending(r => r.LastEvaluatedAt)
            .ThenByDescending(r => r.VersionNumber)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        var dtos = await BuildListItemDtosAsync(entities, cancellationToken);

        return new PagedResult<EligibilityApprovalListItemDto>(
            dtos,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }

    public async Task<EligibilityApprovalDetailDto> GetEligibilityReviewDetailAsync(
        Guid approvalRecordId,
        CancellationToken cancellationToken = default)
    {
        var record = await GetRecordWithinActorReadScopeAsync(approvalRecordId, asTracking: false, cancellationToken);
        var adminCtx = await LoadAdministrativeContextAsync(record.CourseOfferingId, cancellationToken);

        var assessments = await academicDb.ExamEligibilityAssessments
            .AsNoTracking()
            .Where(a => a.ApprovalRecordId == record.Id)
            .OrderBy(a => a.RosterOrderNumber)
            .ThenBy(a => a.SnapshotStudentCode)
            .ToListAsync(cancellationToken);

        var histories = await academicDb.ExamEligibilityWorkflowHistories
            .AsNoTracking()
            .Where(h => h.ApprovalRecordId == record.Id)
            .OrderByDescending(h => h.OccurredAt)
            .ToListAsync(cancellationToken);

        var allVersions = await academicDb.ExamEligibilityApprovalRecords
            .AsNoTracking()
            .Where(r => r.CourseOfferingId == record.CourseOfferingId)
            .OrderByDescending(r => r.VersionNumber)
            .ToListAsync(cancellationToken);

        var snapshotEntity = await academicDb.ApprovalSnapshots
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.ApprovalRecordId == record.Id, cancellationToken);

        var activeHomeroom = await GetActiveHomeroomForClassAsync(record.ClassId, clock.BusinessNow, cancellationToken);
        var myHomeroomClassIds = await ResolveCurrentUserVerifiedHomeroomClassIdsAsync(clock.BusinessNow, cancellationToken);

        bool isMyActiveHomeroomClass = myHomeroomClassIds.Contains(record.ClassId);
        bool canManageThisClass = currentUser.HasPermission(PermissionCatalog.Eligibility.Manage)
                                  && isMyActiveHomeroomClass;
        bool hasOpenSiblingVersion = allVersions.Any(v => !v.IsImmutableApprovedOrSuperseded);
        int maxVersion = allVersions.Count > 0 ? allVersions.Max(v => v.VersionNumber) : record.VersionNumber;

        bool canApproveThisClass = currentUser.HasPermission(PermissionCatalog.Eligibility.Approve)
                                   && isMyActiveHomeroomClass;

        var bpSampleCheck = await componentGradeProvider.GetComponentGradesForCourseOfferingAsync(record.CourseOfferingId, cancellationToken);
        bool usesDevDemoBp = bpSampleCheck.Values.Any(v => v.IsDevelopmentDemoSample);

        return new EligibilityApprovalDetailDto(
            Id: record.Id,
            Code: record.Code,
            CourseOfferingId: record.CourseOfferingId,
            CourseOfferingCode: adminCtx.CourseOfferingCode,
            InstitutionName: adminCtx.InstitutionName,
            AcademicYearCode: adminCtx.AcademicYearCode,
            AcademicYearName: adminCtx.AcademicYearName,
            SemesterCode: adminCtx.SemesterCode,
            SemesterName: adminCtx.SemesterName,
            FacultyCode: adminCtx.FacultyCode,
            FacultyName: adminCtx.FacultyName,
            SubjectCode: adminCtx.SubjectCode,
            SubjectName: adminCtx.SubjectName,
            ClassId: record.ClassId,
            ClassCode: adminCtx.ClassCode,
            ClassName: adminCtx.ClassName,
            ClassType: adminCtx.ClassType,
            VersionNumber: record.VersionNumber,
            PreviousApprovalRecordId: record.PreviousApprovalRecordId,
            ReevaluationReason: record.ReevaluationReason,
            Status: record.Status,
            TotalStudentsCount: record.TotalStudentsCount,
            EligibleCount: record.EligibleCount,
            IneligibleCount: record.IneligibleCount,
            NeedsDataCount: record.NeedsDataCount,
            MaxAllowedAbsenceRatePercent: Math.Round(record.MaxAllowedAbsenceRate * 100m, 2, MidpointRounding.AwayFromZero),
            IncludeExcusedAbsencesInRate: record.IncludeExcusedAbsencesInRate,
            MinRequiredBp: record.MinRequiredBp,
            UsesDevelopmentDemoBpSample: usesDevDemoBp,
            PreparedByFullName: record.PreparedByFullName,
            PreparedAt: record.PreparedAt,
            LastEvaluatedAt: record.LastEvaluatedAt,
            SubmittedByFullName: record.SubmittedByFullName,
            SubmittedAt: record.SubmittedAt,
            SubmissionNote: record.SubmissionNote,
            ReturnedByFullName: record.ReturnedByFullName,
            ReturnedAt: record.ReturnedAt,
            ReturnReason: record.ReturnReason,
            ActiveHomeroomStaffCode: activeHomeroom?.StaffCode,
            ActiveHomeroomStaffName: activeHomeroom?.StaffFullName,
            ApprovedByFullName: record.ApprovedByFullName,
            ApprovedAt: record.ApprovedAt,
            VerifiedHomeroomAssignmentId: record.VerifiedHomeroomAssignmentId,
            ApprovalNotes: record.ApprovalNotes,
            CanCurrentUserRefreshOrEditNotes: canManageThisClass && !record.IsImmutableApprovedOrSuperseded,
            CanCurrentUserSubmitToHomeroom: false,
            CanCurrentUserApproveOrReturn: canApproveThisClass && !record.IsImmutableApprovedOrSuperseded,
            CanCurrentUserCreateReevaluation: canManageThisClass
                                              && record.IsImmutableApprovedOrSuperseded
                                              && record.VersionNumber == maxVersion
                                              && !hasOpenSiblingVersion,
            FrozenSnapshot: snapshotEntity is null ? null : MapSnapshotSummary(snapshotEntity),
            Assessments: assessments.Select(MapAssessmentDto).ToList(),
            WorkflowHistories: histories.Select(h => new EligibilityWorkflowHistoryItemDto(
                h.Id,
                h.VersionNumber,
                h.ActionType,
                h.FromStatus,
                h.ToStatus,
                h.ActorUserName,
                h.ActorFullName,
                h.ReasonOrNote,
                h.OccurredAt)).ToList(),
            AllCourseVersions: allVersions.Select(v => new EligibilityVersionLinkDto(
                v.Id,
                v.Code,
                v.VersionNumber,
                v.Status,
                v.EligibleCount,
                v.IneligibleCount,
                v.NeedsDataCount,
                v.PreparedAt,
                v.ApprovedAt,
                v.ApprovedByFullName)).ToList());
    }

    public async Task<ApprovalSnapshotDetailDto> GetApprovalSnapshotDetailAsync(
        Guid approvalRecordId,
        CancellationToken cancellationToken = default)
    {
        var record = await GetRecordWithinActorReadScopeAsync(approvalRecordId, asTracking: false, cancellationToken);

        var snapshot = await academicDb.ApprovalSnapshots
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.ApprovalRecordId == record.Id, cancellationToken)
            ?? throw new NotFoundAppException("Biên bản này chưa được Chủ nhiệm lớp phê duyệt nên chưa có bản chốt ApprovalSnapshot bất biến.");

        var studentItems = await academicDb.ApprovalSnapshotStudentItems
            .AsNoTracking()
            .Where(i => i.ApprovalSnapshotId == snapshot.Id)
            .OrderBy(i => i.RosterOrderNumber)
            .ThenBy(i => i.StudentCode)
            .ToListAsync(cancellationToken);

        return new ApprovalSnapshotDetailDto(
            Summary: MapSnapshotSummary(snapshot),
            InstitutionName: snapshot.InstitutionName,
            AcademicYearCode: snapshot.AcademicYearCode,
            AcademicYearName: snapshot.AcademicYearName,
            SemesterCode: snapshot.SemesterCode,
            SemesterName: snapshot.SemesterName,
            FacultyCode: snapshot.FacultyCode,
            FacultyName: snapshot.FacultyName,
            SubjectCode: snapshot.SubjectCode,
            SubjectName: snapshot.SubjectName,
            CourseOfferingCode: snapshot.CourseOfferingCode,
            ClassCode: snapshot.ClassCode,
            ClassName: snapshot.ClassName,
            ClassType: snapshot.ClassType,
            PreparedByFullName: snapshot.PreparedByFullName,
            PreparedAt: snapshot.PreparedAt,
            ApprovalNotes: snapshot.ApprovalNotes,
            FullDocumentSnapshotJson: snapshot.FullDocumentSnapshotJson,
            StudentItems: studentItems.Select(i => new ApprovalSnapshotStudentItemDto(
                Id: i.Id,
                StudentId: i.StudentId,
                RosterOrderNumber: i.RosterOrderNumber,
                StudentCode: i.StudentCode,
                StudentFullName: i.StudentFullName,
                SnapshotClassCode: i.SnapshotClassCode,
                Classification: i.Classification,
                StudentStatus: i.StudentStatus,
                ComponentGradeBp: i.ComponentGradeBp,
                IsComponentGradeConfirmed: i.IsComponentGradeConfirmed,
                TotalPlannedPeriods: i.TotalPlannedPeriods,
                ConfirmedSessionsCount: i.ConfirmedSessionsCount,
                AttendedPeriods: i.AttendedPeriods,
                ExcusedAbsentPeriods: i.ExcusedAbsentPeriods,
                UnexcusedAbsentPeriods: i.UnexcusedAbsentPeriods,
                TotalAbsentPeriods: i.TotalAbsentPeriods,
                EvaluatedAbsentPeriods: i.EvaluatedAbsentPeriods,
                AttendanceRate: i.AttendanceRate,
                AttendanceRatePercentage: i.AttendanceRate.HasValue
                    ? Math.Round(i.AttendanceRate.Value * 100m, 2, MidpointRounding.AwayFromZero)
                    : null,
                IsAttendanceEligible: i.IsAttendanceEligible,
                AssessedAt: i.AssessedAt,
                ReasonSummary: i.ReasonSummary,
                ReviewerComparisonNote: i.ReviewerComparisonNote)).ToList());
    }

    // =========================================================================
    // 3. WRITE COMMANDS (CREATE/REFRESH, NOTE, SUBMIT, RETURN, APPROVE + FREEZE, RE-EVALUATE)
    // =========================================================================

    public async Task<Guid> CreateOrRefreshEligibilityReviewAsync(
        CreateOrRefreshEligibilityReviewCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;
        var now = clock.BusinessNow;

        var offering = await GetOfferingForManageAsync(command.CourseOfferingId, cancellationToken);
        var subject = await academicDb.Subjects.AsNoTracking().FirstAsync(s => s.Id == offering.SubjectId, cancellationToken);
        var semester = await academicDb.Semesters.AsNoTracking().FirstAsync(s => s.Id == offering.SemesterId, cancellationToken);

        var existingRecords = await academicDb.ExamEligibilityApprovalRecords
            .Where(r => r.CourseOfferingId == offering.Id)
            .OrderByDescending(r => r.VersionNumber)
            .ToListAsync(cancellationToken);

        var latest = existingRecords.FirstOrDefault();
        if (latest is not null && latest.IsImmutableApprovedOrSuperseded)
        {
            throw new DomainException(
                "ELIGIBILITY_ALREADY_APPROVED_USE_REEVALUATION",
                $"Lớp học phần đã có biên bản '{latest.Code}' được Chủ nhiệm lớp phê duyệt chốt. Để xét lại mà không làm thay đổi biên bản cũ, vui lòng dùng chức năng 'Lập phiên bản xét lại mới' kèm lý do (FR-ELG-009).");
        }

        var policy = await LoadEligibilityPolicyAsync(cancellationToken);

        // Keep Slice 3C read projection synchronized in the same transaction
        await attendanceSynchronizer.SynchronizeCourseOfferingSummariesAsync(offering.Id, cancellationToken);

        if (latest is not null && latest.IsEditableDraftOrReturned)
        {
            var oldAssessments = await academicDb.ExamEligibilityAssessments
                .Where(a => a.ApprovalRecordId == latest.Id)
                .ToListAsync(cancellationToken);

            var preservedNotesByStudent = oldAssessments
                .Where(a => !string.IsNullOrWhiteSpace(a.ReviewerComparisonNote))
                .ToDictionary(a => a.StudentId, a => a.ReviewerComparisonNote);

            academicDb.ExamEligibilityAssessments.RemoveRange(oldAssessments);

            var refreshedAssessments = await BuildFreshAssessmentsForRecordAsync(
                latest.Id,
                offering.Id,
                policy,
                now,
                preservedNotesByStudent,
                cancellationToken);

            latest.ApplyEvaluationSummary(refreshedAssessments, policy, now, actorUserName);
            academicDb.ExamEligibilityAssessments.AddRange(refreshedAssessments);
            academicDb.ExamEligibilityWorkflowHistories.Add(ExamEligibilityWorkflowHistory.Record(
                latest.Id,
                offering.Id,
                latest.VersionNumber,
                EligibilityWorkflowActionType.Refreshed,
                latest.Status,
                latest.Status,
                actorId,
                actorUserName,
                actorFullName,
                "Tổng hợp cập nhật lại dữ liệu nguồn (Sổ đầu bài, Chuyên cần, Điểm BP và Trạng thái học viên).",
                now));

            await academicDb.SaveChangesAsync(cancellationToken);

            await auditService.RecordAsync(
                "ELIGIBILITY_REVIEW_REFRESHED",
                "ExamEligibilityApprovalRecord",
                latest.Id.ToString(),
                afterState: new
                {
                    latest.Code,
                    latest.VersionNumber,
                    latest.TotalStudentsCount,
                    latest.EligibleCount,
                    latest.IneligibleCount,
                    latest.NeedsDataCount
                },
                reason: "Cập nhật tổng hợp dữ liệu xét tư cách dự thi",
                cancellationToken: cancellationToken);

            return latest.Id;
        }

        var createdRecord = ExamEligibilityApprovalRecord.CreateInitialDraft(
            offering.Code,
            offering.Id,
            semester.AcademicYearId,
            semester.Id,
            subject.Id,
            subject.FacultyId,
            offering.ClassId,
            policy,
            actorId,
            actorFullName,
            actorUserName,
            now);

        var initialAssessments = await BuildFreshAssessmentsForRecordAsync(
            createdRecord.Id,
            offering.Id,
            policy,
            now,
            preservedNotesByStudent: null,
            cancellationToken);

        createdRecord.ApplyEvaluationSummary(initialAssessments, policy, now, actorUserName);

        academicDb.ExamEligibilityApprovalRecords.Add(createdRecord);
        academicDb.ExamEligibilityAssessments.AddRange(initialAssessments);
        academicDb.ExamEligibilityWorkflowHistories.Add(ExamEligibilityWorkflowHistory.Record(
            createdRecord.Id,
            offering.Id,
            createdRecord.VersionNumber,
            EligibilityWorkflowActionType.Created,
            fromStatus: null,
            toStatus: createdRecord.Status,
            actorUserId: actorId,
            actorUserName: actorUserName,
            actorFullName: actorFullName,
            reasonOrNote: "Khởi tạo biên bản xét duyệt tư cách dự thi lần đầu (Phiên bản v1).",
            occurredAt: now));

        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "ELIGIBILITY_REVIEW_CREATED",
            "ExamEligibilityApprovalRecord",
            createdRecord.Id.ToString(),
            afterState: new
            {
                createdRecord.Code,
                createdRecord.CourseOfferingId,
                createdRecord.VersionNumber,
                createdRecord.TotalStudentsCount,
                createdRecord.EligibleCount,
                createdRecord.IneligibleCount,
                createdRecord.NeedsDataCount
            },
            reason: $"Khởi tạo biên bản xét tư cách dự thi {createdRecord.Code}",
            cancellationToken: cancellationToken);

        return createdRecord.Id;
    }

    public async Task UpdateAssessmentReviewerNoteAsync(
        UpdateAssessmentReviewerNoteCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;
        var now = clock.BusinessNow;

        var record = await GetRecordWithinActorReadScopeAsync(command.ApprovalRecordId, asTracking: true, cancellationToken);
        _ = await GetOfferingForManageAsync(record.CourseOfferingId, cancellationToken);

        var assessment = await academicDb.ExamEligibilityAssessments
            .FirstOrDefaultAsync(a => a.Id == command.AssessmentId && a.ApprovalRecordId == record.Id, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy dòng đánh giá học viên trong biên bản.");

        var beforeNote = assessment.ReviewerComparisonNote;
        assessment.UpdateReviewerComparisonNote(command.ReviewerComparisonNote, record.Status);

        academicDb.ExamEligibilityWorkflowHistories.Add(ExamEligibilityWorkflowHistory.Record(
            record.Id,
            record.CourseOfferingId,
            record.VersionNumber,
            EligibilityWorkflowActionType.ReviewerNoteUpdated,
            record.Status,
            record.Status,
            actorId,
            actorUserName,
            actorFullName,
            $"Ghi chú đối chiếu cho HV {assessment.SnapshotStudentCode}: {assessment.ReviewerComparisonNote ?? "(đã xóa ghi chú)"}",
            now));

        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "ELIGIBILITY_ASSESSMENT_NOTE_UPDATED",
            "ExamEligibilityAssessment",
            assessment.Id.ToString(),
            beforeState: new { ReviewerComparisonNote = beforeNote, Classification = assessment.Classification.ToString() },
            afterState: new { assessment.ReviewerComparisonNote, Classification = assessment.Classification.ToString() },
            reason: "Cập nhật ghi chú đối chiếu (không thay đổi kết quả điều kiện dự thi)",
            cancellationToken: cancellationToken);
    }

    public async Task SubmitEligibilityReviewToHomeroomAsync(
        SubmitEligibilityReviewToHomeroomCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;
        var now = clock.BusinessNow;

        var record = await GetRecordWithinActorReadScopeAsync(command.ApprovalRecordId, asTracking: true, cancellationToken);
        _ = await GetOfferingForManageAsync(record.CourseOfferingId, cancellationToken);

        var beforeStatus = record.Status;
        var history = record.SubmitToHomeroom(actorId, actorUserName, actorFullName, command.SubmissionNote, now);
        academicDb.ExamEligibilityWorkflowHistories.Add(history);
        await academicDb.SaveChangesAsync(cancellationToken);

        // Durable Outbox notification for Homeroom Officer review
        notificationDb.OutboxMessages.Add(OutboxMessage.Create(
            "EXAM_ELIGIBILITY_SUBMITTED_TO_HOMEROOM",
            JsonSerializer.Serialize(new
            {
                ApprovalRecordId = record.Id,
                record.Code,
                record.CourseOfferingId,
                record.ClassId,
                record.VersionNumber,
                record.TotalStudentsCount,
                record.EligibleCount,
                record.IneligibleCount,
                record.NeedsDataCount,
                SubmittedBy = actorFullName,
                SubmittedAt = now
            }),
            now,
            idempotencyKey: $"ELIGIBILITY_SUBMIT_{record.Id}_{now.ToUnixTimeMilliseconds()}",
            correlationId: correlationContext.CorrelationId));
        await notificationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "ELIGIBILITY_REVIEW_SUBMITTED_TO_HOMEROOM",
            "ExamEligibilityApprovalRecord",
            record.Id.ToString(),
            beforeState: new { Status = beforeStatus.ToString() },
            afterState: new
            {
                Status = record.Status.ToString(),
                record.Code,
                record.EligibleCount,
                record.IneligibleCount,
                record.NeedsDataCount
            },
            reason: command.SubmissionNote ?? "Gửi Chủ nhiệm lớp rà soát và phê duyệt biên bản tư cách dự thi",
            cancellationToken: cancellationToken);
    }

    public async Task ReturnEligibilityReviewByHomeroomAsync(
        ReturnEligibilityReviewByHomeroomCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var actorUserName = currentUser.UserName ?? "chunhiem";
        var now = clock.BusinessNow;

        var record = await academicDb.ExamEligibilityApprovalRecords
            .FirstOrDefaultAsync(r => r.Id == command.ApprovalRecordId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy biên bản xét tư cách dự thi.");

        var verifiedHomeroom = await EnforceActiveHomeroomAuthorityForClassAsync(record.ClassId, actorId, now, cancellationToken);

        var beforeStatus = record.Status;
        var history = record.ReturnByHomeroom(
            actorId,
            actorUserName,
            verifiedHomeroom.StaffFullName,
            command.ReturnReason,
            now);

        academicDb.ExamEligibilityWorkflowHistories.Add(history);
        await academicDb.SaveChangesAsync(cancellationToken);

        notificationDb.OutboxMessages.Add(OutboxMessage.Create(
            "EXAM_ELIGIBILITY_RETURNED_BY_HOMEROOM",
            JsonSerializer.Serialize(new
            {
                ApprovalRecordId = record.Id,
                record.Code,
                record.CourseOfferingId,
                record.ClassId,
                ReturnedBy = verifiedHomeroom.StaffFullName,
                ReturnReason = record.ReturnReason,
                ReturnedAt = now
            }),
            now,
            idempotencyKey: $"ELIGIBILITY_RETURN_{record.Id}_{now.ToUnixTimeMilliseconds()}",
            correlationId: correlationContext.CorrelationId));
        await notificationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "ELIGIBILITY_REVIEW_RETURNED_BY_HOMEROOM",
            "ExamEligibilityApprovalRecord",
            record.Id.ToString(),
            beforeState: new { Status = beforeStatus.ToString() },
            afterState: new
            {
                Status = record.Status.ToString(),
                ReturnedByStaffId = verifiedHomeroom.StaffId,
                HomeroomAssignmentId = verifiedHomeroom.AssignmentId
            },
            reason: command.ReturnReason,
            cancellationToken: cancellationToken);
    }

    public async Task<Guid> ApproveEligibilityReviewByHomeroomAsync(
        ApproveEligibilityReviewByHomeroomCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var actorUserName = currentUser.UserName ?? "chunhiem";
        var now = clock.BusinessNow;

        var record = await academicDb.ExamEligibilityApprovalRecords
            .FirstOrDefaultAsync(r => r.Id == command.ApprovalRecordId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy biên bản xét tư cách dự thi cần phê duyệt.");

        // FR-ELG-006: Strict server-side Data Scope + live active HomeroomAssignment check!
        var verifiedHomeroom = await EnforceActiveHomeroomAuthorityForClassAsync(record.ClassId, actorId, now, cancellationToken);

        var assessments = await academicDb.ExamEligibilityAssessments
            .AsNoTracking()
            .Where(a => a.ApprovalRecordId == record.Id)
            .OrderBy(a => a.RosterOrderNumber)
            .ThenBy(a => a.SnapshotStudentCode)
            .ToListAsync(cancellationToken);

        var beforeStatus = record.Status;
        var approveHistory = record.ApproveByHomeroom(
            approvedByUserId: actorId,
            approvedByStaffId: verifiedHomeroom.StaffId,
            actorUserName: actorUserName,
            approvedByFullName: verifiedHomeroom.StaffFullName,
            verifiedHomeroomAssignmentId: verifiedHomeroom.AssignmentId,
            approvalNotes: command.ApprovalNotes,
            now: now);

        academicDb.ExamEligibilityWorkflowHistories.Add(approveHistory);

        // Mark any previous Approved version(s) of this Course Offering as Superseded WITHOUT touching their frozen ApprovalSnapshots!
        var priorApprovedRecords = await academicDb.ExamEligibilityApprovalRecords
            .Where(r => r.CourseOfferingId == record.CourseOfferingId
                        && r.Id != record.Id
                        && r.Status == EligibilityApprovalStatus.Approved)
            .ToListAsync(cancellationToken);

        foreach (var prior in priorApprovedRecords)
        {
            var supHistory = prior.MarkSuperseded(
                record.Id,
                actorId,
                actorUserName,
                verifiedHomeroom.StaffFullName,
                now);
            academicDb.ExamEligibilityWorkflowHistories.Add(supHistory);
        }

        // Freeze immutable ApprovalSnapshot + ApprovalSnapshotStudentItems (FR-ELG-008..010)
        var adminCtx = await LoadAdministrativeContextAsync(record.CourseOfferingId, cancellationToken);
        var policy = await LoadEligibilityPolicyAsync(cancellationToken);
        var additionalRulesJson = JsonSerializer.Serialize(policy.ActiveAdditionalConditions);
        var fullDocumentJson = BuildCanonicalFrozenDocumentJson(record, adminCtx, assessments, verifiedHomeroom, additionalRulesJson);

        var (snapshot, snapshotItems) = ApprovalSnapshot.FreezeApprovedRecord(
            record,
            adminCtx,
            assessments,
            additionalRulesJson,
            fullDocumentJson);

        academicDb.ApprovalSnapshots.Add(snapshot);
        academicDb.ApprovalSnapshotStudentItems.AddRange(snapshotItems);
        await academicDb.SaveChangesAsync(cancellationToken);

        // Durable Outbox notification for QLĐT -> Slice 5 Examination candidate intake
        notificationDb.OutboxMessages.Add(OutboxMessage.Create(
            "EXAM_ELIGIBILITY_APPROVED_BY_HOMEROOM",
            JsonSerializer.Serialize(new
            {
                ApprovalSnapshotId = snapshot.Id,
                ApprovalRecordId = record.Id,
                record.Code,
                record.CourseOfferingId,
                adminCtx.CourseOfferingCode,
                record.ClassId,
                adminCtx.ClassCode,
                record.VersionNumber,
                record.EligibleCount,
                record.IneligibleCount,
                ApprovedBy = verifiedHomeroom.StaffFullName,
                HomeroomAssignmentId = verifiedHomeroom.AssignmentId,
                snapshot.IntegrityHashSha256,
                ApprovedAt = now
            }),
            now,
            idempotencyKey: $"ELIGIBILITY_APPROVED_{snapshot.Id}",
            correlationId: correlationContext.CorrelationId));
        await notificationDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "ELIGIBILITY_REVIEW_APPROVED_BY_HOMEROOM",
            "ExamEligibilityApprovalRecord",
            record.Id.ToString(),
            beforeState: new { Status = beforeStatus.ToString() },
            afterState: new
            {
                Status = record.Status.ToString(),
                ApprovalSnapshotId = snapshot.Id,
                record.Code,
                record.VersionNumber,
                record.EligibleCount,
                record.IneligibleCount,
                ApprovedByStaffId = verifiedHomeroom.StaffId,
                ApprovedByFullName = verifiedHomeroom.StaffFullName,
                HomeroomAssignmentId = verifiedHomeroom.AssignmentId,
                snapshot.IntegrityHashSha256,
                SupersededPreviousRecordIds = priorApprovedRecords.Select(x => x.Id).ToList()
            },
            reason: command.ApprovalNotes ?? $"Chủ nhiệm lớp {adminCtx.ClassCode} phê duyệt chính thức biên bản tư cách dự thi",
            cancellationToken: cancellationToken);

        return snapshot.Id;
    }

    public async Task<Guid> CreateReevaluationVersionAsync(
        CreateReevaluationVersionCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = RequireActorUserId();
        var actorUserName = currentUser.UserName ?? "qldt";
        var actorFullName = string.IsNullOrWhiteSpace(currentUser.FullName) ? actorUserName : currentUser.FullName!;
        var now = clock.BusinessNow;

        var previousRecord = await academicDb.ExamEligibilityApprovalRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == command.PreviousApprovalRecordId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy biên bản phiên bản trước để khởi tạo đợt xét lại.");

        var offering = await GetOfferingForManageAsync(previousRecord.CourseOfferingId, cancellationToken);

        var allCourseRecords = await academicDb.ExamEligibilityApprovalRecords
            .AsNoTracking()
            .Where(r => r.CourseOfferingId == offering.Id)
            .OrderByDescending(r => r.VersionNumber)
            .ToListAsync(cancellationToken);

        var openExisting = allCourseRecords.FirstOrDefault(r =>
            r.Status is EligibilityApprovalStatus.Draft
                or EligibilityApprovalStatus.PendingApproval
                or EligibilityApprovalStatus.Returned);

        Guard.Ensure(
            openExisting is null,
            "ELIGIBILITY_OPEN_VERSION_ALREADY_EXISTS",
            $"Lớp học phần hiện đang có biên bản '{openExisting?.Code}' chưa kết thúc phê duyệt. Không thể tạo chồng phiên bản xét lại mới.");

        var latestApproved = allCourseRecords.First();
        var policy = await LoadEligibilityPolicyAsync(cancellationToken);

        await attendanceSynchronizer.SynchronizeCourseOfferingSummariesAsync(offering.Id, cancellationToken);

        var newVersionRecord = ExamEligibilityApprovalRecord.CreateReevaluationDraft(
            latestApproved,
            offering.Code,
            command.ReevaluationReason,
            policy,
            actorId,
            actorFullName,
            actorUserName,
            now);

        var freshAssessments = await BuildFreshAssessmentsForRecordAsync(
            newVersionRecord.Id,
            offering.Id,
            policy,
            now,
            preservedNotesByStudent: null,
            cancellationToken);

        newVersionRecord.ApplyEvaluationSummary(freshAssessments, policy, now, actorUserName);

        academicDb.ExamEligibilityApprovalRecords.Add(newVersionRecord);
        academicDb.ExamEligibilityAssessments.AddRange(freshAssessments);
        academicDb.ExamEligibilityWorkflowHistories.Add(ExamEligibilityWorkflowHistory.Record(
            newVersionRecord.Id,
            offering.Id,
            newVersionRecord.VersionNumber,
            EligibilityWorkflowActionType.ReevaluationVersionCreated,
            fromStatus: null,
            toStatus: newVersionRecord.Status,
            actorUserId: actorId,
            actorUserName: actorUserName,
            actorFullName: actorFullName,
            reasonOrNote: $"Khởi tạo phiên bản xét lại v{newVersionRecord.VersionNumber} từ biên bản {latestApproved.Code}: {command.ReevaluationReason.Trim()}",
            occurredAt: now));

        await academicDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "ELIGIBILITY_REEVALUATION_VERSION_CREATED",
            "ExamEligibilityApprovalRecord",
            newVersionRecord.Id.ToString(),
            afterState: new
            {
                newVersionRecord.Code,
                newVersionRecord.VersionNumber,
                PreviousApprovalRecordId = latestApproved.Id,
                PreviousCode = latestApproved.Code,
                newVersionRecord.TotalStudentsCount,
                newVersionRecord.EligibleCount,
                newVersionRecord.IneligibleCount,
                newVersionRecord.NeedsDataCount
            },
            reason: command.ReevaluationReason,
            cancellationToken: cancellationToken);

        return newVersionRecord.Id;
    }

    // =========================================================================
    // 4. EXCEL & PDF EXPORT (FR-ELG-007, FR-ELG-008)
    // =========================================================================

    public async Task<ExportedEligibilityReportDto> ExportEligibilityApprovalRecordAsync(
        ExportEligibilityApprovalRecordQuery query,
        CancellationToken cancellationToken = default)
    {
        var record = await GetRecordWithinActorReadScopeAsync(query.ApprovalRecordId, asTracking: false, cancellationToken);
        var now = clock.BusinessNow;
        var exportedBy = currentUser.FullName ?? currentUser.UserName ?? "system";

        var snapshot = query.UseFrozenSnapshotWhenAvailable
            ? await academicDb.ApprovalSnapshots
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.ApprovalRecordId == record.Id, cancellationToken)
            : null;

        EligibilityReportDocumentModel docModel;
        if (snapshot is not null)
        {
            var snapItems = await academicDb.ApprovalSnapshotStudentItems
                .AsNoTracking()
                .Where(i => i.ApprovalSnapshotId == snapshot.Id)
                .OrderBy(i => i.RosterOrderNumber)
                .ThenBy(i => i.StudentCode)
                .ToListAsync(cancellationToken);

            docModel = new EligibilityReportDocumentModel(
                DocumentCode: snapshot.DocumentCode,
                VersionNumber: snapshot.VersionNumber,
                Status: record.Status,
                IsFromFrozenSnapshot: true,
                IntegrityHashSha256: snapshot.IntegrityHashSha256,
                InstitutionName: snapshot.InstitutionName,
                AcademicYearName: snapshot.AcademicYearName,
                SemesterName: snapshot.SemesterName,
                FacultyName: snapshot.FacultyName,
                SubjectCode: snapshot.SubjectCode,
                SubjectName: snapshot.SubjectName,
                CourseOfferingCode: snapshot.CourseOfferingCode,
                ClassCode: snapshot.ClassCode,
                ClassName: snapshot.ClassName,
                ClassType: snapshot.ClassType,
                MaxAllowedAbsenceRatePercent: Math.Round(snapshot.MaxAllowedAbsenceRate * 100m, 2, MidpointRounding.AwayFromZero),
                IncludeExcusedAbsencesInRate: snapshot.IncludeExcusedAbsencesInLimit,
                MinRequiredBp: snapshot.MinRequiredBp,
                TotalStudentsCount: snapshot.TotalStudentsCount,
                EligibleCount: snapshot.EligibleCount,
                IneligibleCount: snapshot.IneligibleCount,
                NeedsDataCount: snapshot.NeedsDataCount,
                PreparedByFullName: snapshot.PreparedByFullName,
                PreparedAt: snapshot.PreparedAt,
                ApprovedByFullName: snapshot.ApprovedByFullName,
                ApprovedAt: snapshot.ApprovedAt,
                ApprovalNotes: snapshot.ApprovalNotes,
                Rows: snapItems.Select(i => new EligibilityReportStudentRowModel(
                    RosterOrderNumber: i.RosterOrderNumber,
                    StudentCode: i.StudentCode,
                    StudentFullName: i.StudentFullName,
                    SnapshotClassCode: i.SnapshotClassCode,
                    StudentStatus: i.StudentStatus,
                    TotalPlannedPeriods: i.TotalPlannedPeriods,
                    AttendedPeriods: i.AttendedPeriods,
                    ExcusedAbsentPeriods: i.ExcusedAbsentPeriods,
                    UnexcusedAbsentPeriods: i.UnexcusedAbsentPeriods,
                    TotalAbsentPeriods: i.TotalAbsentPeriods,
                    EvaluatedAbsentPeriods: i.EvaluatedAbsentPeriods,
                    AttendanceRatePercentage: i.AttendanceRate.HasValue
                        ? Math.Round(i.AttendanceRate.Value * 100m, 2, MidpointRounding.AwayFromZero)
                        : null,
                    ComponentGradeBp: i.ComponentGradeBp,
                    IsComponentGradeConfirmed: i.IsComponentGradeConfirmed,
                    Classification: i.Classification,
                    ReasonSummary: i.ReasonSummary,
                    ReviewerComparisonNote: i.ReviewerComparisonNote,
                    AssessedAt: i.AssessedAt)).ToList());
        }
        else
        {
            var adminCtx = await LoadAdministrativeContextAsync(record.CourseOfferingId, cancellationToken);
            var assessments = await academicDb.ExamEligibilityAssessments
                .AsNoTracking()
                .Where(a => a.ApprovalRecordId == record.Id)
                .OrderBy(a => a.RosterOrderNumber)
                .ThenBy(a => a.SnapshotStudentCode)
                .ToListAsync(cancellationToken);

            docModel = new EligibilityReportDocumentModel(
                DocumentCode: record.Code,
                VersionNumber: record.VersionNumber,
                Status: record.Status,
                IsFromFrozenSnapshot: false,
                IntegrityHashSha256: null,
                InstitutionName: adminCtx.InstitutionName,
                AcademicYearName: adminCtx.AcademicYearName,
                SemesterName: adminCtx.SemesterName,
                FacultyName: adminCtx.FacultyName,
                SubjectCode: adminCtx.SubjectCode,
                SubjectName: adminCtx.SubjectName,
                CourseOfferingCode: adminCtx.CourseOfferingCode,
                ClassCode: adminCtx.ClassCode,
                ClassName: adminCtx.ClassName,
                ClassType: adminCtx.ClassType,
                MaxAllowedAbsenceRatePercent: Math.Round(record.MaxAllowedAbsenceRate * 100m, 2, MidpointRounding.AwayFromZero),
                IncludeExcusedAbsencesInRate: record.IncludeExcusedAbsencesInRate,
                MinRequiredBp: record.MinRequiredBp,
                TotalStudentsCount: record.TotalStudentsCount,
                EligibleCount: record.EligibleCount,
                IneligibleCount: record.IneligibleCount,
                NeedsDataCount: record.NeedsDataCount,
                PreparedByFullName: record.PreparedByFullName,
                PreparedAt: record.PreparedAt,
                ApprovedByFullName: record.ApprovedByFullName,
                ApprovedAt: record.ApprovedAt,
                ApprovalNotes: record.ApprovalNotes,
                Rows: assessments.Select(a => new EligibilityReportStudentRowModel(
                    RosterOrderNumber: a.RosterOrderNumber,
                    StudentCode: a.SnapshotStudentCode,
                    StudentFullName: a.SnapshotStudentFullName,
                    SnapshotClassCode: a.SnapshotClassCode,
                    StudentStatus: a.StudentStatusAtEvaluation,
                    TotalPlannedPeriods: a.TotalPlannedPeriods,
                    AttendedPeriods: a.AttendedPeriods,
                    ExcusedAbsentPeriods: a.ExcusedAbsentPeriods,
                    UnexcusedAbsentPeriods: a.UnexcusedAbsentPeriods,
                    TotalAbsentPeriods: a.TotalAbsentPeriods,
                    EvaluatedAbsentPeriods: a.EvaluatedAbsentPeriods,
                    AttendanceRatePercentage: a.AttendanceRate.HasValue
                        ? Math.Round(a.AttendanceRate.Value * 100m, 2, MidpointRounding.AwayFromZero)
                        : null,
                    ComponentGradeBp: a.ComponentGradeBp,
                    IsComponentGradeConfirmed: a.IsComponentGradeConfirmed,
                    Classification: a.Classification,
                    ReasonSummary: a.ReasonDisplaySummary,
                    ReviewerComparisonNote: a.ReviewerComparisonNote,
                    AssessedAt: a.AssessedAt)).ToList());
        }

        byte[] fileBytes;
        string fileName;
        string contentType;
        var stamp = now.ToString("yyyyMMdd_HHmm");

        if (query.Format == EligibilityExportFormat.ExcelXlsx)
        {
            fileBytes = ExamEligibilityReportExporter.BuildExcelWorkbook(docModel, now, exportedBy);
            fileName = $"{docModel.DocumentCode}_{stamp}.xlsx";
            contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        }
        else
        {
            fileBytes = ExamEligibilityReportExporter.BuildTabularPdf(docModel, now, exportedBy);
            fileName = $"{docModel.DocumentCode}_{stamp}.pdf";
            contentType = "application/pdf";
        }

        await auditService.RecordAsync(
            "ELIGIBILITY_REPORT_EXPORTED",
            "ExamEligibilityApprovalRecord",
            record.Id.ToString(),
            afterState: new
            {
                record.Code,
                record.VersionNumber,
                Format = query.Format.ToString(),
                docModel.IsFromFrozenSnapshot,
                ByteLength = fileBytes.Length
            },
            reason: $"Xuất biên bản xét tư cách dự thi ({query.Format})",
            cancellationToken: cancellationToken);

        return new ExportedEligibilityReportDto(fileName, contentType, fileBytes);
    }

    // =========================================================================
    // 5. CROSS-MODULE SLICE 5 CANDIDATE PROVIDER (FR-ELG-010, FR-EX-015)
    // =========================================================================

    public async Task<ApprovedCourseEligibilityCandidatesDto?> GetLatestApprovedCandidatesForCourseOfferingAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default)
    {
        if (courseOfferingId == Guid.Empty)
        {
            return null;
        }

        var latestApprovedPair = await (
            from rec in academicDb.ExamEligibilityApprovalRecords.AsNoTracking()
            join snap in academicDb.ApprovalSnapshots.AsNoTracking() on rec.Id equals snap.ApprovalRecordId
            where rec.CourseOfferingId == courseOfferingId
                  && rec.Status == EligibilityApprovalStatus.Approved
            orderby rec.VersionNumber descending
            select new { Record = rec, Snapshot = snap })
            .FirstOrDefaultAsync(cancellationToken);

        if (latestApprovedPair is null)
        {
            return null;
        }

        var snapshot = latestApprovedPair.Snapshot;
        Guard.Ensure(
            snapshot.VerifyIntegrity(),
            "APPROVAL_SNAPSHOT_INTEGRITY_FAILED",
            $"Mã kiểm chứng toàn vẹn SHA-256 của bản chốt tư cách dự thi '{snapshot.DocumentCode}' không khớp.");

        var eligibleItems = await academicDb.ApprovalSnapshotStudentItems
            .AsNoTracking()
            .Where(i => i.ApprovalSnapshotId == snapshot.Id
                        && i.Classification == EligibilityClassification.Eligible)
            .OrderBy(i => i.RosterOrderNumber)
            .ThenBy(i => i.StudentCode)
            .ToListAsync(cancellationToken);

        return new ApprovedCourseEligibilityCandidatesDto(
            ApprovalSnapshotId: snapshot.Id,
            ApprovalRecordId: snapshot.ApprovalRecordId,
            CourseOfferingId: snapshot.CourseOfferingId,
            CourseOfferingCode: snapshot.CourseOfferingCode,
            ClassId: snapshot.ClassId,
            ClassCode: snapshot.ClassCode,
            VersionNumber: snapshot.VersionNumber,
            DocumentCode: snapshot.DocumentCode,
            ApprovedAt: snapshot.ApprovedAt,
            ApprovedByFullName: snapshot.ApprovedByFullName,
            HomeroomAssignmentId: snapshot.HomeroomAssignmentId,
            IntegrityHashSha256: snapshot.IntegrityHashSha256,
            EligibleCandidates: eligibleItems.Select(i => new ApprovedExamCandidateItemDto(
                StudentId: i.StudentId,
                RosterOrderNumber: i.RosterOrderNumber,
                StudentCode: i.StudentCode,
                StudentFullName: i.StudentFullName,
                SnapshotClassId: i.SnapshotClassId,
                SnapshotClassCode: i.SnapshotClassCode,
                ComponentGradeBp: i.ComponentGradeBp ?? GradeCalculator.PassThreshold,
                TotalPlannedPeriods: i.TotalPlannedPeriods,
                TotalAbsentPeriods: i.TotalAbsentPeriods,
                AttendanceRate: i.AttendanceRate ?? 0m,
                AssessedAt: i.AssessedAt)).ToList());
    }

    // =========================================================================
    // 6. PRIVATE EVALUATION, DATA SCOPE & HOMEROOM VERIFICATION HELPERS
    // =========================================================================

    private async Task<List<ExamEligibilityAssessment>> BuildFreshAssessmentsForRecordAsync(
        Guid approvalRecordId,
        Guid courseOfferingId,
        ExamEligibilityPolicyOptions policy,
        DateTimeOffset assessedAt,
        IReadOnlyDictionary<Guid, string?>? preservedNotesByStudent,
        CancellationToken cancellationToken)
    {
        var activeRoster = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => s.CourseOfferingId == courseOfferingId && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(s => s.RosterOrderNumber)
            .ThenBy(s => s.SnapshotStudentCode)
            .ToListAsync(cancellationToken);

        Guard.Ensure(
            activeRoster.Count > 0,
            "ELIGIBILITY_EMPTY_ROSTER",
            "Lớp học phần chưa có học viên đang theo học trong danh sách để xét tư cách dự thi.");

        var studentIds = activeRoster.Select(s => s.StudentId).Distinct().ToList();
        var studentStatusMap = await personnelDb.Students
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(st => studentIds.Contains(st.Id))
            .ToDictionaryAsync(st => st.Id, st => st.IsDeleted ? StudentStatus.DroppedOut : st.Status, cancellationToken);

        // Load TeachingSchedule + ScheduledLessons strictly for THIS CourseOfferingId (DEC-ADR-017)
        var schedule = await academicDb.TeachingSchedules
            .AsNoTracking()
            .FirstOrDefaultAsync(ts => ts.CourseOfferingId == courseOfferingId, cancellationToken);

        var scheduledLessons = await academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(sl => sl.CourseOfferingId == courseOfferingId)
            .ToListAsync(cancellationToken);

        int totalPlannedPeriods = AttendanceEligibilityEvaluator.ResolvePlannedPeriodsFromSchedule(schedule, scheduledLessons);

        // Load ActualLessons + ElectronicClassJournals + AttendanceRecords strictly for THIS CourseOfferingId
        var actualJournalPairs = await (
            from j in academicDb.ElectronicClassJournals.AsNoTracking()
            join al in academicDb.ActualLessons.AsNoTracking() on j.ActualLessonId equals al.Id
            where j.CourseOfferingId == courseOfferingId && al.CourseOfferingId == courseOfferingId
            select new
            {
                JournalId = j.Id,
                ActualLessonId = al.Id,
                al.ScheduledLessonId,
                al.ActualPeriodCount,
                IsConfirmed = j.Status == ClassJournalStatus.LecturerConfirmed || j.Status == ClassJournalStatus.ClassManagerVerified
            })
            .ToListAsync(cancellationToken);

        var businessToday = DateOnly.FromDateTime(assessedAt.DateTime);
        var coveredScheduledIds = actualJournalPairs
            .Where(p => p.ScheduledLessonId.HasValue)
            .Select(p => p.ScheduledLessonId!.Value)
            .ToHashSet();

        int missingPastScheduleJournals = scheduledLessons.Count(sl =>
            sl.Status == ScheduledLessonStatus.Scheduled
            && sl.LessonDate < businessToday
            && !coveredScheduledIds.Contains(sl.Id));

        var journalIds = actualJournalPairs.Select(p => p.JournalId).ToList();
        var attendanceRows = journalIds.Count == 0
            ? []
            : await academicDb.AttendanceRecords
                .AsNoTracking()
                .Where(ar => ar.CourseOfferingId == courseOfferingId && journalIds.Contains(ar.ElectronicClassJournalId))
                .ToListAsync(cancellationToken);

        var pairByJournalId = actualJournalPairs.ToDictionary(p => p.JournalId);
        var recordsByStudent = attendanceRows.ToLookup(ar => ar.StudentId);

        int unconfirmedJournalsTotal = actualJournalPairs.Count(p => !p.IsConfirmed);

        var bpMap = await componentGradeProvider.GetComponentGradesForCourseOfferingAsync(courseOfferingId, cancellationToken);

        var assessments = new List<ExamEligibilityAssessment>(activeRoster.Count);
        foreach (var rosterItem in activeRoster)
        {
            var currentStatus = studentStatusMap.GetValueOrDefault(rosterItem.StudentId, StudentStatus.DroppedOut);

            var sessionEntries = new List<TeachingSessionStudentAttendanceEntry>();
            var studentRecords = recordsByStudent[rosterItem.StudentId].ToList();
            var studentRecordedJournalIds = new HashSet<Guid>();

            foreach (var ar in studentRecords)
            {
                if (!pairByJournalId.TryGetValue(ar.ElectronicClassJournalId, out var pair))
                {
                    continue;
                }

                studentRecordedJournalIds.Add(pair.JournalId);
                sessionEntries.Add(new TeachingSessionStudentAttendanceEntry(
                    SessionId: pair.ActualLessonId,
                    CourseOfferingId: ar.CourseOfferingId,
                    StudentId: ar.StudentId,
                    SessionActualPeriods: pair.ActualPeriodCount,
                    AttendedPeriods: ar.AttendedPeriods,
                    ExcusedAbsentPeriods: ar.ExcusedAbsentPeriods,
                    UnexcusedAbsentPeriods: ar.UnexcusedAbsentPeriods,
                    IsSessionConfirmed: pair.IsConfirmed));
            }

            // If there is a Draft/Reopened journal on the CourseOffering created before a late roster addition, still surface unconfirmed journal count!
            var attendanceSnapshot = AttendanceEligibilityEvaluator.EvaluateFromSessions(
                courseOfferingId: courseOfferingId,
                studentId: rosterItem.StudentId,
                totalPlannedPeriods: totalPlannedPeriods,
                sessionEntries: sessionEntries,
                assessedAt: assessedAt,
                policyOptions: policy.EffectiveAttendancePolicy);

            if (unconfirmedJournalsTotal > attendanceSnapshot.UnconfirmedSessionsCount)
            {
                attendanceSnapshot = attendanceSnapshot with { UnconfirmedSessionsCount = unconfirmedJournalsTotal };
            }

            bpMap.TryGetValue(rosterItem.StudentId, out var bpInfo);

            var evalInput = new StudentEligibilityEvaluationInput(
                CourseOfferingId: courseOfferingId,
                StudentId: rosterItem.StudentId,
                RosterOrderNumber: rosterItem.RosterOrderNumber,
                SnapshotStudentCode: rosterItem.SnapshotStudentCode,
                SnapshotStudentFullName: rosterItem.SnapshotStudentFullName,
                SnapshotClassId: rosterItem.SnapshotClassId,
                SnapshotClassCode: rosterItem.SnapshotClassCode,
                CurrentStudentStatus: currentStatus,
                AttendanceSnapshot: attendanceSnapshot,
                MissingPastScheduleJournalCount: missingPastScheduleJournals,
                ComponentGradeBp: bpInfo?.RoundedBp,
                IsComponentGradeConfirmed: bpInfo?.IsFacultyConfirmed == true);

            var evalResult = ExamEligibilityEvaluator.EvaluateStudent(evalInput, policy);
            string? preservedNote = null;
            preservedNotesByStudent?.TryGetValue(rosterItem.StudentId, out preservedNote);

            assessments.Add(ExamEligibilityAssessment.CreateFromEvaluation(
                approvalRecordId,
                evalInput,
                evalResult,
                preservedNote));
        }

        return assessments;
    }

    private async Task<HashSet<Guid>> ResolveScopedCourseOfferingIdsAsync(
        Guid? academicYearIdFilter,
        Guid? semesterIdFilter,
        Guid? facultyIdFilter,
        Guid? classIdFilter,
        ClassType? classTypeFilter,
        Guid? courseOfferingIdFilter,
        CancellationToken cancellationToken)
    {
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);

        var canSeeAll = scope.HasInstitutionWideAcademicManage
                        || scope.HasInstitutionWideAcademicRead
                        || scope.HasInstitutionWideStudentManage;

        HashSet<Guid>? allowedFacultyIds = null;
        HashSet<Guid>? allowedClassIds = null;

        if (!canSeeAll)
        {
            var myHomeroomIds = await ResolveCurrentUserVerifiedHomeroomClassIdsAsync(clock.BusinessNow, cancellationToken);
            foreach (var cid in scope.HomeroomClassIds)
            {
                myHomeroomIds.Add(cid);
            }

            if (scope.FacultyIds.Count == 0 && myHomeroomIds.Count == 0)
            {
                throw new ForbiddenAccessException("Tài khoản của bạn không có phạm vi đơn vị để xem biên bản xét tư cách dự thi.");
            }

            allowedFacultyIds = scope.FacultyIds.ToHashSet();
            allowedClassIds = myHomeroomIds;
        }

        HashSet<Guid>? classTypeFilteredIds = null;
        if (classTypeFilter.HasValue)
        {
            var clsIds = await personnelDb.Classes
                .AsNoTracking()
                .Where(c => c.Type == classTypeFilter.Value)
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);
            classTypeFilteredIds = clsIds.ToHashSet();
        }

        var query =
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            join sem in academicDb.Semesters.AsNoTracking() on co.SemesterId equals sem.Id
            select new
            {
                OfferingId = co.Id,
                co.ClassId,
                co.SemesterId,
                sem.AcademicYearId,
                sub.FacultyId
            };

        if (courseOfferingIdFilter.HasValue)
        {
            query = query.Where(x => x.OfferingId == courseOfferingIdFilter.Value);
        }

        if (academicYearIdFilter.HasValue)
        {
            query = query.Where(x => x.AcademicYearId == academicYearIdFilter.Value);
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
            if (classTypeFilteredIds is not null && !classTypeFilteredIds.Contains(r.ClassId))
            {
                continue;
            }

            if (!canSeeAll)
            {
                bool inFaculty = allowedFacultyIds is not null && allowedFacultyIds.Contains(r.FacultyId);
                bool inClass = allowedClassIds is not null && allowedClassIds.Contains(r.ClassId);
                if (!inFaculty && !inClass)
                {
                    continue;
                }
            }

            matched.Add(r.OfferingId);
        }

        return matched;
    }

    private async Task<ExamEligibilityApprovalRecord> GetRecordWithinActorReadScopeAsync(
        Guid approvalRecordId,
        bool asTracking,
        CancellationToken cancellationToken)
    {
        var query = asTracking
            ? academicDb.ExamEligibilityApprovalRecords.AsQueryable()
            : academicDb.ExamEligibilityApprovalRecords.AsNoTracking();

        var record = await query.FirstOrDefaultAsync(r => r.Id == approvalRecordId, cancellationToken)
                     ?? throw new NotFoundAppException("Không tìm thấy biên bản xét tư cách dự thi được yêu cầu.");

        var scopedIds = await ResolveScopedCourseOfferingIdsAsync(
            null,
            null,
            null,
            null,
            null,
            record.CourseOfferingId,
            cancellationToken);

        if (!scopedIds.Contains(record.CourseOfferingId))
        {
            throw new ForbiddenAccessException("Biên bản xét tư cách dự thi này nằm ngoài phạm vi đơn vị bạn phụ trách.");
        }

        return record;
    }

    private async Task<CourseOffering> GetOfferingForManageAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken)
    {
        var actorId = RequireActorUserId();
        var offering = await academicDb.CourseOfferings
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == courseOfferingId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy Lớp học phần.");

        Guard.Ensure(
            offering.Status != CourseOfferingStatus.Draft && offering.Status != CourseOfferingStatus.Closed,
            "ELIGIBILITY_OFFERING_INVALID_STATE",
            $"Không thể lập hoặc cập nhật biên bản xét tư cách dự thi cho học phần đang ở trạng thái '{offering.Status.ToVietnamese()}'.");

        if (!currentUser.HasPermission(PermissionCatalog.Eligibility.Manage))
        {
            throw new ForbiddenAccessException("Tài khoản của bạn không có quyền lập hoặc cập nhật biên bản xét tư cách dự thi.");
        }

        _ = await EnforceActiveHomeroomAuthorityForClassAsync(
            offering.ClassId,
            actorId,
            clock.BusinessNow,
            cancellationToken,
            requireApprovePermission: false);

        return offering;
    }

    private sealed record VerifiedHomeroomContext(
        Guid AssignmentId,
        Guid StaffId,
        string StaffCode,
        string StaffFullName);

    private async Task<VerifiedHomeroomContext> EnforceActiveHomeroomAuthorityForClassAsync(
        Guid targetClassId,
        Guid actorUserId,
        DateTimeOffset now,
        CancellationToken cancellationToken,
        bool requireApprovePermission = true)
    {
        if (requireApprovePermission && !currentUser.HasPermission(PermissionCatalog.Eligibility.Approve))
        {
            throw new ForbiddenAccessException("Tài khoản của bạn không có quyền phê duyệt biên bản xét tư cách dự thi.");
        }

        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        if (!scope.HomeroomClassIds.Contains(targetClassId))
        {
            throw new ForbiddenAccessException(
                "Bạn không được phân quyền phạm vi lớp của học phần này nên không thể lập hoặc phê duyệt biên bản tư cách dự thi (FR-ELG-006).");
        }

        var assignmentRow = await (
            from h in personnelDb.HomeroomAssignments.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on h.StaffId equals s.Id
            where h.ClassId == targetClassId
                  && s.UserId == actorUserId
                  && s.IsActive
                  && h.StartAt <= now
                  && h.EndAt == null
            select new VerifiedHomeroomContext(h.Id, s.Id, s.StaffCode, s.FullName))
            .FirstOrDefaultAsync(cancellationToken);

        if (assignmentRow is null)
        {
            throw new ForbiddenAccessException(
                "Không tìm thấy phân công Chủ nhiệm lớp đang còn hiệu lực cho tài khoản của bạn trên lớp của học phần này (FR-ELG-006).");
        }

        return assignmentRow;
    }

    private async Task<HashSet<Guid>> ResolveCurrentUserVerifiedHomeroomClassIdsAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!currentUser.UserId.HasValue)
        {
            return [];
        }

        var uid = currentUser.UserId.Value;
        var scope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);

        var assignedClassIds = await (
            from h in personnelDb.HomeroomAssignments.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on h.StaffId equals s.Id
            where s.UserId == uid && s.IsActive && h.StartAt <= now && h.EndAt == null
            select h.ClassId)
            .ToListAsync(cancellationToken);

        return assignedClassIds
            .Where(scope.HomeroomClassIds.Contains)
            .ToHashSet();
    }

    private async Task<VerifiedHomeroomContext?> GetActiveHomeroomForClassAsync(
        Guid classId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        return await (
            from h in personnelDb.HomeroomAssignments.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on h.StaffId equals s.Id
            where h.ClassId == classId && s.IsActive && h.StartAt <= now && h.EndAt == null
            select new VerifiedHomeroomContext(h.Id, s.Id, s.StaffCode, s.FullName))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<EligibilityApprovalListItemDto>> BuildListItemDtosAsync(
        IReadOnlyList<ExamEligibilityApprovalRecord> records,
        CancellationToken cancellationToken)
    {
        if (records.Count == 0)
        {
            return [];
        }

        var offeringIds = records.Select(r => r.CourseOfferingId).Distinct().ToList();
        var recordIds = records.Select(r => r.Id).ToList();
        var classIds = records.Select(r => r.ClassId).Distinct().ToList();
        var facultyIds = records.Select(r => r.FacultyId).Distinct().ToList();

        var offeringsMap = await (
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            join sem in academicDb.Semesters.AsNoTracking() on co.SemesterId equals sem.Id
            where offeringIds.Contains(co.Id)
            select new { co.Id, co.Code, SubjectCode = sub.Code, SubjectName = sub.Name, SemesterCode = sem.Code, SemesterName = sem.Name })
            .ToDictionaryAsync(x => x.Id, cancellationToken);

        var classesMap = await personnelDb.Classes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(c => classIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var facultiesMap = await personnelDb.Faculties
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(f => facultyIds.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        var maxVersionsMap = await academicDb.ExamEligibilityApprovalRecords
            .AsNoTracking()
            .Where(r => offeringIds.Contains(r.CourseOfferingId))
            .GroupBy(r => r.CourseOfferingId)
            .Select(g => new { CourseOfferingId = g.Key, MaxVersion = g.Max(x => x.VersionNumber) })
            .ToDictionaryAsync(x => x.CourseOfferingId, x => x.MaxVersion, cancellationToken);

        var snapshotRecordIds = (await academicDb.ApprovalSnapshots
                .AsNoTracking()
                .Where(s => recordIds.Contains(s.ApprovalRecordId))
                .Select(s => s.ApprovalRecordId)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var now = clock.BusinessNow;
        var activeHomerooms = await (
            from h in personnelDb.HomeroomAssignments.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on h.StaffId equals s.Id
            where classIds.Contains(h.ClassId) && s.IsActive && h.StartAt <= now && h.EndAt == null
            select new { h.ClassId, s.FullName })
            .ToDictionaryAsync(x => x.ClassId, x => x.FullName, cancellationToken);

        var myVerifiedHomeroomClassIds = currentUser.HasPermission(PermissionCatalog.Eligibility.Approve)
            ? await ResolveCurrentUserVerifiedHomeroomClassIdsAsync(now, cancellationToken)
            : [];

        return records.Select(r =>
        {
            offeringsMap.TryGetValue(r.CourseOfferingId, out var off);
            classesMap.TryGetValue(r.ClassId, out var cls);
            facultiesMap.TryGetValue(r.FacultyId, out var fac);
            activeHomerooms.TryGetValue(r.ClassId, out var hrName);
            var maxVer = maxVersionsMap.GetValueOrDefault(r.CourseOfferingId, r.VersionNumber);

            return new EligibilityApprovalListItemDto(
                Id: r.Id,
                Code: r.Code,
                CourseOfferingId: r.CourseOfferingId,
                CourseOfferingCode: off?.Code ?? "—",
                SubjectCode: off?.SubjectCode ?? "—",
                SubjectName: off?.SubjectName ?? "—",
                SemesterId: r.SemesterId,
                SemesterCode: off?.SemesterCode ?? "—",
                SemesterName: off?.SemesterName ?? "—",
                FacultyId: r.FacultyId,
                FacultyCode: fac?.Code ?? "—",
                FacultyName: fac?.Name ?? "—",
                ClassId: r.ClassId,
                ClassCode: cls?.Code ?? "—",
                ClassName: cls?.Name ?? "—",
                ClassType: cls?.Type ?? ClassType.Platoon,
                VersionNumber: r.VersionNumber,
                IsLatestVersionForOffering: r.VersionNumber == maxVer,
                Status: r.Status,
                TotalStudentsCount: r.TotalStudentsCount,
                EligibleCount: r.EligibleCount,
                IneligibleCount: r.IneligibleCount,
                NeedsDataCount: r.NeedsDataCount,
                PreparedByFullName: r.PreparedByFullName,
                PreparedAt: r.PreparedAt,
                LastEvaluatedAt: r.LastEvaluatedAt,
                ActiveHomeroomTeacherName: hrName,
                ApprovedByFullName: r.ApprovedByFullName,
                ApprovedAt: r.ApprovedAt,
                ReturnReason: r.ReturnReason,
                CanCurrentUserApproveOrReturn: !r.IsImmutableApprovedOrSuperseded
                                              && myVerifiedHomeroomClassIds.Contains(r.ClassId),
                HasFrozenSnapshot: snapshotRecordIds.Contains(r.Id));
        }).ToList();
    }

    private async Task<ApprovalSnapshotAdministrativeContext> LoadAdministrativeContextAsync(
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
            ?? throw new NotFoundAppException("Không tìm thấy thông tin hành chính của Lớp học phần.");

        var faculty = await personnelDb.Faculties
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.Id == row.FacultyId, cancellationToken);

        var schoolClass = await personnelDb.Classes
            .AsNoTracking()
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.Id == row.ClassId, cancellationToken);

        return new ApprovalSnapshotAdministrativeContext(
            InstitutionName: DefaultInstitutionName,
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
            ClassType: schoolClass?.Type ?? ClassType.Platoon);
    }

    private async Task<ExamEligibilityPolicyOptions> LoadEligibilityPolicyAsync(CancellationToken cancellationToken)
    {
        decimal maxAbsenceRate = AttendanceEligibilityEvaluator.DefaultMaxAllowedAbsenceRate;
        bool includeExcused = true;
        decimal minBp = GradeCalculator.PassThreshold;
        var additionalConditions = new List<AdditionalEligibilityConditionRule>();

        try
        {
            var configs = await auditDb.BusinessConfigurations
                .AsNoTracking()
                .Where(c => c.Key == AttendanceEligibilityEvaluator.BusinessConfigurationKey
                            || c.Key == ExamEligibilityPolicyOptions.BusinessConfigurationKey)
                .ToListAsync(cancellationToken);

            var attCfg = configs.FirstOrDefault(c =>
                string.Equals(c.Key, AttendanceEligibilityEvaluator.BusinessConfigurationKey, StringComparison.OrdinalIgnoreCase));
            if (attCfg is not null)
            {
                using var doc = JsonDocument.Parse(attCfg.ValueJson);
                if (doc.RootElement.TryGetProperty("maxAllowedAbsenceRate", out var rateProp)
                    && rateProp.TryGetDecimal(out var parsedRate)
                    && parsedRate is >= 0m and <= 1m)
                {
                    maxAbsenceRate = parsedRate;
                }

                if (doc.RootElement.TryGetProperty("includeExcusedAbsences", out var incProp)
                    && (incProp.ValueKind == JsonValueKind.True || incProp.ValueKind == JsonValueKind.False))
                {
                    includeExcused = incProp.GetBoolean();
                }
            }

            var elgCfg = configs.FirstOrDefault(c =>
                string.Equals(c.Key, ExamEligibilityPolicyOptions.BusinessConfigurationKey, StringComparison.OrdinalIgnoreCase));
            if (elgCfg is not null)
            {
                using var doc = JsonDocument.Parse(elgCfg.ValueJson);
                if (doc.RootElement.TryGetProperty("minComponentScoreBp", out var bpProp)
                    && bpProp.TryGetDecimal(out var parsedBp)
                    && parsedBp is >= 0m and <= 10m)
                {
                    minBp = parsedBp;
                }

                if (doc.RootElement.TryGetProperty("additionalConditions", out var arrProp)
                    && arrProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in arrProp.EnumerateArray())
                    {
                        var code = el.TryGetProperty("code", out var cp) ? cp.GetString() : null;
                        var name = el.TryGetProperty("displayName", out var np) ? np.GetString() : null;
                        var active = !el.TryGetProperty("isActive", out var ap) || ap.GetBoolean();
                        if (!string.IsNullOrWhiteSpace(code) && !string.IsNullOrWhiteSpace(name))
                        {
                            additionalConditions.Add(new AdditionalEligibilityConditionRule(code!, name!, active));
                        }
                    }
                }
            }
        }
        catch
        {
            // Fallback to confirmed SRS baseline (MaxAbsenceRate = 20%, IncludeExcused = true, MinRequiredBp = 5.0)
        }

        return new ExamEligibilityPolicyOptions(
            MinRequiredBp: minBp,
            AttendancePolicy: new AttendanceEligibilityPolicyOptions(maxAbsenceRate, includeExcused),
            RequireNoDraftOrReopenedJournals: true,
            RequireAllPastScheduledLessonsHaveJournals: true,
            AdditionalConditions: additionalConditions);
    }

    private static string BuildCanonicalFrozenDocumentJson(
        ExamEligibilityApprovalRecord record,
        ApprovalSnapshotAdministrativeContext adminCtx,
        IReadOnlyList<ExamEligibilityAssessment> assessments,
        VerifiedHomeroomContext homeroom,
        string additionalRulesJson)
    {
        var payload = new
        {
            DocumentCode = record.Code,
            ApprovalRecordId = record.Id,
            record.CourseOfferingId,
            record.VersionNumber,
            record.PreviousApprovalRecordId,
            record.ReevaluationReason,
            Header = adminCtx,
            Rules = new
            {
                record.MaxAllowedAbsenceRate,
                record.IncludeExcusedAbsencesInRate,
                record.MinRequiredBp,
                AdditionalRulesJson = additionalRulesJson
            },
            Counts = new
            {
                record.TotalStudentsCount,
                record.EligibleCount,
                record.IneligibleCount,
                record.NeedsDataCount
            },
            Signatures = new
            {
                record.PreparedByUserId,
                record.PreparedByFullName,
                record.PreparedAt,
                record.ApprovedByUserId,
                ApprovedByStaffId = homeroom.StaffId,
                ApprovedByStaffCode = homeroom.StaffCode,
                ApprovedByFullName = homeroom.StaffFullName,
                HomeroomAssignmentId = homeroom.AssignmentId,
                record.ApprovedAt,
                record.ApprovalNotes
            },
            Students = assessments.Select(a => new
            {
                a.RosterOrderNumber,
                a.StudentId,
                StudentCode = a.SnapshotStudentCode,
                StudentFullName = a.SnapshotStudentFullName,
                a.SnapshotClassCode,
                Classification = a.Classification.ToString(),
                StudentStatus = a.StudentStatusAtEvaluation.ToString(),
                a.TotalPlannedPeriods,
                a.ConfirmedJournalSessionsCount,
                a.AttendedPeriods,
                a.ExcusedAbsentPeriods,
                a.UnexcusedAbsentPeriods,
                a.TotalAbsentPeriods,
                a.EvaluatedAbsentPeriods,
                a.AttendanceRate,
                AttendanceEligibilityResult = a.AttendanceEligibilityResult.ToString(),
                a.IsAttendanceEligible,
                a.ComponentGradeBp,
                a.IsComponentGradeConfirmed,
                a.IsBpEligible,
                a.AssessedAt,
                a.ReasonCodesJson,
                a.ReasonDisplaySummary,
                a.ReviewerComparisonNote
            }).ToList()
        };

        return JsonSerializer.Serialize(payload);
    }

    private static ApprovalSnapshotSummaryDto MapSnapshotSummary(ApprovalSnapshot snapshot) =>
        new(
            SnapshotId: snapshot.Id,
            ApprovalRecordId: snapshot.ApprovalRecordId,
            VersionNumber: snapshot.VersionNumber,
            DocumentCode: snapshot.DocumentCode,
            ApprovedAt: snapshot.ApprovedAt,
            ApprovedByFullName: snapshot.ApprovedByFullName,
            HomeroomAssignmentId: snapshot.HomeroomAssignmentId,
            TotalStudentsCount: snapshot.TotalStudentsCount,
            EligibleCount: snapshot.EligibleCount,
            IneligibleCount: snapshot.IneligibleCount,
            MaxAllowedAbsenceRatePercent: Math.Round(snapshot.MaxAllowedAbsenceRate * 100m, 2, MidpointRounding.AwayFromZero),
            IncludeExcusedAbsencesInLimit: snapshot.IncludeExcusedAbsencesInLimit,
            MinRequiredBp: snapshot.MinRequiredBp,
            IntegrityHashSha256: snapshot.IntegrityHashSha256,
            IsIntegrityVerified: snapshot.VerifyIntegrity());

    private static EligibilityAssessmentItemDto MapAssessmentDto(ExamEligibilityAssessment a)
    {
        IReadOnlyList<string> codes = [];
        try
        {
            codes = JsonSerializer.Deserialize<List<string>>(a.ReasonCodesJson) ?? [];
        }
        catch
        {
            codes = [];
        }

        return new EligibilityAssessmentItemDto(
            Id: a.Id,
            ApprovalRecordId: a.ApprovalRecordId,
            CourseOfferingId: a.CourseOfferingId,
            StudentId: a.StudentId,
            RosterOrderNumber: a.RosterOrderNumber,
            StudentCode: a.SnapshotStudentCode,
            StudentFullName: a.SnapshotStudentFullName,
            SnapshotClassId: a.SnapshotClassId,
            SnapshotClassCode: a.SnapshotClassCode,
            Classification: a.Classification,
            StudentStatusAtEvaluation: a.StudentStatusAtEvaluation,
            IsStudentStatusValid: a.IsStudentStatusValid,
            ConfirmedJournalSessionsCount: a.ConfirmedJournalSessionsCount,
            UnconfirmedJournalSessionsCount: a.UnconfirmedJournalSessionsCount,
            MissingScheduleJournalCount: a.MissingScheduleJournalCount,
            TotalPlannedPeriods: a.TotalPlannedPeriods,
            AttendedPeriods: a.AttendedPeriods,
            ExcusedAbsentPeriods: a.ExcusedAbsentPeriods,
            UnexcusedAbsentPeriods: a.UnexcusedAbsentPeriods,
            TotalAbsentPeriods: a.TotalAbsentPeriods,
            EvaluatedAbsentPeriods: a.EvaluatedAbsentPeriods,
            AttendanceRate: a.AttendanceRate,
            AttendanceRatePercentage: a.AttendanceRate.HasValue
                ? Math.Round(a.AttendanceRate.Value * 100m, 2, MidpointRounding.AwayFromZero)
                : null,
            AttendanceEligibilityResult: a.AttendanceEligibilityResult,
            IsAttendanceEligible: a.IsAttendanceEligible,
            ComponentGradeBp: a.ComponentGradeBp,
            IsComponentGradeConfirmed: a.IsComponentGradeConfirmed,
            IsBpEligible: a.IsBpEligible,
            ReasonCodes: codes,
            ReasonDisplaySummary: a.ReasonDisplaySummary,
            ReviewerComparisonNote: a.ReviewerComparisonNote,
            AssessedAt: a.AssessedAt);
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
