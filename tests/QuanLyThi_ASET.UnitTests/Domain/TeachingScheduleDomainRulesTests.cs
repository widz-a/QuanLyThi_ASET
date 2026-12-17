using FluentAssertions;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class TeachingScheduleDomainRulesTests
{
    [Fact]
    public void ScheduledLesson_NormalizeLocationKey_And_OverlapsWith_Should_Handle_Boundaries_And_Ignore_Inactive_Slots()
    {
        ScheduledLesson.NormalizeLocationKey("  p. 201 ").Should().Be("P.201");
        ScheduledLesson.NormalizeLocationKey("P.201").Should().Be("P.201");
        ScheduledLesson.NormalizeLocationKey("giảng đường - a1").Should().Be("GIẢNG ĐƯỜNG-A1");
        ScheduledLesson.NormalizeLocationKey("   ").Should().BeNull();

        var now = DateTimeOffset.UtcNow;
        var date = new DateOnly(2026, 10, 12);

        var lesson = ScheduledLesson.Create(
            teachingScheduleId: Guid.NewGuid(),
            courseOfferingId: Guid.NewGuid(),
            classId: Guid.NewGuid(),
            lessonDate: date,
            startPeriod: 2,
            endPeriod: 5,
            lessonKind: ScheduledLessonKind.Regular,
            initialStatus: ScheduledLessonStatus.Scheduled,
            mainLecturerId: Guid.NewGuid(),
            roomOrLocationName: "P.201",
            plannedContent: "Bài 1",
            isAuthorizedAssignmentOverride: false,
            assignmentOverrideReason: null,
            referenceScheduledLessonId: null,
            changeOrMakeUpReason: null,
            now: now,
            actor: "qldt");

        lesson.PeriodCount.Should().Be(4);
        lesson.OverlapsWith(date, 1, 1).Should().BeFalse("period 1 ends before period 2");
        lesson.OverlapsWith(date, 1, 2).Should().BeTrue("touching at period 2 is an overlap");
        lesson.OverlapsWith(date, 3, 4).Should().BeTrue("nested range overlaps");
        lesson.OverlapsWith(date, 5, 7).Should().BeTrue("touching at period 5 is an overlap");
        lesson.OverlapsWith(date, 6, 8).Should().BeFalse("period 6 starts after period 5");
        lesson.OverlapsWith(date.AddDays(1), 2, 5).Should().BeFalse("different date does not overlap");

        // Failing cancel without reason must NOT mutate Status
        var missingCancelReasonAct = () => lesson.CancelLesson(now, "qldt", "   ");
        missingCancelReasonAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "LESSON_CANCEL_REASON_REQUIRED");
        lesson.Status.Should().Be(ScheduledLessonStatus.Scheduled);

        // Valid cancellation frees slot capacity (OverlapsWith == false) while preserving record
        lesson.CancelLesson(now, "qldt", "Nghỉ lễ theo thông báo Học viện");
        lesson.Status.Should().Be(ScheduledLessonStatus.Cancelled);
        lesson.IsEffectiveSlot.Should().BeFalse();
        lesson.OverlapsWith(date, 2, 5).Should().BeFalse();
    }

    [Fact]
    public void ScheduledLesson_ValidateLecturerAssignmentAgainstOffering_Should_Enforce_Offering_Lecturers_Or_Authorized_Override()
    {
        var mainAssigned = Guid.NewGuid();
        var supAssigned = Guid.NewGuid();
        var outsideLecturer = Guid.NewGuid();
        var offeringSet = new HashSet<Guid> { mainAssigned, supAssigned };

        // Assigned lecturers pass without override
        var assignedAct = () => ScheduledLesson.ValidateLecturerAssignmentAgainstOffering(
            mainAssigned,
            [supAssigned],
            offeringSet,
            isAuthorizedOverride: false,
            overrideReason: null);
        assignedAct.Should().NotThrow();

        // Main duplicated in supporting must fail
        var dupAct = () => ScheduledLesson.ValidateLecturerAssignmentAgainstOffering(
            mainAssigned,
            [mainAssigned],
            offeringSet,
            isAuthorizedOverride: false,
            overrideReason: null);
        dupAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "LESSON_MAIN_DUPLICATED_IN_SUPPORTING");

        // Outside lecturer without override flag or without reason must fail (FR-TT-003)
        var unauthorizedOutsideAct = () => ScheduledLesson.ValidateLecturerAssignmentAgainstOffering(
            outsideLecturer,
            [],
            offeringSet,
            isAuthorizedOverride: false,
            overrideReason: null);
        unauthorizedOutsideAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "LESSON_UNAUTHORIZED_LECTURER_OVERRIDE");

        var missingReasonOutsideAct = () => ScheduledLesson.ValidateLecturerAssignmentAgainstOffering(
            outsideLecturer,
            [],
            offeringSet,
            isAuthorizedOverride: true,
            overrideReason: "  ");
        missingReasonOutsideAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "LESSON_UNAUTHORIZED_LECTURER_OVERRIDE");

        // Outside lecturer with explicit authorized override + reason passes
        var authorizedOutsideAct = () => ScheduledLesson.ValidateLecturerAssignmentAgainstOffering(
            outsideLecturer,
            [supAssigned],
            offeringSet,
            isAuthorizedOverride: true,
            overrideReason: "Phân công dạy thay theo phiếu điều động Khoa");
        authorizedOutsideAct.Should().NotThrow();
    }

    [Fact]
    public void Planned_Schedule_Entities_Should_Strictly_Exclude_Actual_Execution_And_Attendance_Fields_Per_FR_TT_009()
    {
        var forbiddenActualFields = new[]
        {
            "ActualDate",
            "ActualPeriodCount",
            "PresentCount",
            "AbsentCount",
            "ExcusedAbsentPeriods",
            "UnexcusedAbsentPeriods",
            "JournalStatus",
            "LecturerConfirmedAt"
        };

        var scheduleProps = typeof(TeachingSchedule).GetProperties().Select(p => p.Name).ToList();
        var lessonProps = typeof(ScheduledLesson).GetProperties().Select(p => p.Name).ToList();

        scheduleProps.Should().NotIntersectWith(forbiddenActualFields);
        lessonProps.Should().NotIntersectWith(forbiddenActualFields);
    }

    [Fact]
    public void CoursePeriodProgressSummary_Should_Compute_Planned_Confirmed_Remaining_And_Unscheduled_Correctly()
    {
        var withTarget = CoursePeriodProgressSummary.Calculate(
            targetPlannedPeriods: 45,
            scheduledPlannedPeriods: 36,
            confirmedActualPeriods: 18,
            unconfirmedDraftActualPeriods: 4);

        withTarget.EffectivePlannedPeriods.Should().Be(45);
        withTarget.UnscheduledPeriods.Should().Be(9);
        withTarget.RemainingPeriods.Should().Be(27, "unconfirmed draft actual periods must not prematurely reduce remaining periods");
        withTarget.CompletionPercentage.Should().Be(40.0m);

        var withoutTarget = CoursePeriodProgressSummary.Calculate(
            targetPlannedPeriods: null,
            scheduledPlannedPeriods: 30,
            confirmedActualPeriods: 15);

        withoutTarget.EffectivePlannedPeriods.Should().Be(30);
        withoutTarget.UnscheduledPeriods.Should().Be(0);
        withoutTarget.RemainingPeriods.Should().Be(15);
        withoutTarget.CompletionPercentage.Should().Be(50.0m);
    }
}
