using FluentAssertions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.IntegrationTests.Support;
using static QuanLyThi_ASET.IntegrationTests.Support.AccountAuthorizationFixture;

namespace QuanLyThi_ASET.IntegrationTests;

/// <summary>
/// Password reset and enable/disable must follow management authority, not account-list visibility (FR-IAM-004..006, FR-IAM-009).
/// </summary>
public sealed class AccountCredentialAuthorizationIntegrationTests(AccountAuthorizationFixture fixture)
    : IClassFixture<AccountAuthorizationFixture>
{
    private const string NewPassword = "MatKhauMoi@456";

    [Theory]
    [InlineData(SystemRoles.AcademicAffairs)]
    [InlineData(SystemRoles.BoardOfDirectors)]
    public async Task StudentAffairs_Should_See_But_Not_Reset_Password_Of_Staff(string targetRole)
    {
        var target = await fixture.CreateStaffAsync([targetRole], Scope(DataScopeType.Institution));
        var visible = await fixture.SendAsync(fixture.StudentAffairs, new GetAccountsPagedQuery { PageSize = 200 });
        visible.Items.Select(x => x.Id).Should().Contain(target.Id, "the account list keeps its current visibility");

        var reset = () => ResetPasswordAsync(fixture.StudentAffairs, target);

        await reset.Should().ThrowAsync<ForbiddenAccessException>();
        await fixture.LoginAsync(target.UserName);
    }

    [Theory]
    [InlineData(SystemRoles.AcademicAffairs)]
    [InlineData(SystemRoles.BoardOfDirectors)]
    public async Task StudentAffairs_Should_Not_Disable_Staff(string targetRole)
    {
        var target = await fixture.CreateStaffAsync([targetRole], Scope(DataScopeType.Institution));

        var disable = () => ChangeStatusAsync(fixture.StudentAffairs, target, AccountStatus.Disabled);

        await disable.Should().ThrowAsync<ForbiddenAccessException>();
        (await fixture.GetStatusAsync(target.Id)).Should().Be(AccountStatus.Active);
    }

    [Fact]
    public async Task StudentAffairs_Should_Not_Reactivate_Staff()
    {
        var target = await fixture.CreateStaffAsync([SystemRoles.AcademicAffairs], Scope(DataScopeType.Institution));
        await ChangeStatusAsync(fixture.SystemAdmin, target, AccountStatus.Disabled);

        var reactivate = () => ChangeStatusAsync(fixture.StudentAffairs, target, AccountStatus.Active);

        await reactivate.Should().ThrowAsync<ForbiddenAccessException>();
        (await fixture.GetStatusAsync(target.Id)).Should().Be(AccountStatus.Disabled);
    }

    [Fact]
    public async Task StudentAffairs_Should_Still_Manage_Student_Accounts()
    {
        var student = await fixture.CreateStudentAsync(classId: Guid.NewGuid());

        await ResetPasswordAsync(fixture.StudentAffairs, student);
        await fixture.LoginAsync(student.UserName, NewPassword);

        await ChangeStatusAsync(fixture.StudentAffairs, student, AccountStatus.Disabled);
        (await fixture.GetStatusAsync(student.Id)).Should().Be(AccountStatus.Disabled);
    }

    [Fact]
    public async Task HomeroomTeacher_Should_Still_Reset_Password_Of_Student_In_Assigned_Class()
    {
        var classId = Guid.NewGuid();
        var homeroom = await fixture.CreateSignedInStaffAsync([SystemRoles.HomeroomTeacher], Scope(DataScopeType.Class, classId));
        var student = await fixture.CreateStudentAsync(classId);

        await ResetPasswordAsync(homeroom, student);

        await fixture.LoginAsync(student.UserName, NewPassword);
    }

    [Theory]
    [InlineData(SystemRoles.Faculty)]
    [InlineData(SystemRoles.Lecturer, SystemRoles.AcademicAffairs)]
    [InlineData(SystemRoles.Lecturer, SystemRoles.Invigilator)]
    public async Task FacultyHead_Should_Not_Reset_Password_Of_Colleague_Who_Is_Not_Only_A_Lecturer(params string[] targetRoles)
    {
        var target = await fixture.CreateStaffAsync(targetRoles, Scope(DataScopeType.Faculty, fixture.FacultyId));

        var reset = () => ResetPasswordAsync(fixture.FacultyHead, target);

        await reset.Should().ThrowAsync<ForbiddenAccessException>();
        await fixture.LoginAsync(target.UserName);
    }

    [Fact]
    public async Task FacultyHead_Should_Not_Disable_Another_Faculty_Head()
    {
        var target = await fixture.CreateStaffAsync([SystemRoles.Faculty], Scope(DataScopeType.Faculty, fixture.FacultyId));

        var disable = () => ChangeStatusAsync(fixture.FacultyHead, target, AccountStatus.Disabled);

        await disable.Should().ThrowAsync<ForbiddenAccessException>();
        (await fixture.GetStatusAsync(target.Id)).Should().Be(AccountStatus.Active);
    }

    [Fact]
    public async Task FacultyHead_Should_Not_Reset_Password_Of_Lecturer_Who_Also_Belongs_To_Another_Faculty()
    {
        var target = await fixture.CreateStaffAsync(
            [SystemRoles.Lecturer],
            Scope(DataScopeType.Faculty, fixture.FacultyId),
            Scope(DataScopeType.Faculty, fixture.OtherFacultyId));

        var reset = () => ResetPasswordAsync(fixture.FacultyHead, target);

        await reset.Should().ThrowAsync<ForbiddenAccessException>();
        await fixture.LoginAsync(target.UserName);
    }

    [Fact]
    public async Task FacultyHead_Should_Still_Manage_Lecturer_Of_Own_Faculty()
    {
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer], Scope(DataScopeType.Faculty, fixture.FacultyId));

        await ResetPasswordAsync(fixture.FacultyHead, lecturer);
        await fixture.LoginAsync(lecturer.UserName, NewPassword);

        await ChangeStatusAsync(fixture.FacultyHead, lecturer, AccountStatus.Disabled);
        (await fixture.GetStatusAsync(lecturer.Id)).Should().Be(AccountStatus.Disabled);
    }

    [Fact]
    public async Task StaffManager_Without_ManageRoles_Should_Not_Reset_Password_Of_Admin()
    {
        var staffManager = await SignInStaffManagerWithoutManageRolesAsync();
        var admin = await fixture.CreateAccountAsync(
            fixture.SystemAdmin, AccountCategory.Technical, [SystemRoles.SystemAdmin], Scope(DataScopeType.Institution));

        var reset = () => ResetPasswordAsync(staffManager, admin);

        await reset.Should().ThrowAsync<ForbiddenAccessException>();
        await fixture.LoginAsync(admin.UserName);
    }

    [Fact]
    public async Task StaffManager_Without_ManageRoles_Should_Still_Reset_Password_Of_Other_Staff()
    {
        var staffManager = await SignInStaffManagerWithoutManageRolesAsync();
        var target = await fixture.CreateStaffAsync([SystemRoles.AcademicAffairs], Scope(DataScopeType.Institution));

        await ResetPasswordAsync(staffManager, target);

        await fixture.LoginAsync(target.UserName, NewPassword);
    }

    private Task ResetPasswordAsync(AuthenticationOutcomeDto actor, TestAccount target)
        => fixture.SendAsync(actor, new ResetUserPasswordByAuthorityCommand(target.Id, NewPassword, "Kiểm thử thẩm quyền"));

    private Task ChangeStatusAsync(AuthenticationOutcomeDto actor, TestAccount target, AccountStatus status)
        => fixture.SendAsync(actor, new ChangeAccountStatusCommand(target.Id, status, "Kiểm thử thẩm quyền"));

    private async Task<AuthenticationOutcomeDto> SignInStaffManagerWithoutManageRolesAsync()
    {
        await fixture.SendAsync(fixture.SystemAdmin, new UpdateRolePermissionsCommand(
            SystemRoles.BoardOfDirectors,
            [.. PermissionCatalog.GetDefaultPermissionsForRole(SystemRoles.BoardOfDirectors), PermissionCatalog.Identity.ManageStaffAccounts],
            "Ủy quyền quản lý tài khoản nhân sự"));

        return await fixture.CreateSignedInStaffAsync([SystemRoles.BoardOfDirectors], Scope(DataScopeType.Institution));
    }
}
