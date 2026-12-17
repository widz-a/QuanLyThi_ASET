using FluentAssertions;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class PersonnelDomainRulesTests
{
    [Theory]
    [InlineData("  Nguyễn   Hoàng   Anh ", "Nguyễn Hoàng Anh", "Anh", "Nguyễn Hoàng")]
    [InlineData("Bùi Quốc An", "Bùi Quốc An", "An", "Bùi Quốc")]
    [InlineData("An", "An", "An", "")]
    public void VietnameseNameParser_Should_Normalize_And_Extract_GivenName_Sort_Keys(
        string raw,
        string expectedFull,
        string expectedGiven,
        string expectedFamilyMiddle)
    {
        var (full, given, familyMiddle) = VietnameseNameParser.Parse(raw);

        full.Should().Be(expectedFull);
        given.Should().Be(expectedGiven);
        familyMiddle.Should().Be(expectedFamilyMiddle);
    }

    [Fact]
    public void Lecturer_Create_With_Empty_FacultyId_Should_Throw_DomainException()
    {
        var act = () => Lecturer.Create(
            staffId: Guid.NewGuid(),
            facultyId: Guid.Empty,
            academicTitle: "Thạc sĩ",
            specialization: "CNTT",
            now: DateTimeOffset.UtcNow,
            actor: "tester");

        act.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "LECTURER_FACULTY_REQUIRED");
    }

    [Fact]
    public void Student_ChangeStatus_Should_Require_Reason_And_Produce_Immutable_History()
    {
        var now = DateTimeOffset.UtcNow;
        var student = Student.Create(
            "HV480999",
            "Trần Văn Bình",
            new DateOnly(2006, 5, 10),
            Gender.Male,
            "Hà Nội",
            null,
            null,
            Guid.NewGuid(),
            StudentStatus.Studying,
            null,
            now,
            "pqlhv");

        var missingReasonAct = () => student.ChangeStatus(
            StudentStatus.OnLeave,
            new DateOnly(2026, 12, 17),
            "   ",
            now,
            "pqlhv");

        missingReasonAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "STUDENT_STATUS_REASON_REQUIRED");

        var history = student.ChangeStatus(
            StudentStatus.OnLeave,
            new DateOnly(2026, 12, 17),
            "Bảo lưu vì lý do sức khỏe",
            now,
            "pqlhv");

        student.Status.Should().Be(StudentStatus.OnLeave);
        history.PreviousStatus.Should().Be(StudentStatus.Studying);
        history.NewStatus.Should().Be(StudentStatus.OnLeave);
        history.Reason.Should().Be("Bảo lưu vì lý do sức khỏe");
    }

    [Fact]
    public void HomeroomAssignment_EnsureNoTimeOverlap_Should_Reject_Overlapping_Windows_And_Allow_Adjacent_Windows()
    {
        var classId = Guid.NewGuid();
        var t0 = new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.FromHours(7));
        var t1 = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(7));

        var first = HomeroomAssignment.Assign(classId, Guid.NewGuid(), t0, "pqlhv", "Đợt 1");
        first.EndAssignment(t1, "pqlhv", "Hết đợt 1");

        // Overlapping start before t1 must fail
        var overlapAct = () => HomeroomAssignment.EnsureNoTimeOverlap([first], t1.AddMinutes(-1));
        overlapAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "HOMEROOM_TIME_OVERLAP");

        // Starting exactly at t1 must succeed
        var sequentialAct = () => HomeroomAssignment.EnsureNoTimeOverlap([first], t1);
        sequentialAct.Should().NotThrow();
    }

    [Fact]
    public void SchoolClass_GenerateCode_Should_Produce_Distinct_Prefixes_For_Platoon_And_Custom()
    {
        var now = new DateTimeOffset(2026, 12, 17, 0, 0, 0, TimeSpan.FromHours(7));

        SchoolClass.GenerateCode(ClassType.Platoon, now, 3).Should().Be("B-26-003");
        SchoolClass.GenerateCode(ClassType.Custom, now, 7).Should().Be("GRP-26-007");
    }
}
