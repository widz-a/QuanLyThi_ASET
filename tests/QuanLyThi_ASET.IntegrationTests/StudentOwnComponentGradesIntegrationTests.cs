using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Application.Features.Grade;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.IntegrationTests.Support;
using static QuanLyThi_ASET.IntegrationTests.Support.AccountAuthorizationFixture;

namespace QuanLyThi_ASET.IntegrationTests;

/// <summary>
/// A student account reads the confirmed component grades of the student profile it is linked to (FR-GR-022).
/// </summary>
public sealed class StudentOwnComponentGradesIntegrationTests(AccountAuthorizationFixture fixture)
    : IClassFixture<AccountAuthorizationFixture>
{
    private const decimal OwnAverage = 8.5m;
    private const decimal ClassmateAverage = 6.0m;

    private static int _codeCounter;

    [Fact]
    public async Task Account_With_Only_Class_Scope_Should_See_Grades_Of_Linked_Profile()
    {
        var setup = await ArrangeConfirmedGradesAsync();
        await UpdateSelfScopesAsync(setup.Account.Id, scopes => scopes.ExecuteDeleteAsync());
        (await fixture.GetActiveScopesAsync(setup.Account.Id)).Should().OnlyContain(s => s.ScopeType == DataScopeType.Class);

        var grades = await ReadOwnGradesAsync(setup.Account);

        grades.Should().ContainSingle().Which.RoundedBp.Should().Be(OwnAverage);
    }

    [Fact]
    public async Task Account_Whose_Self_Scope_Differs_From_Linked_Profile_Should_See_Only_Linked_Profile_Grades()
    {
        var setup = await ArrangeConfirmedGradesAsync();
        await UpdateSelfScopesAsync(setup.Account.Id, scopes => scopes.ExecuteUpdateAsync(
            s => s.SetProperty(x => x.TargetEntityId, setup.ClassmateId)));
        (await fixture.GetActiveScopesAsync(setup.Account.Id))
            .Should().ContainSingle(s => s.ScopeType == DataScopeType.Self && s.TargetEntityId == setup.ClassmateId);

        var grades = await ReadOwnGradesAsync(setup.Account);

        grades.Should().ContainSingle().Which.RoundedBp.Should().Be(OwnAverage);
    }

    // ----- Helpers -----

    private sealed record ConfirmedGrades(TestAccount Account, Guid ClassmateId);

    private async Task<IReadOnlyList<StudentSelfComponentGradeItemDto>> ReadOwnGradesAsync(TestAccount account)
        => await fixture.SendAsync(await fixture.LoginAsync(account.UserName), new GetMyStudentComponentGradesQuery(null));

    /// <summary>One class of two students whose grade sheet the faculty has confirmed; the first has an account.</summary>
    private async Task<ConfirmedGrades> ArrangeConfirmedGradesAsync()
    {
        var academicAffairs = fixture.AcademicAffairs;

        var classCode = NextCode("LOP");
        var classId = await fixture.SendAsync(fixture.StudentAffairs, new CreateClassCommand(
            classCode, $"Lớp {classCode}", ClassType.Platoon, null, null));
        var account = await fixture.CreateStudentAsync(classId);
        var ownId = await CreateProfileAsync(classId, account.Id);
        var classmateId = await CreateProfileAsync(classId);

        var facultyId = await fixture.SendAsync(academicAffairs, new CreateFacultyCommand(NextCode("K"), "Khoa giảng dạy", null));
        var facultyHead = await fixture.CreateSignedInStaffAsync([SystemRoles.Faculty], Scope(DataScopeType.Faculty, facultyId));
        var lecturerAccount = await fixture.CreateStaffAsync([SystemRoles.Lecturer], Scope(DataScopeType.Faculty, facultyId));
        var lecturerId = await fixture.SendAsync(academicAffairs, new CreateLecturerCommand(
            NextCode("GV"), "Nguyễn Văn Giảng", Gender.Male, null, null, null, facultyId, null, null, null, lecturerAccount.Id));

        var yearId = await fixture.SendAsync(academicAffairs, new CreateAcademicYearCommand(
            NextCode("NH"), "Năm học 2026 - 2027", new DateOnly(2026, 8, 15), new DateOnly(2027, 7, 31), IsCurrent: true));
        var semesterId = await fixture.SendAsync(academicAffairs, new CreateSemesterCommand(
            yearId, NextCode("HK"), "Học kỳ 1", 1, new DateOnly(2026, 8, 20), new DateOnly(2027, 1, 15), IsCurrent: true));
        var subjectId = await fixture.SendAsync(academicAffairs, new CreateSubjectCommand(
            NextCode("MH"), "Môn học kiểm thử", facultyId, DefaultHasPractice: false, null));
        var offeringId = await fixture.SendAsync(academicAffairs, new OpenCourseOfferingCommand(
            NextCode("HP"), semesterId, subjectId, classId, lecturerId, []));

        var lecturer = await fixture.LoginAsync(lecturerAccount.UserName);
        var sheetId = await fixture.SendAsync(lecturer, new EnsureOrOpenComponentGradeSheetCommand(offeringId));
        var entries = (await fixture.SendAsync(lecturer, new GetComponentGradeSheetDetailQuery(sheetId))).Entries;
        await fixture.SendAsync(lecturer, new SaveComponentGradeEntriesCommand(sheetId,
        [
            new ComponentGradeRowInputDto(entries.Single(e => e.StudentId == ownId).Id, OwnAverage, null, OwnAverage),
            new ComponentGradeRowInputDto(entries.Single(e => e.StudentId == classmateId).Id, ClassmateAverage, null, ClassmateAverage)
        ]));
        await fixture.SendAsync(lecturer, new SubmitComponentGradeSheetToFacultyCommand(sheetId));
        await fixture.SendAsync(facultyHead, new ConfirmComponentGradeSheetByFacultyCommand(sheetId));

        return new ConfirmedGrades(account, classmateId);
    }

    private Task<Guid> CreateProfileAsync(Guid classId, Guid? accountId = null)
        => fixture.SendAsync(fixture.StudentAffairs, new CreateStudentCommand(
            NextCode("HV"), "Trần Văn Học", new DateOnly(2006, 1, 15), Gender.Male, "Hà Nội", null, null, classId, accountId));

    /// <summary>Linking a profile always grants a matching self scope, so other stored states are written directly.</summary>
    private async Task UpdateSelfScopesAsync(Guid userId, Func<IQueryable<UserDataScope>, Task<int>> update)
    {
        await using var scope = fixture.Provider.CreateAsyncScope();
        var scopes = scope.ServiceProvider.GetRequiredService<IdentityDbContext>().UserDataScopes
            .Where(s => s.UserId == userId && s.ScopeType == DataScopeType.Self);
        (await update(scopes)).Should().Be(1);
    }

    private static string NextCode(string prefix) => $"{prefix}-D{Interlocked.Increment(ref _codeCounter):D3}";
}
