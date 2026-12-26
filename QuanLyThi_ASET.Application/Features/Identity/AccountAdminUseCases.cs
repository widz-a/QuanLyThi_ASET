using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Identity;

// 1. Paged Account List filtered strictly by Actor's Permission & Data Scope
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Identity.ViewAccounts,
    PermissionCatalog.Identity.ManageStaffAccounts,
    PermissionCatalog.Identity.ManageFacultyAccounts,
    PermissionCatalog.Identity.CreateStudentAccounts,
    PermissionCatalog.Identity.AssignHomeroomRole,
    PermissionCatalog.Identity.AssignInvigilatorRole)]
public sealed record GetAccountsPagedQuery : PagedQuery<UserAccountListItemDto>
{
    public string? RoleFilter { get; init; }
    public AccountStatus? StatusFilter { get; init; }
    public AccountCategory? CategoryFilter { get; init; }
}

public sealed class GetAccountsPagedQueryHandler(IIdentityAccountService identityService)
    : IRequestHandler<GetAccountsPagedQuery, PagedResult<UserAccountListItemDto>>
{
    public Task<PagedResult<UserAccountListItemDto>> Handle(GetAccountsPagedQuery request, CancellationToken cancellationToken)
        => identityService.GetAccountsPagedAsync(request, cancellationToken);
}

// 1b. Scoped Profile & Target Entity Lookups for Friendly Account Creation & Scope Assignment (No Raw GUIDs)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Identity.ViewAccounts,
    PermissionCatalog.Identity.ManageStaffAccounts,
    PermissionCatalog.Identity.ManageFacultyAccounts,
    PermissionCatalog.Identity.CreateStudentAccounts,
    PermissionCatalog.Identity.AssignHomeroomRole,
    PermissionCatalog.Identity.AssignInvigilatorRole)]
public sealed record GetAccountManagementLookupsQuery : IQuery<AccountManagementLookupsDto>;

public sealed class GetAccountManagementLookupsQueryHandler(IIdentityAccountService identityService)
    : IRequestHandler<GetAccountManagementLookupsQuery, AccountManagementLookupsDto>
{
    public Task<AccountManagementLookupsDto> Handle(
        GetAccountManagementLookupsQuery request,
        CancellationToken cancellationToken)
        => identityService.GetAccountManagementLookupsAsync(cancellationToken);
}

// 2. Create User Account (Staff, Student, or Technical — validated against AccountDelegationPolicy)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Identity.ManageStaffAccounts,
    PermissionCatalog.Identity.ManageFacultyAccounts,
    PermissionCatalog.Identity.CreateStudentAccounts)]
public sealed record CreateUserAccountCommand(
    string UserName,
    string FullName,
    string? Email,
    string? PhoneNumber,
    string InitialPassword,
    AccountCategory Category,
    string? OrganizationCode,
    string? UnitOrClassCode,
    string? UnitOrClassName,
    string? PositionTitle,
    IReadOnlyList<string> RoleCodes,
    IReadOnlyList<ScopeAssignmentSpec> Scopes,
    Guid? LinkedStudentId = null,
    Guid? LinkedStaffId = null) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateUserAccountCommandValidator : AbstractValidator<CreateUserAccountCommand>
{
    public CreateUserAccountCommandValidator()
    {
        RuleFor(x => x.UserName)
            .NotEmpty().WithMessage("Tên đăng nhập không được để trống.")
            .MinimumLength(3).WithMessage("Tên đăng nhập tối thiểu 3 ký tự.")
            .MaximumLength(64)
            .Matches("^[a-zA-Z0-9._-]+$").WithMessage("Tên đăng nhập chỉ dùng chữ cái không dấu, số và ký tự . _ -");

        RuleFor(x => x.FullName)
            .NotEmpty()
            .When(x => !x.LinkedStudentId.HasValue && !x.LinkedStaffId.HasValue)
            .WithMessage("Họ và tên không được để trống.")
            .MaximumLength(200);

        RuleFor(x => x)
            .Must(x => !(x.LinkedStudentId.HasValue && x.LinkedStaffId.HasValue))
            .WithMessage("Một tài khoản không thể vừa gắn hồ sơ Học viên vừa gắn hồ sơ Cán bộ/Giảng viên.");

        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email không đúng định dạng.")
            .MaximumLength(256);

        RuleFor(x => x.PhoneNumber)
            .Matches(@"^[0-9+\-\s()]{8,20}$").When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))
            .WithMessage("Số điện thoại không hợp lệ.");

        RuleFor(x => x.InitialPassword)
            .NotEmpty().WithMessage("Mật khẩu khởi tạo không được để trống.")
            .MinimumLength(AccountDelegationPolicy.MinPasswordLength)
            .WithMessage($"Mật khẩu khởi tạo tối thiểu {AccountDelegationPolicy.MinPasswordLength} ký tự.");

        RuleFor(x => x.RoleCodes)
            .NotEmpty().WithMessage("Phải chọn ít nhất một vai trò cho tài khoản.");
    }
}

public sealed class CreateUserAccountCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<CreateUserAccountCommand, Guid>
{
    public Task<Guid> Handle(CreateUserAccountCommand request, CancellationToken cancellationToken)
        => identityService.CreateAccountAsync(request, cancellationToken);
}

// 3. Update User Roles & Data Scopes (FR-IAM-003, FR-IAM-006, FR-IAM-010)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Identity.ManageStaffAccounts,
    PermissionCatalog.Identity.ManageRolesAndPermissions,
    PermissionCatalog.Identity.ManageFacultyAccounts,
    PermissionCatalog.Identity.AssignHomeroomRole,
    PermissionCatalog.Identity.AssignInvigilatorRole)]
public sealed record UpdateUserRolesAndScopesCommand(
    Guid TargetUserId,
    IReadOnlyList<string> RoleCodes,
    IReadOnlyList<ScopeAssignmentSpec> Scopes,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class UpdateUserRolesAndScopesCommandValidator : AbstractValidator<UpdateUserRolesAndScopesCommand>
{
    public UpdateUserRolesAndScopesCommandValidator()
    {
        RuleFor(x => x.TargetUserId).NotEmpty();
        RuleFor(x => x.RoleCodes).NotEmpty().WithMessage("Tài khoản phải có ít nhất một vai trò.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do khi thay đổi vai trò hoặc phạm vi dữ liệu.")
            .MaximumLength(500);
    }
}

public sealed class UpdateUserRolesAndScopesCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<UpdateUserRolesAndScopesCommand>
{
    public Task Handle(UpdateUserRolesAndScopesCommand request, CancellationToken cancellationToken)
        => identityService.UpdateRolesAndScopesAsync(request, cancellationToken);
}

// 4. Enable / Disable / Unlock User Account (FR-IAM-009, FR-IAM-010)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Identity.ManageStaffAccounts,
    PermissionCatalog.Identity.ManageFacultyAccounts,
    PermissionCatalog.Identity.CreateStudentAccounts)]
public sealed record ChangeAccountStatusCommand(
    Guid TargetUserId,
    AccountStatus NewStatus,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class ChangeAccountStatusCommandValidator : AbstractValidator<ChangeAccountStatusCommand>
{
    public ChangeAccountStatusCommandValidator()
    {
        RuleFor(x => x.TargetUserId).NotEmpty();
        RuleFor(x => x.NewStatus)
            .Must(s => s is AccountStatus.Active or AccountStatus.Disabled)
            .WithMessage("Trạng thái cập nhật phải là Đang hoạt động hoặc Đã vô hiệu hóa.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do khi thay đổi trạng thái tài khoản.")
            .MaximumLength(500);
    }
}

public sealed class ChangeAccountStatusCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<ChangeAccountStatusCommand>
{
    public Task Handle(ChangeAccountStatusCommand request, CancellationToken cancellationToken)
        => identityService.ChangeAccountStatusAsync(request, cancellationToken);
}

// 5. Reset Password by Authorized Officer after verification (SOURCE_REQUIREMENTS Section 13)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Identity.ManageStaffAccounts,
    PermissionCatalog.Identity.ManageFacultyAccounts,
    PermissionCatalog.Identity.CreateStudentAccounts)]
public sealed record ResetUserPasswordByAuthorityCommand(
    Guid TargetUserId,
    string NewPassword,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class ResetUserPasswordByAuthorityCommandValidator : AbstractValidator<ResetUserPasswordByAuthorityCommand>
{
    public ResetUserPasswordByAuthorityCommandValidator()
    {
        RuleFor(x => x.TargetUserId).NotEmpty();
        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("Mật khẩu đặt lại không được để trống.")
            .MinimumLength(AccountDelegationPolicy.MinPasswordLength)
            .WithMessage($"Mật khẩu phải có tối thiểu {AccountDelegationPolicy.MinPasswordLength} ký tự.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do xác minh khi đặt lại mật khẩu.")
            .MaximumLength(500);
    }
}

public sealed class ResetUserPasswordByAuthorityCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<ResetUserPasswordByAuthorityCommand>
{
    public Task Handle(ResetUserPasswordByAuthorityCommand request, CancellationToken cancellationToken)
        => identityService.ResetPasswordByAuthorityAsync(request, cancellationToken);
}

// 6. View & Update Role-Permission Matrix (Admin only, guarded by separation-of-duties rules)
[RequirePermission(PermissionCatalog.Identity.ManageRolesAndPermissions)]
public sealed record GetRolesWithPermissionsQuery : IQuery<IReadOnlyList<RolePermissionSummaryDto>>;

public sealed class GetRolesWithPermissionsQueryHandler(IIdentityAccountService identityService)
    : IRequestHandler<GetRolesWithPermissionsQuery, IReadOnlyList<RolePermissionSummaryDto>>
{
    public Task<IReadOnlyList<RolePermissionSummaryDto>> Handle(
        GetRolesWithPermissionsQuery request,
        CancellationToken cancellationToken)
        => identityService.GetRolesWithPermissionsAsync(cancellationToken);
}

[RequirePermission(PermissionCatalog.Identity.ManageRolesAndPermissions)]
public sealed record UpdateRolePermissionsCommand(
    string RoleCode,
    IReadOnlyList<string> PermissionCodes,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class UpdateRolePermissionsCommandValidator : AbstractValidator<UpdateRolePermissionsCommand>
{
    public UpdateRolePermissionsCommandValidator()
    {
        RuleFor(x => x.RoleCode).NotEmpty();
        RuleFor(x => x.PermissionCodes).NotEmpty().WithMessage("Vai trò phải có ít nhất một quyền cơ bản.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do khi cập nhật quyền của vai trò.")
            .MaximumLength(500);
    }
}

public sealed class UpdateRolePermissionsCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<UpdateRolePermissionsCommand>
{
    public Task Handle(UpdateRolePermissionsCommand request, CancellationToken cancellationToken)
        => identityService.UpdateRolePermissionsAsync(request, cancellationToken);
}
