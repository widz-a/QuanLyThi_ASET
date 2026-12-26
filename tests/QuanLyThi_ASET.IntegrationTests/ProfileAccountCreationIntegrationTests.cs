using FluentAssertions;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.IntegrationTests.Support;
using static QuanLyThi_ASET.IntegrationTests.Support.AccountAuthorizationFixture;

namespace QuanLyThi_ASET.IntegrationTests;

/// <summary>
/// Creating an account from an existing profile also grants the scopes the profile already implies. Those are not
/// a request of the officer, so they must neither block the creation nor widen what the officer may ask for.
/// </summary>
public sealed class ProfileAccountCreationIntegrationTests(AccountAuthorizationFixture fixture)
    : IClassFixture<AccountAuthorizationFixture>, IAsyncLifetime
{
    private static int _codeCounter;

    private Guid _facultyId;
    private AuthenticationOutcomeDto _facultyHead = null!;

    public async Task InitializeAsync()
    {
        _facultyId = await fixture.SendAsync(fixture.AcademicAffairs, new CreateFacultyCommand(NextCode("K"), "Khoa giảng dạy", null));
        _facultyHead = await fixture.CreateSignedInStaffAsync([SystemRoles.Faculty], Scope(DataScopeType.Faculty, _facultyId));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task FacultyHead_Should_Create_Account_For_Lecturer_Already_Assigned_To_A_Course_Offering()
    {
        var (staffId, offeringId) = await CreateTeachingLecturerAsync();

        var accountId = await CreateLecturerAccountAsync(staffId, Scope(DataScopeType.Faculty, _facultyId));

        (await fixture.GetActiveScopesAsync(accountId)).Select(s => (s.ScopeType, s.TargetEntityId)).Should().BeEquivalentTo(
            [(DataScopeType.Faculty, (Guid?)_facultyId), (DataScopeType.CourseOffering, (Guid?)offeringId)]);
    }

    [Fact]
    public async Task FacultyHead_Should_Not_Request_A_Course_Offering_Scope_For_A_Profile()
    {
        var (staffId, _) = await CreateTeachingLecturerAsync();

        var create = () => CreateLecturerAccountAsync(
            staffId, Scope(DataScopeType.Faculty, _facultyId), Scope(DataScopeType.CourseOffering, Guid.NewGuid()));

        await create.Should().ThrowAsync<DomainException>().Where(e => e.ErrorCode == "DELEGATION_FACULTY_SCOPE_EXCEEDED");
    }

    [Fact]
    public async Task HomeroomTeacher_Should_Not_Create_Account_For_Student_Of_Another_Class_By_Sending_Own_Class()
    {
        var ownClassId = await CreateClassAsync();
        var studentId = await fixture.SendAsync(fixture.StudentAffairs, new CreateStudentCommand(
            NextCode("HV"), "Trần Văn Học", new DateOnly(2006, 1, 15), Gender.Male, "Hà Nội", null, null, await CreateClassAsync()));
        var homeroomTeacher = await fixture.CreateSignedInStaffAsync(
            [SystemRoles.HomeroomTeacher], Scope(DataScopeType.Class, ownClassId));

        var create = () => fixture.SendAsync(homeroomTeacher, new CreateUserAccountCommand(
            NextCode("hv"), string.Empty, null, null, InitialPassword, AccountCategory.Student, null, null, null, null,
            [SystemRoles.Student], [Scope(DataScopeType.Class, ownClassId)], LinkedStudentId: studentId));

        await create.Should().ThrowAsync<DomainException>().Where(e => e.ErrorCode == "DELEGATION_HOMEROOM_OUT_OF_SCOPE");
    }

    // ----- Helpers -----

    private Task<Guid> CreateLecturerAccountAsync(Guid staffId, params ScopeAssignmentSpec[] scopes)
        => fixture.SendAsync(_facultyHead, new CreateUserAccountCommand(
            NextCode("gv"), string.Empty, null, null, InitialPassword, AccountCategory.Staff, null, null, null, null,
            [SystemRoles.Lecturer], scopes, LinkedStaffId: staffId));

    private async Task<(Guid StaffId, Guid OfferingId)> CreateTeachingLecturerAsync()
    {
        var academicAffairs = fixture.AcademicAffairs;
        var staffCode = NextCode("GV");
        var lecturerId = await fixture.SendAsync(academicAffairs, new CreateLecturerCommand(
            staffCode, "Nguyễn Văn Giảng", Gender.Male, null, null, null, _facultyId, null, null, null, null));

        var yearId = await fixture.SendAsync(academicAffairs, new CreateAcademicYearCommand(
            NextCode("NH"), "Năm học 2026 - 2027", new DateOnly(2026, 8, 15), new DateOnly(2027, 7, 31), IsCurrent: true));
        var semesterId = await fixture.SendAsync(academicAffairs, new CreateSemesterCommand(
            yearId, NextCode("HK"), "Học kỳ 1", 1, new DateOnly(2026, 8, 20), new DateOnly(2027, 1, 15), IsCurrent: true));
        var subjectId = await fixture.SendAsync(academicAffairs, new CreateSubjectCommand(
            NextCode("MH"), "Môn học kiểm thử", _facultyId, DefaultHasPractice: false, null));
        var offeringId = await fixture.SendAsync(academicAffairs, new OpenCourseOfferingCommand(
            NextCode("HP"), semesterId, subjectId, await CreateClassAsync(), lecturerId, []));

        var lookups = await fixture.SendAsync(_facultyHead, new GetAccountManagementLookupsQuery());
        return (lookups.UnlinkedStaff.Single(s => s.StaffCode == staffCode).StaffId, offeringId);
    }

    private Task<Guid> CreateClassAsync()
    {
        var code = NextCode("LOP");
        return fixture.SendAsync(fixture.StudentAffairs, new CreateClassCommand(code, $"Lớp {code}", ClassType.Platoon, null, null));
    }

    private static string NextCode(string prefix) => $"{prefix}-{Interlocked.Increment(ref _codeCounter):D3}";
}
