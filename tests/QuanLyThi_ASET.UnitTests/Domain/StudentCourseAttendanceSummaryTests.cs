using System.Reflection;
using FluentAssertions;
using MediatR;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class StudentCourseAttendanceSummaryTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 25, 9, 0, 0, TimeSpan.FromHours(7));

    [Theory]
    [InlineData(45, 0, 0, 0.0000, AttendanceEligibilityOutcome.Eligible, AttendanceWarningLevel.Normal, 9)]
    [InlineData(45, 2, 4, 0.1333, AttendanceEligibilityOutcome.Eligible, AttendanceWarningLevel.Normal, 3)]
    [InlineData(45, 3, 4, 0.1556, AttendanceEligibilityOutcome.Eligible, AttendanceWarningLevel.ApproachingThreshold, 2)]
    [InlineData(45, 5, 4, 0.2000, AttendanceEligibilityOutcome.Eligible, AttendanceWarningLevel.ApproachingThreshold, 0)]
    [InlineData(45, 5, 5, 0.2222, AttendanceEligibilityOutcome.Ineligible, AttendanceWarningLevel.ExceededIneligible, 0)]
    [InlineData(30, 0, 6, 0.2000, AttendanceEligibilityOutcome.Eligible, AttendanceWarningLevel.ApproachingThreshold, 0)]
    [InlineData(30, 0, 7, 0.2333, AttendanceEligibilityOutcome.Ineligible, AttendanceWarningLevel.ExceededIneligible, 0)]
    public void CreateFromEvaluation_Should_Enforce_20Percent_Boundary_WarningBands_And_RemainingAllowedPeriods(
        int totalPlannedPeriods,
        int excusedAbsentPeriods,
        int unexcusedAbsentPeriods,
        decimal expectedRate,
        AttendanceEligibilityOutcome expectedOutcome,
        AttendanceWarningLevel expectedWarningLevel,
        int expectedRemainingAllowed)
    {
        var offeringId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var studentId = Guid.NewGuid();

        var rosterStudent = CourseOfferingStudent.CreateSnapshotEntry(
            courseOfferingId: offeringId,
            studentId: studentId,
            studentCode: "HV480001",
            studentFullName: "Bùi Quốc An",
            givenName: "An",
            familyMiddleName: "Bùi Quốc",
            snapshotClassId: classId,
            snapshotClassCode: "B1-D48",
            rosterOrderNumber: 1,
            addedAt: FixedNow,
            addedBy: "qldt");

        var totalAbsent = excusedAbsentPeriods + unexcusedAbsentPeriods;
        var evaluation = AttendanceEligibilityEvaluator.EvaluateAggregated(
            courseOfferingId: offeringId,
            studentId: studentId,
            totalPlannedPeriods: totalPlannedPeriods,
            confirmedSessionsCount: 4,
            unconfirmedSessionsCount: 1,
            totalConfirmedSessionPeriods: 16,
            totalAttendedPeriods: Math.Max(0, 16 - totalAbsent),
            excusedAbsentPeriods: excusedAbsentPeriods,
            unexcusedAbsentPeriods: unexcusedAbsentPeriods,
            assessedAt: FixedNow);

        var summary = StudentCourseAttendanceSummary.CreateFromEvaluation(
            courseOfferingId: offeringId,
            classId: classId,
            rosterStudent: rosterStudent,
            evaluationSnapshot: evaluation,
            excusedAbsentSessionsCount: excusedAbsentPeriods > 0 ? 1 : 0,
            unexcusedAbsentSessionsCount: unexcusedAbsentPeriods > 0 ? 1 : 0,
            now: FixedNow,
            actor: "giangvien_01");

        summary.TotalPlannedPeriods.Should().Be(totalPlannedPeriods);
        summary.TotalAbsentPeriods.Should().Be(totalAbsent);
        summary.ExcusedAbsentPeriods.Should().Be(excusedAbsentPeriods);
        summary.UnexcusedAbsentPeriods.Should().Be(unexcusedAbsentPeriods);
        summary.AttendanceRate.Should().Be(expectedRate);
        summary.EligibilityResult.Should().Be(expectedOutcome);
        summary.WarningLevel.Should().Be(expectedWarningLevel);
        summary.ExceedsAbsenceLimit.Should().Be(expectedOutcome == AttendanceEligibilityOutcome.Ineligible);
        summary.RemainingAllowedAbsentPeriods.Should().Be(expectedRemainingAllowed);
        summary.LastCalculatedAt.Should().Be(FixedNow);
    }

    [Fact]
    public void MissingOrZeroPlannedPeriods_Should_Flag_MissingPlannedPeriods_And_Never_Silently_Pass()
    {
        var offeringId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var studentId = Guid.NewGuid();

        var rosterStudent = CourseOfferingStudent.CreateSnapshotEntry(
            offeringId, studentId, "HV480002", "Nguyễn Hoàng Dũng", "Dũng", "Nguyễn Hoàng",
            classId, "B1-D48", 1, FixedNow, "qldt");

        var evaluation = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            courseOfferingId: offeringId,
            studentId: studentId,
            totalPlannedPeriods: 0,
            sessionEntries: [],
            assessedAt: FixedNow);

        var summary = StudentCourseAttendanceSummary.CreateFromEvaluation(
            offeringId, classId, rosterStudent, evaluation, 0, 0, FixedNow, "system");

        summary.TotalPlannedPeriods.Should().Be(0);
        summary.AttendanceRate.Should().BeNull();
        summary.MaxAllowedAbsentPeriods.Should().BeNull();
        summary.RemainingAllowedAbsentPeriods.Should().BeNull();
        summary.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods);
        summary.WarningLevel.Should().Be(AttendanceWarningLevel.MissingPlannedPeriods);
        summary.ExceedsAbsenceLimit.Should().BeFalse();
        summary.HasAbnormalWarning.Should().BeTrue();
    }

    [Fact]
    public void ApplyEvaluation_Should_Reject_CrossOffering_Or_CrossStudent_Contamination()
    {
        var offeringA = Guid.NewGuid();
        var offeringB = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var student1 = Guid.NewGuid();
        var student2 = Guid.NewGuid();

        var rosterStudent1InA = CourseOfferingStudent.CreateSnapshotEntry(
            offeringA, student1, "HV01", "Học viên 1", "1", "Học viên", classId, "B1", 1, FixedNow, "qldt");

        var evalA1 = AttendanceEligibilityEvaluator.EvaluateAggregated(
            offeringA, student1, 30, 1, 0, 4, 4, 0, 0, FixedNow);

        var summary = StudentCourseAttendanceSummary.CreateFromEvaluation(
            offeringA, classId, rosterStudent1InA, evalA1, 0, 0, FixedNow, "system");

        // Cross-CourseOffering snapshot must throw
        var evalForeignOffering = AttendanceEligibilityEvaluator.EvaluateAggregated(
            offeringB, student1, 30, 1, 0, 4, 0, 0, 4, FixedNow);

        var crossOfferingAct = () => summary.ApplyEvaluation(
            classId, rosterStudent1InA, evalForeignOffering, 0, 1, FixedNow, "system");

        crossOfferingAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ATTENDANCE_SUMMARY_CROSS_OFFERING_FORBIDDEN");

        // Cross-Student snapshot must throw
        var evalForeignStudent = AttendanceEligibilityEvaluator.EvaluateAggregated(
            offeringA, student2, 30, 1, 0, 4, 0, 0, 4, FixedNow);

        var crossStudentAct = () => summary.ApplyEvaluation(
            classId, rosterStudent1InA, evalForeignStudent, 0, 1, FixedNow, "system");

        crossStudentAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ATTENDANCE_SUMMARY_CROSS_STUDENT_FORBIDDEN");
    }

    [Fact]
    public void AttendanceSummary_And_ApplicationLayer_Should_Expose_Zero_Manual_Attendance_Override_Commands_Per_FR_ATT_002()
    {
        // 1. Domain entity properties must all have non-public setters (only synchronized via AttendanceEligibilityEvaluator)
        foreach (var prop in typeof(StudentCourseAttendanceSummary).GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            (prop.SetMethod?.IsPublic ?? false).Should().BeFalse(
                $"property '{prop.Name}' on StudentCourseAttendanceSummary must not have a public setter (FR-ATT-002)");
        }

        // 2. Application assembly must not expose any manual attendance entry/override MediatR command bypassing ElectronicClassJournal
        var appAssembly = typeof(GetStudentAttendanceSummariesPagedQuery).Assembly;
        var attendanceRequestTypes = appAssembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false }
                        && typeof(IBaseRequest).IsAssignableFrom(t)
                        && t.Name.Contains("Attendance", StringComparison.Ordinal))
            .Select(t => t.Name)
            .ToList();

        attendanceRequestTypes.Should().NotBeEmpty();
        attendanceRequestTypes.Should().OnlyContain(
            name => name.EndsWith("Query", StringComparison.Ordinal),
            "Slice 3C must derive attendance strictly from confirmed ElectronicClassJournals without a second manual entry Command (FR-ATT-002)");
    }

    [Fact]
    public void PermissionCatalog_AttendanceView_Should_Match_Approved_RBAC_Matrix_Across_All_Nine_Roles()
    {
        var expectedAllowedRoles = new[]
        {
            SystemRoles.BoardOfDirectors,
            SystemRoles.AcademicAffairs,
            SystemRoles.StudentAffairs,
            SystemRoles.Faculty,
            SystemRoles.HomeroomTeacher,
            SystemRoles.Lecturer,
            SystemRoles.Student
        };

        foreach (var role in expectedAllowedRoles)
        {
            PermissionCatalog.GetDefaultPermissionsForRole(role)
                .Should().Contain(PermissionCatalog.Attendance.View, $"role '{role}' should have Attendance.View per RBAC matrix line 68");
        }

        foreach (var deniedRole in new[] { SystemRoles.Invigilator, SystemRoles.SystemAdmin })
        {
            PermissionCatalog.GetDefaultPermissionsForRole(deniedRole)
                .Should().NotContain(PermissionCatalog.Attendance.View, $"role '{deniedRole}' must not have Attendance.View by default");
        }
    }
}
