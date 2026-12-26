using FluentAssertions;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.IntegrationTests.Support;
using static QuanLyThi_ASET.IntegrationTests.Support.AccountAuthorizationFixture;

namespace QuanLyThi_ASET.IntegrationTests;

/// <summary>
/// The "Phân quyền" form must only change what the officer edits and leave every other active scope in place.
/// </summary>
public sealed class AccountRoleScopeFormIntegrationTests(AccountAuthorizationFixture fixture)
    : IClassFixture<AccountAuthorizationFixture>
{
    [Fact]
    public async Task Adding_A_Role_Should_Keep_Both_Scopes_Of_A_Lecturer()
    {
        var faculty = Scope(DataScopeType.Faculty, fixture.FacultyId);
        var courseOffering = Scope(DataScopeType.CourseOffering, Guid.NewGuid());
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer], faculty, courseOffering);

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.AcademicAffairs);
        await page.OpenRolesFormAsync(lecturer.UserName);
        await page.SelectRolesAsync(SystemRoles.Lecturer, SystemRoles.Invigilator);
        await page.SubmitAsync("Phân công coi thi");

        page.Error.Should().BeNull();
        (await fixture.GetRolesAsync(lecturer.Id)).Should().BeEquivalentTo(SystemRoles.Lecturer, SystemRoles.Invigilator);
        (await fixture.GetActiveScopesAsync(lecturer.Id)).Should().BeEquivalentTo([faculty, courseOffering]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Adding_A_Scope_Should_Not_Replace_Existing_Scopes(bool addToListBeforeSaving)
    {
        var institution = Scope(DataScopeType.Institution);
        var classCode = $"LOP-{Guid.NewGuid():N}"[..12];
        var classId = await fixture.SendAsync(fixture.StudentAffairs, new CreateClassCommand(
            classCode, "Trung đội B1-D48", ClassType.Platoon, null, null));
        var officer = await fixture.CreateStaffAsync([SystemRoles.Invigilator], institution);

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.StudentAffairs);
        await page.OpenRolesFormAsync(officer.UserName);
        await page.SelectRolesAsync(SystemRoles.Invigilator, SystemRoles.HomeroomTeacher);
        await page.PickNewScopeAsync(DataScopeType.Class, classId);
        if (addToListBeforeSaving)
        {
            await page.AddPickedScopeAsync();
        }

        await page.SubmitAsync("Phân công chủ nhiệm");

        page.Error.Should().BeNull();
        (await fixture.GetActiveScopesAsync(officer.Id)).Should().BeEquivalentTo(
            [institution, new ScopeAssignmentSpec(DataScopeType.Class, classId, classCode.ToUpperInvariant(), "Trung đội B1-D48")]);
    }

    [Fact]
    public async Task Removing_One_Scope_Should_Keep_The_Others()
    {
        var faculty = Scope(DataScopeType.Faculty, fixture.FacultyId);
        var finishedCourse = Scope(DataScopeType.CourseOffering, Guid.NewGuid()) with { TargetDisplayName = "Học phần đã kết thúc" };
        var currentCourse = Scope(DataScopeType.CourseOffering, Guid.NewGuid()) with { TargetDisplayName = "Học phần đang dạy" };
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer], faculty, finishedCourse, currentCourse);

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.SystemAdmin);
        await page.OpenRolesFormAsync(lecturer.UserName);
        await page.RemoveScopeAsync("Học phần đã kết thúc");
        await page.SubmitAsync("Kết thúc học phần");

        page.Error.Should().BeNull();
        (await fixture.GetActiveScopesAsync(lecturer.Id)).Should().BeEquivalentTo([faculty, currentCourse]);
    }

    [Fact]
    public async Task Adding_A_Scope_Without_A_Target_Should_Be_Reported()
    {
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer], Scope(DataScopeType.Faculty, fixture.FacultyId));

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.SystemAdmin);
        await page.OpenRolesFormAsync(lecturer.UserName);
        await page.AddPickedScopeAsync();

        page.Error!.ErrorCode.Should().Be("SCOPE_TARGET_REQUIRED");
    }

    // ----- Accounts left without any scope -----

    [Theory]
    [InlineData(SystemRoles.StudentAffairs, SystemRoles.HomeroomTeacher)]
    [InlineData(SystemRoles.AcademicAffairs, SystemRoles.Invigilator)]
    public async Task Delegated_Officer_Should_Assign_Their_Role_To_An_Account_Without_Scopes(string actorRole, string assignedRole)
    {
        var actor = actorRole == SystemRoles.StudentAffairs ? fixture.StudentAffairs : fixture.AcademicAffairs;
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer]);

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, actor);
        await page.OpenRolesFormAsync(lecturer.UserName);
        await page.SelectRolesAsync(SystemRoles.Lecturer, assignedRole);
        await page.SubmitAsync("Phân công nhiệm vụ");

        page.Error.Should().BeNull();
        (await fixture.GetRolesAsync(lecturer.Id)).Should().BeEquivalentTo(SystemRoles.Lecturer, assignedRole);
        (await fixture.GetActiveScopesAsync(lecturer.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task FacultyHead_Should_Remove_The_Last_Scope_Of_Own_Lecturer()
    {
        var faculty = Scope(DataScopeType.Faculty, fixture.FacultyId) with { TargetDisplayName = "Khoa phụ trách" };
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer], faculty);

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.FacultyHead);
        await page.OpenRolesFormAsync(lecturer.UserName);
        await page.RemoveScopeAsync("Khoa phụ trách");
        await page.SubmitAsync("Rời khoa");

        page.Error.Should().BeNull();
        (await fixture.GetActiveScopesAsync(lecturer.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task StaffAccountManager_Should_Save_A_Staff_Account_Without_Scopes()
    {
        var officer = await fixture.CreateStaffAsync([SystemRoles.AcademicAffairs]);

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.SystemAdmin);
        await page.OpenRolesFormAsync(officer.UserName);
        await page.SubmitAsync("Rà soát phạm vi");

        page.Error.Should().BeNull();
        (await fixture.GetActiveScopesAsync(officer.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task StaffAccountManager_Should_Remove_The_Last_Scope()
    {
        var officer = await fixture.CreateStaffAsync([SystemRoles.Invigilator], Scope(DataScopeType.Institution));

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.SystemAdmin);
        await page.OpenRolesFormAsync(officer.UserName);
        await page.RemoveScopeAsync("Toàn Học viện");
        await page.SubmitAsync("Thu hồi phạm vi");

        page.Error.Should().BeNull();
        (await fixture.GetActiveScopesAsync(officer.Id)).Should().BeEmpty();
    }

    [Fact]
    public async Task StaffAccountManager_Should_Grant_Institution_Scope_When_Chosen()
    {
        var officer = await fixture.CreateStaffAsync([SystemRoles.AcademicAffairs]);

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.SystemAdmin);
        await page.OpenRolesFormAsync(officer.UserName);
        await page.PickNewScopeAsync(DataScopeType.Institution);
        await page.AddPickedScopeAsync();
        await page.SubmitAsync("Giao phạm vi toàn trường");

        page.Error.Should().BeNull();
        (await fixture.GetActiveScopesAsync(officer.Id)).Should().ContainSingle()
            .Which.ScopeType.Should().Be(DataScopeType.Institution);
    }

    [Theory]
    [InlineData(SystemRoles.Invigilator)]
    [InlineData(SystemRoles.AcademicAffairs)]
    public async Task New_Staff_Account_Should_Not_Receive_A_Scope_Nobody_Chose(string role)
    {
        var userName = $"can_bo_{Guid.NewGuid():N}"[..20];

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.SystemAdmin);
        await page.CreateManualStaffAccountAsync(userName, "Cán bộ chưa giao phạm vi", role);

        page.Error.Should().BeNull();
        var accountId = await fixture.GetAccountIdAsync(userName);
        (await fixture.GetRolesAsync(accountId)).Should().Equal(role);
        (await fixture.GetActiveScopesAsync(accountId)).Should().BeEmpty();
    }
}
