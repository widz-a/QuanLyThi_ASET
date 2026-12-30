using FluentAssertions;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class ClassJournalDomainRulesTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 24, 9, 0, 0, TimeSpan.FromHours(7));

    [Fact]
    public void ActualLesson_Should_Separate_Planned_Schedule_From_Actual_Execution_And_Support_AdHoc_Without_Fake_Schedule()
    {
        var offeringId = Guid.NewGuid();
        var otherOfferingId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var lecMainId = Guid.NewGuid();
        var scheduleId = Guid.NewGuid();

        var plannedSlot = ScheduledLesson.Create(
            scheduleId,
            offeringId,
            classId,
            new DateOnly(2026, 12, 20),
            startPeriod: 1,
            endPeriod: 4,
            ScheduledLessonKind.Regular,
            ScheduledLessonStatus.Scheduled,
            lecMainId,
            "P.201",
            "Bài 1: Bảo mật ứng dụng Web",
            isAuthorizedAssignmentOverride: false,
            assignmentOverrideReason: null,
            referenceScheduledLessonId: null,
            changeOrMakeUpReason: null,
            now: FixedNow,
            actor: "qldt");

        // 1. Linked to ScheduledSlot from a DIFFERENT CourseOffering must fail
        var wrongOfferingAct = () => ActualLesson.Create(
            otherOfferingId,
            classId,
            plannedSlot,
            ActualLessonOriginType.ScheduledSlot,
            new DateOnly(2026, 12, 20),
            1,
            4,
            lecMainId,
            false,
            null,
            null,
            "P.201",
            null,
            ClassJournalPeriodVariancePolicy.Default,
            FixedNow,
            "gv01");

        wrongOfferingAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ACTUAL_LESSON_SCHEDULE_OFFERING_MISMATCH");

        // 2. Ad-hoc lesson (ScheduledLesson == null) without reason must fail (FR-TT-010)
        var missingAdHocReasonAct = () => ActualLesson.Create(
            offeringId,
            classId,
            linkedScheduledLesson: null,
            ActualLessonOriginType.UnscheduledMakeUp,
            new DateOnly(2026, 12, 21),
            1,
            4,
            lecMainId,
            false,
            null,
            substituteOrAdHocReason: "   ",
            "P.203",
            null,
            ClassJournalPeriodVariancePolicy.Default,
            FixedNow,
            "gv01");

        missingAdHocReasonAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ACTUAL_LESSON_ADHOC_REASON_REQUIRED");

        // 3. Valid ad-hoc lesson records ScheduledLessonId == null without touching ScheduledLesson
        var adHocActual = ActualLesson.Create(
            offeringId,
            classId,
            linkedScheduledLesson: null,
            ActualLessonOriginType.AuthorizedAdHoc,
            new DateOnly(2026, 12, 21),
            1,
            4,
            lecMainId,
            false,
            null,
            substituteOrAdHocReason: "Buổi phụ đạo thực hành lab theo kế hoạch Khoa phê duyệt",
            "P.203",
            null,
            ClassJournalPeriodVariancePolicy.Default,
            FixedNow,
            "gv01");

        adHocActual.ScheduledLessonId.Should().BeNull();
        adHocActual.OriginType.Should().Be(ActualLessonOriginType.AuthorizedAdHoc);
        adHocActual.ActualPeriodCount.Should().Be(4);
        adHocActual.HasScheduleDiscrepancy.Should().BeFalse();

        // 4. Cancelled ScheduledLesson cannot be used for ActualLesson creation
        plannedSlot.CancelLesson(FixedNow, "qldt", "Nghỉ lễ");
        var cancelledSlotAct = () => ActualLesson.Create(
            offeringId,
            classId,
            plannedSlot,
            ActualLessonOriginType.ScheduledSlot,
            new DateOnly(2026, 12, 20),
            1,
            4,
            lecMainId,
            false,
            null,
            null,
            "P.201",
            null,
            ClassJournalPeriodVariancePolicy.Default,
            FixedNow,
            "gv01");

        cancelledSlotAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ACTUAL_LESSON_SCHEDULE_INACTIVE");
    }

    [Fact]
    public void ActualLesson_Should_Detect_All_Five_Schedule_Discrepancy_Dimensions_And_Enforce_Period_Variance_Explanation()
    {
        var offeringId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var lecMainId = Guid.NewGuid();
        var lecSubId = Guid.NewGuid();

        var planned = ScheduledLesson.Create(
            Guid.NewGuid(),
            offeringId,
            classId,
            new DateOnly(2026, 12, 20),
            startPeriod: 1,
            endPeriod: 4,
            ScheduledLessonKind.Regular,
            ScheduledLessonStatus.Scheduled,
            lecMainId,
            "P.201",
            "Bài 2",
            false,
            null,
            null,
            null,
            FixedNow,
            "qldt");

        // Exact match (even with whitespace/case difference on room " p. 201 ") -> HasScheduleDiscrepancy == false
        var exactActual = ActualLesson.Create(
            offeringId,
            classId,
            planned,
            ActualLessonOriginType.ScheduledSlot,
            new DateOnly(2026, 12, 20),
            1,
            4,
            lecMainId,
            false,
            null,
            null,
            "  p. 201 ",
            null,
            ClassJournalPeriodVariancePolicy.Default,
            FixedNow,
            "gv01");

        exactActual.HasScheduleDiscrepancy.Should().BeFalse();
        exactActual.ExceedsPeriodThreshold.Should().BeFalse();

        // Exceeding planned periods (5 > 4) without PeriodVarianceExplanation must fail (FR-LOG-010)
        var missingVarianceExplanationAct = () => ActualLesson.Create(
            offeringId,
            classId,
            planned,
            ActualLessonOriginType.ScheduledSlot,
            new DateOnly(2026, 12, 21),
            2,
            6,
            lecSubId,
            isSubstituteTeaching: true,
            replacedLecturerId: lecMainId,
            substituteOrAdHocReason: "GV chính đi công tác Học viện",
            actualRoomOrLocationName: "P.305",
            periodVarianceExplanation: null,
            variancePolicy: ClassJournalPeriodVariancePolicy.Default,
            now: FixedNow,
            actor: "gv02");

        missingVarianceExplanationAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "JOURNAL_PERIOD_VARIANCE_EXPLANATION_REQUIRED");

        // With valid PeriodVarianceExplanation -> succeeds and flags both HasScheduleDiscrepancy and ExceedsPeriodThreshold
        var discrepantActual = ActualLesson.Create(
            offeringId,
            classId,
            planned,
            ActualLessonOriginType.ScheduledSlot,
            new DateOnly(2026, 12, 21),
            2,
            6,
            lecSubId,
            isSubstituteTeaching: true,
            replacedLecturerId: lecMainId,
            substituteOrAdHocReason: "GV chính đi công tác Học viện",
            actualRoomOrLocationName: "P.305",
            periodVarianceExplanation: "Tăng thêm 1 tiết hướng dẫn cấu hình môi trường Lab thực hành",
            variancePolicy: ClassJournalPeriodVariancePolicy.Default,
            now: FixedNow,
            actor: "gv02");

        discrepantActual.HasScheduleDiscrepancy.Should().BeTrue();
        discrepantActual.DiscrepancySummary.Should().Contain("Khác ngày học")
            .And.Contain("Khác khung tiết")
            .And.Contain("Lệch tổng số tiết")
            .And.Contain("Đổi phòng/địa điểm")
            .And.Contain("Giảng viên trực tiếp");
        discrepantActual.ExceedsPeriodThreshold.Should().BeTrue();
        discrepantActual.IsSubstituteTeaching.Should().BeTrue();
        discrepantActual.ReplacedLecturerId.Should().Be(lecMainId);
    }

    [Fact]
    public void ElectronicClassJournal_Should_Enforce_Attendance_Period_Sums_Lock_After_Confirmation_And_Preserve_Immutable_Version_Snapshots_On_Reopen()
    {
        var offeringId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var actualLessonId = Guid.NewGuid();
        var journalId = Guid.NewGuid();
        var mainLecId = Guid.NewGuid();
        var supLecId = Guid.NewGuid();
        var stu1Id = Guid.NewGuid();
        var stu2Id = Guid.NewGuid();

        // Invalid period sum (2 + 1 + 0 != 4) must be rejected
        var badSumAct = () => AttendanceRecord.Create(
            journalId, actualLessonId, offeringId, stu1Id, 1, "HV01", "Học viên 1", "B1-D48",
            actualLessonPeriodCount: 4,
            LessonAttendanceStatus.ExcusedAbsence,
            attendedPeriods: 2,
            excusedAbsentPeriods: 1,
            unexcusedAbsentPeriods: 0,
            absenceReasonOrNote: "Về sớm",
            now: FixedNow,
            actor: "gv01");

        badSumAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ATTENDANCE_PERIOD_SUM_MISMATCH");

        // Valid attendance records: Student 1 Present (4/4), Student 2 partial UnexcusedAbsence (2 attended + 2 unexcused = 4)
        var rec1 = AttendanceRecord.Create(
            journalId, actualLessonId, offeringId, stu1Id, 1, "HV01", "Học viên 1", "B1-D48",
            actualLessonPeriodCount: 4,
            LessonAttendanceStatus.Present,
            attendedPeriods: 4,
            excusedAbsentPeriods: 0,
            unexcusedAbsentPeriods: 0,
            absenceReasonOrNote: null,
            now: FixedNow,
            actor: "gv01");

        var rec2 = AttendanceRecord.Create(
            journalId, actualLessonId, offeringId, stu2Id, 2, "HV02", "Học viên 2", "B1-D48",
            actualLessonPeriodCount: 4,
            LessonAttendanceStatus.UnexcusedAbsence,
            attendedPeriods: 2,
            excusedAbsentPeriods: 0,
            unexcusedAbsentPeriods: 2,
            absenceReasonOrNote: "Vắng không phép 2 tiết cuối",
            now: FixedNow,
            actor: "gv01");

        var journal = ElectronicClassJournal.CreateDraft(
            actualLessonId,
            offeringId,
            classId,
            lessonContent: "Bài 1: Tổng quan mật mã khóa công khai",
            contentCompletionStatus: LessonContentCompletionStatus.Completed,
            contentAdjustmentOrIncompleteReason: null,
            learningAndDisciplineRemarks: "Lớp nghiêm túc",
            generalNotes: null,
            attendanceRecords: [rec1, rec2],
            expectedActiveRosterCount: 2,
            now: FixedNow,
            actor: "gv01",
            explicitId: journalId);

        journal.Status.Should().Be(ClassJournalStatus.Draft);
        journal.IsOfficiallyConfirmed.Should().BeFalse();
        journal.RosterCount.Should().Be(2);
        journal.PresentCount.Should().Be(1);
        journal.UnexcusedAbsentCount.Should().Be(1);
        journal.AbsentCount.Should().Be(1);

        // Before confirmation, mapping to AttendanceEligibilityEvaluator treats session as unconfirmed (0 confirmed absent periods!)
        var draftEval = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId,
            stu2Id,
            totalPlannedPeriods: 20,
            sessionEntries: [rec2.ToEligibilitySessionEntry(journal.IsOfficiallyConfirmed)],
            assessedAt: FixedNow);
        draftEval.ConfirmedSessionsCount.Should().Be(0);
        draftEval.UnconfirmedSessionsCount.Should().Be(1);
        draftEval.TotalAbsentPeriods.Should().Be(0);

        // Supporting lecturer cannot confirm a journal taught by Main Lecturer (FR-LOG-004)
        var wrongConfirmAct = () => journal.ConfirmByLecturer(
            actorLecturerId: supLecId,
            taughtByLecturerIdOnActualLesson: mainLecId,
            actorUserId: Guid.NewGuid(),
            actorName: "gv02",
            snapshotPayloadJson: """{"v":1}""",
            now: FixedNow);

        wrongConfirmAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "JOURNAL_CONFIRM_ONLY_TEACHING_LECTURER");

        // Teaching lecturer confirms -> Status = LecturerConfirmed, Version = 1, Snapshot v1 captured
        var (snapV1, _) = journal.ConfirmByLecturer(
            actorLecturerId: mainLecId,
            taughtByLecturerIdOnActualLesson: mainLecId,
            actorUserId: Guid.NewGuid(),
            actorName: "gv01",
            snapshotPayloadJson: """{"version":1,"stu2Status":"UnexcusedAbsence"}""",
            now: FixedNow);

        journal.Status.Should().Be(ClassJournalStatus.LecturerConfirmed);
        journal.IsOfficiallyConfirmed.Should().BeTrue("DEC-ADR-018 BQ-3B-02 counts immediately from LecturerConfirmed");
        journal.CurrentVersionNumber.Should().Be(1);
        snapV1.VersionNumber.Should().Be(1);
        snapV1.SnapshotStage.Should().Be(ClassJournalSnapshotStage.LecturerConfirmed);

        // Now AttendanceEligibilityEvaluator counts the confirmed 2 absent periods (2/20 = 10% <= 20% -> Eligible)
        var confirmedEval = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId,
            stu2Id,
            totalPlannedPeriods: 20,
            sessionEntries: [rec2.ToEligibilitySessionEntry(journal.IsOfficiallyConfirmed)],
            assessedAt: FixedNow);
        confirmedEval.ConfirmedSessionsCount.Should().Be(1);
        confirmedEval.TotalAbsentPeriods.Should().Be(2);
        confirmedEval.AttendanceRate.Should().Be(0.1000m);

        // Direct edits or soft-deletes on confirmed journal MUST fail (FR-LOG-011)
        var directEditAct = () => journal.UpdateDraftOrReopened(
            "Sửa chui", LessonContentCompletionStatus.Completed, null, null, null,
            [rec1, rec2], 2, Guid.NewGuid(), "gv01", null, null, FixedNow);
        directEditAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "CLASS_JOURNAL_CONFIRMED_IMMUTABLE");

        var directAttendanceEditAct = () => rec2.UpdateAttendance(
            journal, 4, LessonAttendanceStatus.Present, 4, 0, 0, null, FixedNow, "gv01");
        directAttendanceEditAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "CLASS_JOURNAL_CONFIRMED_IMMUTABLE");

        var deleteConfirmedAct = () => journal.SoftDelete(FixedNow, "gv01");
        deleteConfirmedAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "JOURNAL_DELETE_FORBIDDEN_AFTER_CONFIRMATION");

        // Class manager verification -> ClassManagerVerified (still v1)
        var (snapV1Verify, _) = journal.VerifyByClassManager(
            Guid.NewGuid(),
            "chunhiem_b1",
            "Đã kiểm tra quân số",
            """{"version":1,"stage":"verified"}""",
            FixedNow.AddMinutes(30));
        journal.Status.Should().Be(ClassJournalStatus.ClassManagerVerified);
        snapV1Verify.SnapshotStage.Should().Be(ClassJournalSnapshotStage.ClassManagerVerified);

        // Reopen without reason fails
        var reopenNoReasonAct = () => journal.Reopen(Guid.NewGuid(), "qldt", "  ", FixedNow.AddHours(1));
        reopenNoReasonAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "JOURNAL_REOPEN_REASON_REQUIRED");

        // Valid reopen -> edit attendance -> re-confirm -> produces Version 2 while v1 snapshots remain untouched!
        journal.Reopen(Guid.NewGuid(), "qldt", "Bổ sung giấy nghỉ ốm Quân y hợp lệ cho HV02", FixedNow.AddHours(1));
        journal.Status.Should().Be(ClassJournalStatus.Reopened);
        journal.IsEditable.Should().BeTrue();

        rec2.UpdateAttendance(
            journal, 4, LessonAttendanceStatus.ExcusedAbsence, 2, 2, 0, "Có giấy Quân y bổ sung", FixedNow.AddHours(2), "gv01");
        journal.UpdateDraftOrReopened(
            journal.LessonContent, LessonContentCompletionStatus.Completed, null, "Đã cập nhật giấy phép HV02", null,
            [rec1, rec2], 2, Guid.NewGuid(), "gv01", null, null, FixedNow.AddHours(2));

        journal.ExcusedAbsentCount.Should().Be(1);
        journal.UnexcusedAbsentCount.Should().Be(0);

        var (snapV2, _) = journal.ConfirmByLecturer(
            mainLecId,
            mainLecId,
            Guid.NewGuid(),
            "gv01",
            """{"version":2,"stu2Status":"ExcusedAbsence"}""",
            FixedNow.AddHours(2));

        journal.Status.Should().Be(ClassJournalStatus.LecturerConfirmed);
        journal.CurrentVersionNumber.Should().Be(2);
        journal.ClassManagerVerifiedAt.Should().BeNull("new version awaits fresh class-manager verification");
        snapV2.VersionNumber.Should().Be(2);

        // Original v1 snapshot payload is 100% preserved!
        snapV1.VersionNumber.Should().Be(1);
        snapV1.SnapshotPayloadJson.Should().Contain("UnexcusedAbsence");
    }

    [Fact]
    public void PermissionCatalog_ClassJournal_Should_Grant_BGD_ReadOnly_And_Enforce_Separation_Of_Duties()
    {
        PermissionCatalog.GetDefaultPermissionsForRole(SystemRoles.BoardOfDirectors)
            .Should().Contain(PermissionCatalog.ClassJournal.View)
            .And.NotContain(PermissionCatalog.ClassJournal.WriteAndConfirm)
            .And.NotContain(PermissionCatalog.ClassJournal.VerifyClass)
            .And.NotContain(PermissionCatalog.ClassJournal.Reopen);

        PermissionCatalog.GetDefaultPermissionsForRole(SystemRoles.AcademicAffairs)
            .Should().Contain([
                PermissionCatalog.ClassJournal.View,
                PermissionCatalog.ClassJournal.VerifyClass,
                PermissionCatalog.ClassJournal.Reopen
            ])
            .And.NotContain(PermissionCatalog.ClassJournal.WriteAndConfirm);

        // Lecturer must never be granted ClassJournal.Reopen
        var lecWithReopen = PermissionCatalog.GetDefaultPermissionsForRole(SystemRoles.Lecturer)
            .Append(PermissionCatalog.ClassJournal.Reopen);
        var lecAct = () => PermissionCatalog.ValidateRolePermissionsAssignment(SystemRoles.Lecturer, lecWithReopen);
        lecAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "RBAC_LECTURER_NO_CP_ENTRY");

        // BGD must never be granted ClassJournal.WriteAndConfirm or Reopen
        var bgdWithWrite = PermissionCatalog.GetDefaultPermissionsForRole(SystemRoles.BoardOfDirectors)
            .Append(PermissionCatalog.ClassJournal.WriteAndConfirm);
        var bgdAct = () => PermissionCatalog.ValidateRolePermissionsAssignment(SystemRoles.BoardOfDirectors, bgdWithWrite);
        bgdAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "RBAC_BGD_SEPARATION_OF_DUTIES");
    }
}
