using FluentAssertions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.IntegrationTests.Support;
using static QuanLyThi_ASET.IntegrationTests.Support.AccountAuthorizationFixture;

namespace QuanLyThi_ASET.IntegrationTests;

/// <summary>
/// Who may read student profiles (04_RBAC_PERMISSION_MATRIX.md, "Quản lý học viên"): a student only their own,
/// a homeroom teacher the assigned classes, a lecturer the students they teach.
/// </summary>
public sealed class StudentProfileReadScopeIntegrationTests(AccountAuthorizationFixture fixture)
    : IClassFixture<AccountAuthorizationFixture>, IAsyncLifetime
{
    private static int _codeCounter;

    private Guid _classId;
    private Guid _studentId;
    private Guid _classmateId;
    private Guid _outsiderId;
    private AuthenticationOutcomeDto _student = null!;

    public async Task InitializeAsync()
    {
        _classId = await CreateClassAsync(ClassType.Platoon);
        var otherClassId = await CreateClassAsync(ClassType.Platoon);

        var account = await fixture.CreateStudentAsync(_classId);
        _studentId = await CreateProfileAsync(_classId, account.Id);
        _classmateId = await CreateProfileAsync(_classId);
        _outsiderId = await CreateProfileAsync(otherClassId);
        _student = await fixture.LoginAsync(account.UserName);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ----- Học viên -----

    [Fact]
    public async Task Student_Should_List_Only_Own_Profile()
    {
        (await ListVisibleStudentIdsAsync(_student)).Should().Equal(_studentId);
    }

    [Fact]
    public async Task Student_Should_Not_Open_Classmate_Profile()
    {
        var open = () => fixture.SendAsync(_student, new GetStudentDetailQuery(_classmateId));

        await open.Should().ThrowAsync<ForbiddenAccessException>();
    }

    [Fact]
    public async Task Student_Should_Still_Open_Own_Profile()
    {
        var detail = await fixture.SendAsync(_student, new GetStudentDetailQuery(_studentId));

        detail.Profile.Id.Should().Be(_studentId);
    }

    [Fact]
    public async Task Student_Account_Without_Linked_Profile_Should_List_Nothing()
    {
        var account = await fixture.CreateStudentAsync(_classId);

        (await ListVisibleStudentIdsAsync(await fixture.LoginAsync(account.UserName))).Should().BeEmpty();
    }

    // ----- Chủ nhiệm -----

    [Fact]
    public async Task HomeroomTeacher_Should_Still_See_Whole_Assigned_Class()
    {
        var homeroom = await fixture.CreateSignedInStaffAsync(
            [SystemRoles.HomeroomTeacher], Scope(DataScopeType.Class, _classId));

        (await ListVisibleStudentIdsAsync(homeroom)).Should().BeEquivalentTo([_studentId, _classmateId]);
        (await fixture.SendAsync(homeroom, new GetStudentDetailQuery(_classmateId))).Profile.Id.Should().Be(_classmateId);
    }

    [Fact]
    public async Task HomeroomTeacher_Of_Custom_Class_Should_Still_See_Its_Members()
    {
        var customClassId = await CreateClassAsync(ClassType.Custom);
        await fixture.SendAsync(fixture.StudentAffairs, new AddStudentToCustomClassCommand(customClassId, _classmateId, null));
        await fixture.SendAsync(fixture.StudentAffairs, new AddStudentToCustomClassCommand(customClassId, _outsiderId, null));
        var homeroom = await fixture.CreateSignedInStaffAsync(
            [SystemRoles.HomeroomTeacher], Scope(DataScopeType.Class, customClassId));

        (await ListVisibleStudentIdsAsync(homeroom)).Should().BeEquivalentTo([_classmateId, _outsiderId]);
    }

    // ----- Giảng viên -----

    [Fact]
    public async Task Lecturer_Should_Still_See_Only_Taught_Students()
    {
        var lecturer = await SignInLecturerTeachingAsync(_classId);

        (await ListVisibleStudentIdsAsync(lecturer)).Should().BeEquivalentTo([_studentId, _classmateId]);
    }

    [Fact]
    public async Task Lecturer_With_Class_Scope_But_Without_Homeroom_Role_Should_Not_See_The_Class()
    {
        var lecturer = await fixture.CreateSignedInStaffAsync(
            [SystemRoles.Lecturer], Scope(DataScopeType.Class, _classId));

        (await ListVisibleStudentIdsAsync(lecturer)).Should().BeEmpty();
    }

    // ----- Helpers -----

    private async Task<IReadOnlyList<Guid>> ListVisibleStudentIdsAsync(AuthenticationOutcomeDto actor)
        => (await fixture.SendAsync(actor, new GetStudentsPagedQuery { PageSize = 200 })).Items.Select(s => s.Id).ToList();

    private Task<Guid> CreateClassAsync(ClassType type)
    {
        var code = NextCode("LOP");
        return fixture.SendAsync(fixture.StudentAffairs, new CreateClassCommand(code, $"Lớp {code}", type, null, null));
    }

    private Task<Guid> CreateProfileAsync(Guid platoonId, Guid? accountId = null)
        => fixture.SendAsync(fixture.StudentAffairs, new CreateStudentCommand(
            NextCode("HV"), "Trần Văn Học", new DateOnly(2006, 1, 15), Gender.Male, "Hà Nội", null, null, platoonId, accountId));

    private async Task<AuthenticationOutcomeDto> SignInLecturerTeachingAsync(Guid classId)
    {
        var academicAffairs = fixture.AcademicAffairs;
        var facultyId = await fixture.SendAsync(academicAffairs, new CreateFacultyCommand(NextCode("K"), "Khoa giảng dạy", null));
        var account = await fixture.CreateStaffAsync([SystemRoles.Lecturer], Scope(DataScopeType.Faculty, facultyId));
        var lecturerId = await fixture.SendAsync(academicAffairs, new CreateLecturerCommand(
            NextCode("GV"), "Nguyễn Văn Giảng", Gender.Male, null, null, null, facultyId, null, null, null, account.Id));

        var yearId = await fixture.SendAsync(academicAffairs, new CreateAcademicYearCommand(
            NextCode("NH"), "Năm học 2026 - 2027", new DateOnly(2026, 8, 15), new DateOnly(2027, 7, 31), IsCurrent: true));
        var semesterId = await fixture.SendAsync(academicAffairs, new CreateSemesterCommand(
            yearId, NextCode("HK"), "Học kỳ 1", 1, new DateOnly(2026, 8, 20), new DateOnly(2027, 1, 15), IsCurrent: true));
        var subjectId = await fixture.SendAsync(academicAffairs, new CreateSubjectCommand(
            NextCode("MH"), "Môn học kiểm thử", facultyId, DefaultHasPractice: false, null));
        await fixture.SendAsync(academicAffairs, new OpenCourseOfferingCommand(
            NextCode("HP"), semesterId, subjectId, classId, lecturerId, []));

        return await fixture.LoginAsync(account.UserName);
    }

    private static string NextCode(string prefix) => $"{prefix}-{Interlocked.Increment(ref _codeCounter):D3}";
}
