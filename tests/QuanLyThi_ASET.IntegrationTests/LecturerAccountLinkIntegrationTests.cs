using FluentAssertions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.IntegrationTests.Support;
using static QuanLyThi_ASET.IntegrationTests.Support.AccountAuthorizationFixture;

namespace QuanLyThi_ASET.IntegrationTests;

/// <summary>
/// Linking an account to a lecturer profile moves the account into the profile's Faculty, so an officer without
/// ManageFaculties may only link accounts they already manage (FR-IAM-004..006, FR-DATA-004).
/// </summary>
public sealed class LecturerAccountLinkIntegrationTests(AccountAuthorizationFixture fixture)
    : IClassFixture<AccountAuthorizationFixture>, IAsyncLifetime
{
    private static int _codeCounter;

    private Guid _ownFacultyId;
    private Guid _otherFacultyId;
    private AuthenticationOutcomeDto _facultyHead = null!;

    public enum UnmanagedAccount
    {
        LecturerOfAnotherFaculty,
        LecturerOfOwnAndAnotherFaculty,
        LecturerWithoutFaculty,
        LecturerWithAnotherRole,
        AcademicAffairs,
        BoardOfDirectors,
        SystemAdmin
    }

    public static TheoryData<UnmanagedAccount> UnmanagedAccounts => new()
    {
        UnmanagedAccount.LecturerOfAnotherFaculty,
        UnmanagedAccount.LecturerOfOwnAndAnotherFaculty,
        UnmanagedAccount.LecturerWithoutFaculty,
        UnmanagedAccount.LecturerWithAnotherRole,
        UnmanagedAccount.AcademicAffairs,
        UnmanagedAccount.BoardOfDirectors,
        UnmanagedAccount.SystemAdmin
    };

    public async Task InitializeAsync()
    {
        _ownFacultyId = await CreateFacultyAsync();
        _otherFacultyId = await CreateFacultyAsync();
        _facultyHead = await fixture.CreateSignedInStaffAsync([SystemRoles.Faculty], Scope(DataScopeType.Faculty, _ownFacultyId));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ----- Khoa: rejected -----

    [Theory]
    [MemberData(nameof(UnmanagedAccounts))]
    public async Task FacultyHead_Should_Not_Create_Lecturer_Linked_To_Unmanaged_Account(UnmanagedAccount kind)
    {
        var account = await CreateUnmanagedAccountAsync(kind);
        var scopesBefore = await fixture.GetActiveScopesAsync(account.Id);

        var create = () => CreateLecturerAsync(_facultyHead, account.Id);

        await create.Should().ThrowAsync<ForbiddenAccessException>();
        await ShouldKeepUnitAndScopesAsync(account, scopesBefore);
        (await GetOwnFacultyLecturersAsync()).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(UnmanagedAccounts))]
    public async Task FacultyHead_Should_Not_Link_Existing_Lecturer_To_Unmanaged_Account(UnmanagedAccount kind)
    {
        var account = await CreateUnmanagedAccountAsync(kind);
        var scopesBefore = await fixture.GetActiveScopesAsync(account.Id);
        var lecturerId = await CreateLecturerAsync(_facultyHead, accountId: null);

        var link = () => UpdateLecturerAsync(_facultyHead, lecturerId, account.Id);

        await link.Should().ThrowAsync<ForbiddenAccessException>();
        await ShouldKeepUnitAndScopesAsync(account, scopesBefore);
        (await GetOwnFacultyLecturersAsync()).Should().ContainSingle().Which.UserId.Should().BeNull();
    }

    [Fact]
    public async Task FacultyHead_Should_Not_Replace_Linked_Account_With_Unmanaged_Account()
    {
        var linked = await CreateLecturerAccountAsync(_ownFacultyId);
        var account = await CreateUnmanagedAccountAsync(UnmanagedAccount.LecturerOfAnotherFaculty);
        var scopesBefore = await fixture.GetActiveScopesAsync(account.Id);
        var lecturerId = await CreateLecturerAsync(_facultyHead, linked.Id);

        var replace = () => UpdateLecturerAsync(_facultyHead, lecturerId, account.Id);

        await replace.Should().ThrowAsync<ForbiddenAccessException>();
        await ShouldKeepUnitAndScopesAsync(account, scopesBefore);
        (await GetOwnFacultyLecturersAsync()).Should().ContainSingle().Which.UserId.Should().Be(linked.Id);
    }

    // ----- Khoa: still allowed -----

    [Fact]
    public async Task FacultyHead_Should_Still_Link_And_Replace_Lecturer_Accounts_Of_Own_Faculty()
    {
        var first = await CreateLecturerAccountAsync(_ownFacultyId);
        var second = await CreateLecturerAccountAsync(_ownFacultyId);

        var lecturerId = await CreateLecturerAsync(_facultyHead, first.Id);
        (await GetOwnFacultyLecturersAsync()).Should().ContainSingle().Which.UserId.Should().Be(first.Id);

        await UpdateLecturerAsync(_facultyHead, lecturerId, second.Id);
        (await GetOwnFacultyLecturersAsync()).Should().ContainSingle().Which.UserId.Should().Be(second.Id);
    }

    [Fact]
    public async Task FacultyHead_Should_Still_Edit_Lecturer_Already_Linked_To_Account_With_Another_Role()
    {
        var account = await CreateUnmanagedAccountAsync(UnmanagedAccount.LecturerWithAnotherRole);
        var lecturerId = await CreateLecturerAsync(fixture.AcademicAffairs, account.Id);

        await UpdateLecturerAsync(_facultyHead, lecturerId, account.Id, fullName: "Nguyễn Văn Đã Sửa");

        var lecturer = (await GetOwnFacultyLecturersAsync()).Should().ContainSingle().Subject;
        lecturer.FullName.Should().Be("Nguyễn Văn Đã Sửa");
        lecturer.UserId.Should().Be(account.Id);
    }

    [Fact]
    public async Task FacultyHead_Should_Not_Pull_Back_A_Transferred_Account_By_Saving_The_Profile_Again()
    {
        var account = await CreateLecturerAccountAsync(_ownFacultyId);
        var lecturerId = await CreateLecturerAsync(_facultyHead, account.Id);
        await fixture.SendAsync(fixture.SystemAdmin, new UpdateUserRolesAndScopesCommand(
            account.Id, [SystemRoles.Lecturer], [Scope(DataScopeType.Faculty, _otherFacultyId)], "Chuyển khoa"));
        var scopesAfterTransfer = await fixture.GetActiveScopesAsync(account.Id);

        await UpdateLecturerAsync(_facultyHead, lecturerId, account.Id, fullName: "Nguyễn Văn Đã Sửa");

        (await GetOwnFacultyLecturersAsync()).Should().ContainSingle().Which.FullName.Should().Be("Nguyễn Văn Đã Sửa");
        (await fixture.GetActiveScopesAsync(account.Id)).Should().BeEquivalentTo(scopesAfterTransfer);
    }

    // ----- Khoa in charge of several faculties -----

    [Fact]
    public async Task Head_Of_Two_Faculties_Should_Not_Move_A_Profile_Whose_Account_Belongs_To_A_Third_Faculty()
    {
        var head = await SignInHeadOfBothFacultiesAsync();
        var account = await CreateLecturerAccountAsync(_ownFacultyId);
        var lecturerId = await CreateLecturerAsync(head, account.Id);
        await fixture.SendAsync(fixture.SystemAdmin, new UpdateUserRolesAndScopesCommand(
            account.Id, [SystemRoles.Lecturer], [Scope(DataScopeType.Faculty, await CreateFacultyAsync())], "Chuyển khoa"));
        var scopesAfterTransfer = await fixture.GetActiveScopesAsync(account.Id);

        var move = () => UpdateLecturerAsync(head, lecturerId, account.Id, facultyId: _otherFacultyId);

        await move.Should().ThrowAsync<ForbiddenAccessException>();
        (await fixture.GetActiveScopesAsync(account.Id)).Should().BeEquivalentTo(scopesAfterTransfer);
        (await GetOwnFacultyLecturersAsync()).Should().ContainSingle().Which.LecturerId.Should().Be(lecturerId);
    }

    [Fact]
    public async Task Head_Of_Two_Faculties_Should_Move_A_Profile_Together_With_An_Account_Of_Their_Faculties()
    {
        var head = await SignInHeadOfBothFacultiesAsync();
        var account = await CreateLecturerAccountAsync(_ownFacultyId);
        var lecturerId = await CreateLecturerAsync(head, account.Id);

        await UpdateLecturerAsync(head, lecturerId, account.Id, facultyId: _otherFacultyId);

        (await GetOwnFacultyLecturersAsync()).Should().BeEmpty();
        (await fixture.GetActiveScopesAsync(account.Id)).Should().ContainSingle()
            .Which.TargetEntityId.Should().Be(_otherFacultyId);
    }

    // ----- ManageFaculties: unchanged -----

    [Fact]
    public async Task Moving_A_Profile_To_Another_Faculty_Should_Still_Move_Its_Linked_Account()
    {
        var account = await CreateLecturerAccountAsync(_otherFacultyId);
        var lecturerId = await CreateLecturerAsync(fixture.AcademicAffairs, account.Id);
        await ShouldBelongToOwnFacultyAsync(account);

        await UpdateLecturerAsync(fixture.AcademicAffairs, lecturerId, account.Id, facultyId: _otherFacultyId);

        (await fixture.GetActiveScopesAsync(account.Id)).Should().ContainSingle()
            .Which.TargetEntityId.Should().Be(_otherFacultyId);
    }

    [Theory]
    [InlineData(SystemRoles.AcademicAffairs)]
    [InlineData(SystemRoles.SystemAdmin)]
    public async Task FacultyCatalogManager_Should_Still_Link_Any_Staff_Account_And_Move_It_To_The_Faculty(string actorRole)
    {
        var actor = actorRole == SystemRoles.SystemAdmin ? fixture.SystemAdmin : fixture.AcademicAffairs;
        var first = await CreateUnmanagedAccountAsync(UnmanagedAccount.LecturerOfAnotherFaculty);
        var second = await CreateUnmanagedAccountAsync(UnmanagedAccount.LecturerOfAnotherFaculty);

        var lecturerId = await CreateLecturerAsync(actor, first.Id);
        await ShouldBelongToOwnFacultyAsync(first);

        await UpdateLecturerAsync(actor, lecturerId, second.Id);
        await ShouldBelongToOwnFacultyAsync(second);
    }

    // ----- Helpers -----

    private Task<TestAccount> CreateUnmanagedAccountAsync(UnmanagedAccount kind) => kind switch
    {
        UnmanagedAccount.LecturerOfAnotherFaculty => CreateLecturerAccountAsync(_otherFacultyId),
        UnmanagedAccount.LecturerOfOwnAndAnotherFaculty => fixture.CreateStaffAsync(
            [SystemRoles.Lecturer], Scope(DataScopeType.Faculty, _ownFacultyId), Scope(DataScopeType.Faculty, _otherFacultyId)),
        UnmanagedAccount.LecturerWithoutFaculty => fixture.CreateStaffAsync(
            [SystemRoles.Lecturer], Scope(DataScopeType.Institution)),
        UnmanagedAccount.LecturerWithAnotherRole => fixture.CreateStaffAsync(
            [SystemRoles.Lecturer, SystemRoles.Invigilator], Scope(DataScopeType.Faculty, _ownFacultyId)),
        UnmanagedAccount.AcademicAffairs => fixture.CreateStaffAsync(
            [SystemRoles.AcademicAffairs], Scope(DataScopeType.Institution)),
        UnmanagedAccount.BoardOfDirectors => fixture.CreateStaffAsync(
            [SystemRoles.BoardOfDirectors], Scope(DataScopeType.Institution)),
        UnmanagedAccount.SystemAdmin => fixture.CreateAccountAsync(
            fixture.SystemAdmin, AccountCategory.Technical, [SystemRoles.SystemAdmin], Scope(DataScopeType.Institution)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
    };

    private Task<TestAccount> CreateLecturerAccountAsync(Guid facultyId)
        => fixture.CreateStaffAsync([SystemRoles.Lecturer], Scope(DataScopeType.Faculty, facultyId));

    private Task<AuthenticationOutcomeDto> SignInHeadOfBothFacultiesAsync()
        => fixture.CreateSignedInStaffAsync(
            [SystemRoles.Faculty], Scope(DataScopeType.Faculty, _ownFacultyId), Scope(DataScopeType.Faculty, _otherFacultyId));

    private async Task<Guid> CreateFacultyAsync()
    {
        var code = $"K-{Interlocked.Increment(ref _codeCounter):D3}";
        return await fixture.SendAsync(fixture.AcademicAffairs, new CreateFacultyCommand(code, $"Khoa {code}", null));
    }

    private Task<Guid> CreateLecturerAsync(AuthenticationOutcomeDto actor, Guid? accountId)
        => fixture.SendAsync(actor, new CreateLecturerCommand(
            $"GV-{Interlocked.Increment(ref _codeCounter):D3}", "Nguyễn Văn Giảng", Gender.Male, null, null, null,
            _ownFacultyId, "Giảng viên", null, null, accountId));

    private Task UpdateLecturerAsync(
        AuthenticationOutcomeDto actor,
        Guid lecturerId,
        Guid? accountId,
        string fullName = "Nguyễn Văn Giảng",
        Guid? facultyId = null)
        => fixture.SendAsync(actor, new UpdateLecturerCommand(
            lecturerId, fullName, Gender.Male, null, null, null,
            facultyId ?? _ownFacultyId, "Giảng viên", null, null, accountId, IsActive: true));

    private async Task<IReadOnlyList<LecturerItemDto>> GetOwnFacultyLecturersAsync()
        => (await fixture.SendAsync(_facultyHead, new GetLecturersPagedQuery { PageSize = 50 })).Items;

    private async Task ShouldKeepUnitAndScopesAsync(TestAccount account, IReadOnlyList<ScopeAssignmentSpec> scopesBefore)
    {
        (await fixture.GetUnitAsync(account.Id)).Should().Be((InitialUnitCode, InitialUnitName));
        (await fixture.GetActiveScopesAsync(account.Id)).Should().BeEquivalentTo(scopesBefore);
    }

    private async Task ShouldBelongToOwnFacultyAsync(TestAccount account)
    {
        var faculty = (await fixture.SendAsync(fixture.AcademicAffairs, new GetFacultiesQuery()))
            .Single(f => f.Id == _ownFacultyId);

        (await fixture.GetUnitAsync(account.Id)).Should().Be((faculty.Code, faculty.Name));
        (await fixture.GetActiveScopesAsync(account.Id))
            .Should().Equal(new ScopeAssignmentSpec(DataScopeType.Faculty, faculty.Id, faculty.Code, faculty.Name));
    }
}
