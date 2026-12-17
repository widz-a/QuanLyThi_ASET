using System.Security.Claims;
using FluentAssertions;
using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Behaviors;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.UnitTests.Application;

public sealed class PipelineBehaviorTests
{
    [RequirePermission(PermissionCatalog.Grades.LockOrUnlockGradeSheet)]
    private sealed record SampleProtectedCommand(string GradeSheetCode) : ICommand<string>;

    private sealed class SampleProtectedCommandValidator : AbstractValidator<SampleProtectedCommand>
    {
        public SampleProtectedCommandValidator()
        {
            RuleFor(x => x.GradeSheetCode)
                .NotEmpty()
                .WithMessage("Mã bảng điểm không được để trống.");
        }
    }

    [Fact]
    public async Task AuthorizationBehavior_Should_Reject_Unauthenticated_User()
    {
        var userContext = new ScopedCurrentUserContext();
        var behavior = new AuthorizationBehavior<SampleProtectedCommand, string>(userContext);

        var act = async () => await behavior.Handle(
            new SampleProtectedCommand("GS-001"),
            () => Task.FromResult("OK"),
            CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAppException>();
    }

    [Fact]
    public async Task AuthorizationBehavior_Should_Reject_Technical_Admin_Without_Business_Permission()
    {
        // RBAC Principle: SystemAdmin does NOT automatically possess QLĐT business permissions!
        var userContext = new ScopedCurrentUserContext();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Name, "sysadmin"),
            new Claim(ClaimTypes.Role, SystemRoles.SystemAdmin),
            new Claim(ScopedCurrentUserContext.PermissionClaimType, PermissionCatalog.Identity.ManageStaffAccounts)
        ], "TestAuth"));
        userContext.HydrateFromPrincipal(principal);

        var behavior = new AuthorizationBehavior<SampleProtectedCommand, string>(userContext);

        var act = async () => await behavior.Handle(
            new SampleProtectedCommand("GS-001"),
            () => Task.FromResult("OK"),
            CancellationToken.None);

        await act.Should().ThrowAsync<ForbiddenAccessException>();
    }

    [Fact]
    public async Task AuthorizationBehavior_Should_Allow_MultiRole_User_With_Aggregated_Permission()
    {
        var userContext = new ScopedCurrentUserContext();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Name, "canbo_qldt"),
            new Claim(ClaimTypes.Role, SystemRoles.Lecturer),
            new Claim(ClaimTypes.Role, SystemRoles.AcademicAffairs),
            new Claim(ScopedCurrentUserContext.PermissionClaimType, PermissionCatalog.Grades.EnterComponentGrades),
            new Claim(ScopedCurrentUserContext.PermissionClaimType, PermissionCatalog.Grades.LockOrUnlockGradeSheet)
        ], "TestAuth"));
        userContext.HydrateFromPrincipal(principal);

        var behavior = new AuthorizationBehavior<SampleProtectedCommand, string>(userContext);

        var response = await behavior.Handle(
            new SampleProtectedCommand("GS-001"),
            () => Task.FromResult("LOCKED_AND_PUBLISHED"),
            CancellationToken.None);

        response.Should().Be("LOCKED_AND_PUBLISHED");
    }

    [Fact]
    public async Task ValidationBehavior_Should_Throw_ValidationAppException_When_Input_Invalid()
    {
        var validators = new IValidator<SampleProtectedCommand>[] { new SampleProtectedCommandValidator() };
        var behavior = new ValidationBehavior<SampleProtectedCommand, string>(validators);

        var act = async () => await behavior.Handle(
            new SampleProtectedCommand(""),
            () => Task.FromResult("OK"),
            CancellationToken.None);

        var ex = await act.Should().ThrowAsync<ValidationAppException>();
        ex.Which.Errors.Should().ContainKey(nameof(SampleProtectedCommand.GradeSheetCode));
    }
}
