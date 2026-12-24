using FluentAssertions;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.IntegrationTests.Support;
using static QuanLyThi_ASET.IntegrationTests.Support.AccountAuthorizationFixture;

namespace QuanLyThi_ASET.IntegrationTests;

/// <summary>
/// The "Vai trò/Scope" form must only change what the officer edits and leave every other active scope in place.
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

    [Fact]
    public async Task Adding_A_Scope_Should_Not_Replace_Existing_Scopes()
    {
        var institution = Scope(DataScopeType.Institution);
        var classId = Guid.NewGuid();
        var officer = await fixture.CreateStaffAsync([SystemRoles.Invigilator], institution);

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.StudentAffairs);
        await page.OpenRolesFormAsync(officer.UserName);
        await page.SelectRolesAsync(SystemRoles.Invigilator, SystemRoles.HomeroomTeacher);
        await page.FillNewScopeAsync(DataScopeType.Class, classId, "Trung đội B1-D48");
        await page.SubmitAsync("Phân công chủ nhiệm");

        page.Error.Should().BeNull();
        (await fixture.GetActiveScopesAsync(officer.Id)).Should().BeEquivalentTo(
            [institution, new ScopeAssignmentSpec(DataScopeType.Class, classId, null, "Trung đội B1-D48")]);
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
        await page.ToggleScopeRemovalAsync("Học phần đã kết thúc");
        await page.SubmitAsync("Kết thúc học phần");

        page.Error.Should().BeNull();
        (await fixture.GetActiveScopesAsync(lecturer.Id)).Should().BeEquivalentTo([faculty, currentCourse]);
    }

    [Fact]
    public async Task New_Scope_Without_A_Type_Should_Be_Reported_Instead_Of_Silently_Dropped()
    {
        var faculty = Scope(DataScopeType.Faculty, fixture.FacultyId);
        var lecturer = await fixture.CreateStaffAsync([SystemRoles.Lecturer], faculty);

        await using var page = await AccountManagementPageDriver.OpenAsync(fixture.Provider, fixture.SystemAdmin);
        await page.OpenRolesFormAsync(lecturer.UserName);
        await page.FillNewScopeAsync(type: null, Guid.NewGuid(), "Quên chọn loại phạm vi");
        await page.SelectRolesAsync(SystemRoles.Lecturer, SystemRoles.Invigilator);
        await page.SubmitAsync("Bổ sung phạm vi");

        page.Error.Should().NotBeNull();
        (await fixture.GetRolesAsync(lecturer.Id)).Should().Equal(SystemRoles.Lecturer);
    }
}
