using FluentAssertions;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class AcademicDomainRulesTests
{
    [Fact]
    public void AcademicYear_And_Semester_Should_Enforce_Date_Ordering_And_Term_Range()
    {
        var now = DateTimeOffset.UtcNow;

        var invalidYearAct = () => AcademicYear.Create(
            "2026-2027",
            "Năm học 2026 - 2027",
            new DateOnly(2027, 7, 31),
            new DateOnly(2026, 8, 15),
            isCurrent: true,
            now,
            "qldt");

        invalidYearAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ACADEMIC_YEAR_INVALID_DATES");

        var year = AcademicYear.Create(
            "2026-2027",
            "Năm học 2026 - 2027",
            new DateOnly(2026, 8, 15),
            new DateOnly(2027, 7, 31),
            isCurrent: true,
            now,
            "qldt");

        var invalidTermAct = () => Semester.Create(
            year.Id,
            "2026-2027-HK5",
            "Học kỳ 5",
            termNumber: 5,
            new DateOnly(2026, 9, 1),
            new DateOnly(2027, 1, 15),
            isCurrent: false,
            now,
            "qldt");

        invalidTermAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "SEMESTER_INVALID_TERM");

        var invalidSemDatesAct = () => Semester.Create(
            year.Id,
            "2026-2027-HK1",
            "Học kỳ 1",
            termNumber: 1,
            new DateOnly(2027, 1, 15),
            new DateOnly(2026, 9, 1),
            isCurrent: true,
            now,
            "qldt");

        invalidSemDatesAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "SEMESTER_INVALID_DATES");
    }

    [Fact]
    public void Subject_And_CourseOffering_Should_Generate_Clean_Codes_And_Strictly_Omit_OutOfScope_Credit_Or_Hour_Fields()
    {
        Subject.GenerateCode("K-CNTT", 4).Should().Be("CNTT-004");
        Subject.GenerateCode("ANM", 12).Should().Be("ANM-012");
        CourseOffering.GenerateCode("atpm-301", "2026-hk1", "b1-d48")
            .Should().Be("HP-ATPM-301-2026-HK1-B1-D48");

        // SOURCE_REQUIREMENTS.md Section 3.2: Subjects and CourseOfferings must NOT carry credit or lecture/practice hour columns
        var forbiddenNames = new[] { "Credit", "Credits", "LectureHours", "PracticeHours", "TotalHours", "Gpa" };
        var subjectProps = typeof(Subject).GetProperties().Select(p => p.Name).ToList();
        var offeringProps = typeof(CourseOffering).GetProperties().Select(p => p.Name).ToList();

        subjectProps.Should().NotIntersectWith(forbiddenNames);
        offeringProps.Should().NotIntersectWith(forbiddenNames);
    }

    [Fact]
    public void CourseOffering_Lifecycle_Should_Require_Single_Main_Lecturer_Allow_Unlock_To_Finalizing_Block_Delete_After_Draft_And_Lock_Closed()
    {
        var now = DateTimeOffset.UtcNow;
        var offering = CourseOffering.Create(
            "HP-ATPM-261-B1",
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            hasPractice: true,
            openImmediately: false,
            notes: "Bản nháp học phần",
            now,
            "qldt");

        offering.Status.Should().Be(CourseOfferingStatus.Draft);

        // Cannot transition out of Draft without exactly 1 active Main Lecturer (FR-ACA-003)
        var missingMainAct = () => offering.TransitionTo(CourseOfferingStatus.Open, activeMainLecturersCount: 0, now, "qldt");
        missingMainAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "OFFERING_MAIN_LECTURER_REQUIRED");

        // Valid progression: Draft -> Open -> Teaching -> Examination -> Finalizing -> Completed
        offering.TransitionTo(CourseOfferingStatus.Open, activeMainLecturersCount: 1, now, "qldt");
        offering.OpenedAt.Should().Be(now);

        // Once Open, soft-deleting academic offering is prohibited (SRS 4.10)
        var deleteOpenAct = () => offering.SoftDelete(now, "qldt");
        deleteOpenAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "OFFERING_DELETE_ONLY_IN_DRAFT");

        offering.TransitionTo(CourseOfferingStatus.Teaching, activeMainLecturersCount: 1, now, "qldt");

        // Changing HasPractice after Open must be blocked
        var togglePracticeInTeachingAct = () => offering.UpdateConfiguration(hasPractice: false, "Đổi cấu hình muộn", now, "qldt");
        togglePracticeInTeachingAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "OFFERING_PRACTICE_FLAG_LOCKED");

        offering.TransitionTo(CourseOfferingStatus.Examination, activeMainLecturersCount: 1, now, "qldt");
        offering.TransitionTo(CourseOfferingStatus.Finalizing, activeMainLecturersCount: 1, now, "qldt");
        offering.TransitionTo(CourseOfferingStatus.Completed, activeMainLecturersCount: 1, now, "qldt");
        offering.CompletedAt.Should().Be(now);

        // Completed -> Finalizing is permitted when QLĐT unlocks GradeSheet, then back to Completed -> Closed
        offering.TransitionTo(CourseOfferingStatus.Finalizing, activeMainLecturersCount: 1, now, "qldt");
        offering.TransitionTo(CourseOfferingStatus.Completed, activeMainLecturersCount: 1, now, "qldt");
        offering.TransitionTo(CourseOfferingStatus.Closed, activeMainLecturersCount: 1, now, "qldt");
        offering.ClosedAt.Should().Be(now);

        // 08_OPEN_DECISIONS.md L28: Closed Course Offerings cannot be reopened or edited
        var reopenClosedAct = () => offering.TransitionTo(CourseOfferingStatus.Completed, activeMainLecturersCount: 1, now, "qldt");
        reopenClosedAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "COURSE_OFFERING_CLOSED_IMMUTABLE");

        var editClosedRosterAct = () => offering.EnsureRosterEditable();
        editClosedRosterAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "COURSE_OFFERING_CLOSED_IMMUTABLE");
    }

    [Fact]
    public void CourseOfferingStudent_Should_Require_Reason_On_Remove_And_Reinstate_Preserve_History_And_Support_IncompleteDebt()
    {
        var now = DateTimeOffset.UtcNow;
        var entry = CourseOfferingStudent.CreateSnapshotEntry(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "HV480001",
            "Bùi Quốc An",
            "An",
            "Bùi Quốc",
            Guid.NewGuid(),
            "B1-D48",
            rosterOrderNumber: 1,
            now,
            "qldt",
            "Snapshot ban đầu");

        var removeWithoutReasonAct = () => entry.RemoveFromRoster(now, "pqlhv", "  ");
        removeWithoutReasonAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ROSTER_REASON_REQUIRED");

        entry.RemoveFromRoster(now, "pqlhv", "Bảo lưu dài hạn theo quyết định");
        entry.EnrollmentStatus.Should().Be(RosterEnrollmentStatus.Removed);
        entry.CompletionStatus.Should().Be(StudentCourseCompletionStatus.Withdrawn);

        var debtOnRemovedAct = () => entry.UpdateCompletionStatus(StudentCourseCompletionStatus.IncompleteDebt, "Nợ điểm");
        debtOnRemovedAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ROSTER_INACTIVE_CANNOT_COMPLETE");

        var reinstateWithoutReasonAct = () => entry.ReinstateToRoster(5, now, "pqlhv", "");
        reinstateWithoutReasonAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ROSTER_REASON_REQUIRED");

        entry.ReinstateToRoster(5, now, "pqlhv", "Quay lại học tập theo quyết định phục hồi");
        entry.EnrollmentStatus.Should().Be(RosterEnrollmentStatus.Active);
        entry.CompletionStatus.Should().Be(StudentCourseCompletionStatus.InProgress);
        entry.RosterOrderNumber.Should().Be(5);

        entry.UpdateCompletionStatus(StudentCourseCompletionStatus.IncompleteDebt, "Chưa đủ điểm thi kết thúc học phần");
        entry.CompletionStatus.Should().Be(StudentCourseCompletionStatus.IncompleteDebt);
    }
}
