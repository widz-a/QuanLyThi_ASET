using FluentAssertions;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class AttendanceEligibilityEvaluatorTests
{
    private static readonly DateTimeOffset FixedAssessedAt = new(2026, 12, 18, 8, 15, 0, TimeSpan.FromHours(7));

    [Theory]
    // 45-period Course Offering: 20% = 9.0 periods (note: 9 > old 8-period rule, proving old fixed rule is gone!)
    [InlineData(45, 0, 0, 0.0000, true)]
    [InlineData(45, 4, 4, 0.1778, true)]
    [InlineData(45, 5, 4, 0.2000, true)]  // Exact 20% boundary (9/45 = 0.20) -> Eligible!
    [InlineData(45, 0, 9, 0.2000, true)]  // Exact 20% boundary (9/45 = 0.20) -> Eligible!
    [InlineData(45, 5, 5, 0.2222, false)] // 10/45 = 22.22% > 20% -> Ineligible!
    // 30-period Course Offering: 20% = 6.0 periods (note: 7 <= old 8-period rule, proving 7/30 = 23.33% is now Ineligible!)
    [InlineData(30, 2, 4, 0.2000, true)]  // Exact 20% boundary (6/30 = 0.20) -> Eligible!
    [InlineData(30, 3, 4, 0.2333, false)] // 7/30 = 23.33% > 20% -> Ineligible!
    // 15-period Course Offering: 20% = 3.0 periods
    [InlineData(15, 1, 2, 0.2000, true)]  // Exact 20% boundary (3/15 = 0.20) -> Eligible!
    [InlineData(15, 2, 2, 0.2667, false)] // 4/15 = 26.67% > 20% -> Ineligible!
    // Non-multiple-of-5 Course Offering (e.g. 32 periods: 20% = 6.4 periods)
    [InlineData(32, 2, 4, 0.1875, true)]  // 6/32 = 18.75% <= 20% -> Eligible!
    [InlineData(32, 3, 4, 0.2188, false)] // 7/32 = 21.88% > 20% -> Ineligible!
    public void EvaluateAggregated_Should_Enforce_20Percent_Rule_Including_Exact_Boundary_And_Preserve_Snapshot_Fields(
        int totalPlannedPeriods,
        int excusedAbsentPeriods,
        int unexcusedAbsentPeriods,
        decimal expectedAttendanceRate,
        bool expectedEligible)
    {
        var offeringId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var totalAbsent = excusedAbsentPeriods + unexcusedAbsentPeriods;
        var attended = Math.Max(0, totalPlannedPeriods - totalAbsent);

        var snapshot = AttendanceEligibilityEvaluator.EvaluateAggregated(
            courseOfferingId: offeringId,
            studentId: studentId,
            totalPlannedPeriods: totalPlannedPeriods,
            confirmedSessionsCount: 10,
            unconfirmedSessionsCount: 0,
            totalConfirmedSessionPeriods: totalPlannedPeriods,
            totalAttendedPeriods: attended,
            excusedAbsentPeriods: excusedAbsentPeriods,
            unexcusedAbsentPeriods: unexcusedAbsentPeriods,
            assessedAt: FixedAssessedAt);

        snapshot.CourseOfferingId.Should().Be(offeringId);
        snapshot.StudentId.Should().Be(studentId);
        snapshot.TotalPlannedPeriods.Should().Be(totalPlannedPeriods);
        snapshot.TotalAbsentPeriods.Should().Be(totalAbsent);
        snapshot.ExcusedAbsentPeriods.Should().Be(excusedAbsentPeriods);
        snapshot.UnexcusedAbsentPeriods.Should().Be(unexcusedAbsentPeriods);
        snapshot.AttendanceRate.Should().Be(expectedAttendanceRate);
        snapshot.AssessedAt.Should().Be(FixedAssessedAt);

        if (expectedEligible)
        {
            snapshot.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.Eligible);
            snapshot.IsEligibleByAttendance.Should().BeTrue();
            snapshot.IsIneligibleByAttendance.Should().BeFalse();
            snapshot.ReasonCode.Should().BeNull();
        }
        else
        {
            snapshot.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.Ineligible);
            snapshot.IsEligibleByAttendance.Should().BeFalse();
            snapshot.IsIneligibleByAttendance.Should().BeTrue();
            snapshot.ReasonCode.Should().Be(AttendanceEligibilityReasonCodes.AbsenceRateOver20Percent);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-10)]
    public void Evaluate_With_Zero_Or_Missing_Planned_Periods_Should_Never_Silently_Treat_Student_As_Eligible(
        int? missingOrZeroPlannedPeriods)
    {
        var offeringId = Guid.NewGuid();
        var studentId = Guid.NewGuid();

        var snapshot = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            courseOfferingId: offeringId,
            studentId: studentId,
            totalPlannedPeriods: missingOrZeroPlannedPeriods,
            sessionEntries: [],
            assessedAt: FixedAssessedAt);

        snapshot.IsEligibleByAttendance.Should().BeFalse("zero or missing planned periods must never default to eligible");
        snapshot.IsIneligibleByAttendance.Should().BeFalse("missing denominator is undetermined data, not a confirmed failure");
        snapshot.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods);
        snapshot.AttendanceRate.Should().BeNull();
        snapshot.AttendanceRatePercentage.Should().BeNull();
        snapshot.TotalPlannedPeriods.Should().Be(0);
        snapshot.ReasonCode.Should().Be(AttendanceEligibilityReasonCodes.MissingOrZeroPlannedPeriods);
        snapshot.AssessedAt.Should().Be(FixedAssessedAt);
    }

    [Fact]
    public void EvaluateFromSessions_Should_Aggregate_Confirmed_Sessions_Ignore_Unconfirmed_And_Block_Cross_Offering_Or_Cross_Student_Data()
    {
        var offeringA = Guid.NewGuid();
        var offeringB = Guid.NewGuid();
        var student1 = Guid.NewGuid();
        var student2 = Guid.NewGuid();

        var validSessions = new[]
        {
            // Confirmed session 1: 4 periods, 4 attended
            new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringA, student1, 4, 4, 0, 0, IsSessionConfirmed: true),
            // Confirmed session 2: 4 periods, 2 attended, 2 excused absent
            new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringA, student1, 4, 2, 2, 0, IsSessionConfirmed: true),
            // Confirmed session 3: 4 periods, 0 attended, 4 unexcused absent
            new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringA, student1, 4, 0, 0, 4, IsSessionConfirmed: true),
            // Unconfirmed draft session: 4 periods, 4 unexcused absent -> must be tracked as unconfirmed, NOT added to confirmed totals yet
            new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringA, student1, 4, 0, 0, 4, IsSessionConfirmed: false)
        };

        // TotalPlannedPeriods = 30 -> confirmed absent = 2 + 4 = 6 -> 6/30 = 20.00% -> Eligible
        var result = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringA,
            student1,
            totalPlannedPeriods: 30,
            sessionEntries: validSessions,
            assessedAt: FixedAssessedAt);

        result.ConfirmedSessionsCount.Should().Be(3);
        result.UnconfirmedSessionsCount.Should().Be(1);
        result.TotalConfirmedSessionPeriods.Should().Be(12);
        result.TotalAttendedPeriods.Should().Be(6);
        result.ExcusedAbsentPeriods.Should().Be(2);
        result.UnexcusedAbsentPeriods.Should().Be(4);
        result.TotalAbsentPeriods.Should().Be(6);
        result.AttendanceRate.Should().Be(0.2000m);
        result.AttendanceRatePercentage.Should().Be(20.00m);
        result.IsEligibleByAttendance.Should().BeTrue();

        // Cross-Course-Offering contamination must throw DomainException
        var crossOfferingSessions = validSessions.Append(
            new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringB, student1, 4, 0, 0, 4, IsSessionConfirmed: true));

        var crossOfferingAct = () => AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringA,
            student1,
            totalPlannedPeriods: 30,
            sessionEntries: crossOfferingSessions,
            assessedAt: FixedAssessedAt);

        crossOfferingAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ATTENDANCE_CROSS_COURSE_OFFERING_FORBIDDEN");

        // Cross-Student contamination must throw DomainException
        var crossStudentSessions = validSessions.Append(
            new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringA, student2, 4, 4, 0, 0, IsSessionConfirmed: true));

        var crossStudentAct = () => AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringA,
            student1,
            totalPlannedPeriods: 30,
            sessionEntries: crossStudentSessions,
            assessedAt: FixedAssessedAt);

        crossStudentAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ATTENDANCE_CROSS_STUDENT_FORBIDDEN");
    }

    [Fact]
    public void EvaluateFromSessions_Should_Keep_Excused_Vs_Unexcused_Handling_Configurable()
    {
        var offeringId = Guid.NewGuid();
        var studentId = Guid.NewGuid();

        // 30 planned periods; 4 excused + 3 unexcused = 7 total absent (7/30 = 23.33% > 20%, but unexcused alone is 3/30 = 10% <= 20%)
        var sessions = new[]
        {
            new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringId, studentId, 4, 0, 4, 0, IsSessionConfirmed: true),
            new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringId, studentId, 4, 1, 0, 3, IsSessionConfirmed: true)
        };

        // Default policy (IncludeExcusedAbsencesInEligibilityRate = true): 7/30 = 23.33% -> Ineligible
        var defaultResult = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId,
            studentId,
            totalPlannedPeriods: 30,
            sessionEntries: sessions,
            assessedAt: FixedAssessedAt,
            policyOptions: AttendanceEligibilityPolicyOptions.Default);

        defaultResult.TotalAbsentPeriods.Should().Be(7);
        defaultResult.EvaluatedAbsentPeriods.Should().Be(7);
        defaultResult.IsEligibleByAttendance.Should().BeFalse();

        // Configured to exclude excused absences from threshold: 3/30 = 10.00% <= 20% -> Eligible (while still preserving TotalAbsentPeriods = 7!)
        var unexcusedOnlyPolicy = new AttendanceEligibilityPolicyOptions(
            MaxAllowedAbsenceRate: 0.20m,
            IncludeExcusedAbsencesInEligibilityRate: false);

        var configuredResult = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId,
            studentId,
            totalPlannedPeriods: 30,
            sessionEntries: sessions,
            assessedAt: FixedAssessedAt,
            policyOptions: unexcusedOnlyPolicy);

        configuredResult.TotalAbsentPeriods.Should().Be(7);
        configuredResult.ExcusedAbsentPeriods.Should().Be(4);
        configuredResult.UnexcusedAbsentPeriods.Should().Be(3);
        configuredResult.EvaluatedAbsentPeriods.Should().Be(3);
        configuredResult.AttendanceRate.Should().Be(0.1000m);
        configuredResult.IsEligibleByAttendance.Should().BeTrue();
    }

    [Fact]
    public void ResolvePlannedPeriodsFromSchedule_Should_Reuse_Slice3A_Schedule_And_Reject_Foreign_Offering_Lessons()
    {
        var now = FixedAssessedAt;
        var offeringId = Guid.NewGuid();
        var semId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var lecId = Guid.NewGuid();

        // Case 1: Schedule defines TargetPlannedPeriods = 45 -> denominator is 45 even when only 8 periods are scheduled so far
        var scheduleWithTarget = TeachingSchedule.Create(offeringId, semId, classId, targetPlannedPeriods: 45, notes: null, now, "qldt");
        var lesson1 = ScheduledLesson.Create(
            scheduleWithTarget.Id, offeringId, classId, new DateOnly(2026, 10, 5), 1, 4,
            ScheduledLessonKind.Regular, ScheduledLessonStatus.Scheduled, lecId, "P.201", "Bài 1",
            false, null, null, null, now, "qldt");

        AttendanceEligibilityEvaluator.ResolvePlannedPeriodsFromSchedule(scheduleWithTarget, [lesson1])
            .Should().Be(45);

        // Case 2: Schedule has TargetPlannedPeriods = null -> denominator sums active ScheduledLessons (excluding Cancelled)
        var scheduleWithoutTarget = TeachingSchedule.Create(offeringId, semId, classId, targetPlannedPeriods: null, notes: null, now, "qldt");
        var activeLesson = ScheduledLesson.Create(
            scheduleWithoutTarget.Id, offeringId, classId, new DateOnly(2026, 10, 5), 1, 5,
            ScheduledLessonKind.Regular, ScheduledLessonStatus.Scheduled, lecId, "P.201", "Bài 1",
            false, null, null, null, now, "qldt");
        var cancelledLesson = ScheduledLesson.Create(
            scheduleWithoutTarget.Id, offeringId, classId, new DateOnly(2026, 10, 12), 1, 5,
            ScheduledLessonKind.Regular, ScheduledLessonStatus.Scheduled, lecId, "P.201", "Bài 2",
            false, null, null, null, now, "qldt");
        cancelledLesson.CancelLesson(now, "qldt", "Nghỉ lễ");

        AttendanceEligibilityEvaluator.ResolvePlannedPeriodsFromSchedule(scheduleWithoutTarget, [activeLesson, cancelledLesson])
            .Should().Be(5);

        // Case 3: Missing schedule and no lessons -> returns 0 (handled safely as UndeterminedMissingPlannedPeriods)
        AttendanceEligibilityEvaluator.ResolvePlannedPeriodsFromSchedule(null, null)
            .Should().Be(0);

        // Case 4: Lesson from another CourseOffering must throw
        var foreignLesson = ScheduledLesson.Create(
            Guid.NewGuid(), Guid.NewGuid(), classId, new DateOnly(2026, 10, 6), 1, 4,
            ScheduledLessonKind.Regular, ScheduledLessonStatus.Scheduled, lecId, "P.202", "Bài khác",
            false, null, null, null, now, "qldt");

        var mismatchAct = () => AttendanceEligibilityEvaluator.ResolvePlannedPeriodsFromSchedule(scheduleWithTarget, [foreignLesson]);
        mismatchAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ATTENDANCE_SCHEDULE_OFFERING_MISMATCH");
    }
}
