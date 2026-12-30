using FluentAssertions;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.IntegrationTests.Support;
using static QuanLyThi_ASET.IntegrationTests.Support.AccountAuthorizationFixture;

namespace QuanLyThi_ASET.IntegrationTests;

/// <summary>
/// Every data scope granted to or revoked from an account must be inside the officer's delegation (FR-IAM-004..006).
/// </summary>
public sealed class AccountScopeAuthorizationIntegrationTests(AccountAuthorizationFixture fixture)
    : IClassFixture<AccountAuthorizationFixture>
{
    private const string ScopeChangeForbidden = "DELEGATION_SCOPE_CHANGE_FORBIDDEN";
    private const string OwnRolesOrScopesForbidden = "ACCOUNT_CANNOT_CHANGE_OWN_ROLES_OR_SCOPES";

    // ----- Khoa -----

    [Fact]
    public async Task FacultyHead_Should_Not_Add_Another_Faculty_To_Own_Account()
    {
        var ownFaculty = Scope(DataScopeType.Faculty, fixture.FacultyId);
        var head = await fixture.CreateSignedInStaffAsync([SystemRoles.Faculty], ownFaculty);

        await ShouldBeRejectedAsync(
            head, head.UserId!.Value, [SystemRoles.Faculty],
            [ownFaculty, Scope(DataScopeType.Faculty, fixture.OtherFacultyId)],
            OwnRolesOrScopesForbidden);
    }

    [Fact]
    public async Task FacultyHead_Should_Not_Add_Another_Faculty_To_Lecturer()
    {
        var ownFaculty = Scope(DataScopeType.Faculty, fixture.FacultyId);
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer], ownFaculty);

        await ShouldBeRejectedAsync(
            fixture.FacultyHead, lecturer.Id, [SystemRoles.Lecturer],
            [ownFaculty, Scope(DataScopeType.Faculty, fixture.OtherFacultyId)],
            ScopeChangeForbidden);
    }

    [Fact]
    public async Task FacultyHead_Should_Not_Revoke_CourseOffering_Scope_Of_Lecturer()
    {
        var ownFaculty = Scope(DataScopeType.Faculty, fixture.FacultyId);
        var lecturer = await fixture.CreateStaffAsync(
            [SystemRoles.Lecturer], ownFaculty, Scope(DataScopeType.CourseOffering, Guid.NewGuid()));

        await ShouldBeRejectedAsync(
            fixture.FacultyHead, lecturer.Id, [SystemRoles.Lecturer], [ownFaculty], ScopeChangeForbidden);
    }

    [Fact]
    public async Task FacultyHead_Should_Not_Change_Faculty_Scope_Of_Colleague_Who_Is_Not_A_Lecturer()
    {
        var secondFacultyId = Guid.NewGuid();
        var firstFaculty = Scope(DataScopeType.Faculty, fixture.FacultyId);
        var secondFaculty = Scope(DataScopeType.Faculty, secondFacultyId);
        var head = await fixture.CreateSignedInStaffAsync([SystemRoles.Faculty], firstFaculty, secondFaculty);
        var colleague = await fixture.CreateStaffAsync([SystemRoles.Faculty], firstFaculty);

        await ShouldBeRejectedAsync(
            head, colleague.Id, [SystemRoles.Faculty], [firstFaculty, secondFaculty], ScopeChangeForbidden);
    }

    [Fact]
    public async Task FacultyHead_Should_Still_Move_Lecturer_Between_Own_Faculties()
    {
        var secondFacultyId = Guid.NewGuid();
        var firstFaculty = Scope(DataScopeType.Faculty, fixture.FacultyId);
        var secondFaculty = Scope(DataScopeType.Faculty, secondFacultyId);
        var head = await fixture.CreateSignedInStaffAsync([SystemRoles.Faculty], firstFaculty, secondFaculty);
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer], firstFaculty);

        await UpdateAsync(head, lecturer.Id, [SystemRoles.Lecturer], [secondFaculty]);

        (await fixture.GetActiveScopesAsync(lecturer.Id)).Should().Equal(secondFaculty);
    }

    [Theory]
    [InlineData(DataScopeType.Institution)]
    [InlineData(DataScopeType.Class)]
    [InlineData(DataScopeType.CourseOffering)]
    [InlineData(DataScopeType.SessionRoom)]
    [InlineData(DataScopeType.Self)]
    public async Task FacultyHead_Should_Not_Create_Lecturer_With_Extra_NonFaculty_Scope(DataScopeType extraScopeType)
    {
        var create = () => fixture.CreateAccountAsync(
            fixture.FacultyHead, AccountCategory.Staff, [SystemRoles.Lecturer],
            Scope(DataScopeType.Faculty, fixture.FacultyId), Scope(extraScopeType, Guid.NewGuid()));

        await create.Should().ThrowAsync<DomainException>()
            .Where(e => e.ErrorCode == "DELEGATION_FACULTY_SCOPE_EXCEEDED");
    }

    [Fact]
    public async Task FacultyHead_Should_Still_Create_Lecturer_In_Own_Faculty()
    {
        var ownFaculty = Scope(DataScopeType.Faculty, fixture.FacultyId);

        var lecturer = await fixture.CreateAccountAsync(
            fixture.FacultyHead, AccountCategory.Staff, [SystemRoles.Lecturer], ownFaculty);

        (await fixture.GetActiveScopesAsync(lecturer.Id)).Should().Equal(ownFaculty);
    }

    // ----- PQLHV -----

    [Theory]
    [InlineData(DataScopeType.Faculty)]
    [InlineData(DataScopeType.CourseOffering)]
    [InlineData(DataScopeType.SessionRoom)]
    public async Task StudentAffairs_Should_Not_Grant_NonClass_Scope_To_Homeroom_Teacher(DataScopeType scopeType)
    {
        var ownClass = Scope(DataScopeType.Class, Guid.NewGuid());
        var officer = await fixture.CreateStaffAsync([SystemRoles.HomeroomTeacher], ownClass);

        await ShouldBeRejectedAsync(
            fixture.StudentAffairs, officer.Id, [SystemRoles.HomeroomTeacher],
            [ownClass, Scope(scopeType, Guid.NewGuid())], ScopeChangeForbidden);
    }

    [Fact]
    public async Task StudentAffairs_Should_Not_Grant_Class_Scope_To_Staff_Without_Homeroom_Role()
    {
        var officer = await fixture.CreateStaffAsync([SystemRoles.Invigilator]);

        await ShouldBeRejectedAsync(
            fixture.StudentAffairs, officer.Id, [SystemRoles.Invigilator],
            [Scope(DataScopeType.Class, Guid.NewGuid())], ScopeChangeForbidden);
    }

    [Fact]
    public async Task StudentAffairs_Should_Not_Revoke_Scope_Of_AcademicAffairs()
    {
        var target = await fixture.CreateStaffAsync([SystemRoles.AcademicAffairs], Scope(DataScopeType.Institution));

        await ShouldBeRejectedAsync(
            fixture.StudentAffairs, target.Id, [SystemRoles.AcademicAffairs], [], ScopeChangeForbidden);
    }

    [Fact]
    public async Task StudentAffairs_Should_Not_Change_Scope_Of_Student_Account()
    {
        var student = await fixture.CreateStudentAsync(classId: Guid.NewGuid());

        await ShouldBeRejectedAsync(
            fixture.StudentAffairs, student.Id, [SystemRoles.Student],
            [Scope(DataScopeType.Class, Guid.NewGuid())], ScopeChangeForbidden);
    }

    [Fact]
    public async Task StudentAffairs_Should_Still_Grant_Homeroom_Role_With_Class_Scope()
    {
        var institution = Scope(DataScopeType.Institution);
        var assignedClass = Scope(DataScopeType.Class, Guid.NewGuid());
        var officer = await fixture.CreateStaffAsync([SystemRoles.Invigilator], institution);

        await UpdateAsync(
            fixture.StudentAffairs, officer.Id,
            [SystemRoles.Invigilator, SystemRoles.HomeroomTeacher], [institution, assignedClass]);

        (await fixture.GetRolesAsync(officer.Id)).Should().BeEquivalentTo(SystemRoles.Invigilator, SystemRoles.HomeroomTeacher);
        (await fixture.GetActiveScopesAsync(officer.Id)).Should().BeEquivalentTo([institution, assignedClass]);
    }

    [Fact]
    public async Task StudentAffairs_Should_Still_Revoke_Homeroom_Role_With_Class_Scope()
    {
        var institution = Scope(DataScopeType.Institution);
        var officer = await fixture.CreateStaffAsync(
            [SystemRoles.Invigilator, SystemRoles.HomeroomTeacher], institution, Scope(DataScopeType.Class, Guid.NewGuid()));

        await UpdateAsync(fixture.StudentAffairs, officer.Id, [SystemRoles.Invigilator], [institution]);

        (await fixture.GetRolesAsync(officer.Id)).Should().Equal(SystemRoles.Invigilator);
        (await fixture.GetActiveScopesAsync(officer.Id)).Should().Equal(institution);
    }

    // ----- QLĐT -----

    [Theory]
    [InlineData(AccountCategory.Technical)]
    [InlineData(AccountCategory.Staff)]
    public async Task AcademicAffairs_Should_Not_Revoke_Scope_Of_Admin(AccountCategory adminCategory)
    {
        var admin = await CreateAdminAsync(adminCategory);

        await ShouldBeRejectedAsync(
            fixture.AcademicAffairs, admin.Id, [SystemRoles.SystemAdmin], [], ScopeChangeForbidden);
    }

    [Theory]
    [InlineData(AccountCategory.Technical)]
    [InlineData(AccountCategory.Staff)]
    public async Task AcademicAffairs_Should_Not_Grant_SessionRoom_Scope_To_Admin(AccountCategory adminCategory)
    {
        var admin = await CreateAdminAsync(adminCategory);

        await ShouldBeRejectedAsync(
            fixture.AcademicAffairs, admin.Id, [SystemRoles.SystemAdmin, SystemRoles.Invigilator],
            [Scope(DataScopeType.Institution), Scope(DataScopeType.SessionRoom, Guid.NewGuid())], ScopeChangeForbidden);
    }

    [Theory]
    [InlineData(DataScopeType.Faculty)]
    [InlineData(DataScopeType.Class)]
    public async Task AcademicAffairs_Should_Not_Grant_NonSessionRoom_Scope_To_Invigilator(DataScopeType scopeType)
    {
        var officer = await fixture.CreateStaffAsync([SystemRoles.Invigilator]);

        await ShouldBeRejectedAsync(
            fixture.AcademicAffairs, officer.Id, [SystemRoles.Invigilator],
            [Scope(scopeType, Guid.NewGuid())], ScopeChangeForbidden);
    }

    [Fact]
    public async Task AcademicAffairs_Should_Still_Grant_Invigilator_Role_With_SessionRoom_Scope()
    {
        var faculty = Scope(DataScopeType.Faculty, fixture.FacultyId);
        var room = Scope(DataScopeType.SessionRoom, Guid.NewGuid());
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer], faculty);

        await UpdateAsync(
            fixture.AcademicAffairs, lecturer.Id,
            [SystemRoles.Lecturer, SystemRoles.Invigilator], [faculty, room]);

        (await fixture.GetRolesAsync(lecturer.Id)).Should().BeEquivalentTo(SystemRoles.Lecturer, SystemRoles.Invigilator);
        (await fixture.GetActiveScopesAsync(lecturer.Id)).Should().BeEquivalentTo([faculty, room]);
    }

    // ----- Shared rules -----

    [Theory]
    [InlineData(SystemRoles.StudentAffairs, SystemRoles.HomeroomTeacher, DataScopeType.Class)]
    [InlineData(SystemRoles.AcademicAffairs, SystemRoles.Invigilator, DataScopeType.SessionRoom)]
    public async Task Officer_Should_Not_Delegate_To_Own_Account(string officerRole, string delegatedRole, DataScopeType scopeType)
    {
        var institution = Scope(DataScopeType.Institution);
        var officer = await fixture.CreateSignedInStaffAsync([officerRole], institution);

        await ShouldBeRejectedAsync(
            officer, officer.UserId!.Value, [officerRole, delegatedRole],
            [institution, Scope(scopeType, Guid.NewGuid())], OwnRolesOrScopesForbidden);
    }

    [Fact]
    public async Task SystemAdmin_Should_Still_Replace_Any_Scope_Of_Staff()
    {
        var replacement = Scope(DataScopeType.CourseOffering, Guid.NewGuid());
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer], Scope(DataScopeType.Faculty, fixture.FacultyId));

        await UpdateAsync(fixture.SystemAdmin, lecturer.Id, [SystemRoles.Lecturer], [replacement]);

        (await fixture.GetActiveScopesAsync(lecturer.Id)).Should().Equal(replacement);
    }

    private Task<TestAccount> CreateAdminAsync(AccountCategory category)
        => fixture.CreateAccountAsync(
            fixture.SystemAdmin, category, [SystemRoles.SystemAdmin], Scope(DataScopeType.Institution));

    private Task UpdateAsync(
        AuthenticationOutcomeDto actor,
        Guid targetId,
        IReadOnlyList<string> roles,
        IReadOnlyList<ScopeAssignmentSpec> scopes)
        => fixture.SendAsync(actor, new UpdateUserRolesAndScopesCommand(targetId, roles, scopes, "Kiểm thử thẩm quyền"));

    private async Task ShouldBeRejectedAsync(
        AuthenticationOutcomeDto actor,
        Guid targetId,
        IReadOnlyList<string> roles,
        IReadOnlyList<ScopeAssignmentSpec> scopes,
        string expectedErrorCode)
    {
        var rolesBefore = await fixture.GetRolesAsync(targetId);
        var scopesBefore = await fixture.GetActiveScopesAsync(targetId);

        var update = () => UpdateAsync(actor, targetId, roles, scopes);

        await update.Should().ThrowAsync<DomainException>().Where(e => e.ErrorCode == expectedErrorCode);
        (await fixture.GetRolesAsync(targetId)).Should().BeEquivalentTo(rolesBefore);
        (await fixture.GetActiveScopesAsync(targetId)).Should().BeEquivalentTo(scopesBefore);
    }
}
