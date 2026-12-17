using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Identity;

// 1. Check Initial Admin Setup Status
public sealed record GetInitialSetupStatusQuery : IQuery<bool>;

public sealed class GetInitialSetupStatusQueryHandler(IIdentityAccountService identityService)
    : IRequestHandler<GetInitialSetupStatusQuery, bool>
{
    public Task<bool> Handle(GetInitialSetupStatusQuery request, CancellationToken cancellationToken)
        => identityService.IsInitialAdminSetupRequiredAsync(cancellationToken);
}

// 2. Initialize First Admin (only valid when 0 ADMIN accounts exist; disabled immediately afterwards)
public sealed record InitializeFirstAdminCommand(
    string UserName,
    string Email,
    string FullName,
    string Password,
    string ConfirmPassword,
    string? IpAddress) : ICommand<Guid>, ITransactionalCommand;

public sealed class InitializeFirstAdminCommandValidator : AbstractValidator<InitializeFirstAdminCommand>
{
    public InitializeFirstAdminCommandValidator()
    {
        RuleFor(x => x.UserName)
            .NotEmpty().WithMessage("Tên đăng nhập không được để trống.")
            .MinimumLength(3).WithMessage("Tên đăng nhập phải có ít nhất 3 ký tự.")
            .MaximumLength(64).WithMessage("Tên đăng nhập không vượt quá 64 ký tự.")
            .Matches("^[a-zA-Z0-9._-]+$").WithMessage("Tên đăng nhập chỉ gồm chữ cái không dấu, chữ số và ký tự . _ -");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email quản trị viên không được để trống.")
            .EmailAddress().WithMessage("Định dạng email không hợp lệ.")
            .MaximumLength(256);

        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Họ và tên không được để trống.")
            .MaximumLength(200);

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Mật khẩu không được để trống.")
            .MinimumLength(AccountDelegationPolicy.MinPasswordLength)
            .WithMessage($"Mật khẩu phải có tối thiểu {AccountDelegationPolicy.MinPasswordLength} ký tự.");

        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.Password)
            .WithMessage("Mật khẩu xác nhận không khớp.");
    }
}

public sealed class InitializeFirstAdminCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<InitializeFirstAdminCommand, Guid>
{
    public Task<Guid> Handle(InitializeFirstAdminCommand request, CancellationToken cancellationToken)
        => identityService.InitializeFirstAdminAsync(
            request.UserName,
            request.Email,
            request.FullName,
            request.Password,
            request.IpAddress,
            cancellationToken);
}

// 3. Authenticate User (Username or Email + Password, Lockout & Audit)
public sealed record AuthenticateUserCommand(
    string Identifier,
    string Password,
    string? IpAddress,
    string? UserAgent) : ICommand<AuthenticationOutcomeDto>;

public sealed class AuthenticateUserCommandValidator : AbstractValidator<AuthenticateUserCommand>
{
    public AuthenticateUserCommandValidator()
    {
        RuleFor(x => x.Identifier)
            .NotEmpty().WithMessage("Vui lòng nhập tên đăng nhập hoặc email.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Vui lòng nhập mật khẩu.");
    }
}

public sealed class AuthenticateUserCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<AuthenticateUserCommand, AuthenticationOutcomeDto>
{
    public Task<AuthenticationOutcomeDto> Handle(AuthenticateUserCommand request, CancellationToken cancellationToken)
        => identityService.AuthenticateAsync(
            request.Identifier,
            request.Password,
            request.IpAddress,
            request.UserAgent,
            cancellationToken);
}

// 4. Logout Current Session
public sealed record LogoutSessionCommand(
    Guid? UserId,
    string? SessionKey,
    string? IpAddress) : ICommand;

public sealed class LogoutSessionCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<LogoutSessionCommand>
{
    public Task Handle(LogoutSessionCommand request, CancellationToken cancellationToken)
        => identityService.LogoutSessionAsync(
            request.UserId,
            request.SessionKey,
            request.IpAddress,
            cancellationToken);
}

// 5. Revoke All Sessions / Logout All Devices (FR-IAM-009)
[RequirePermission(PermissionCatalog.Audit.ViewOwnHistory)]
public sealed record RevokeAllMySessionsCommand(bool IncludeCurrentSession) : ICommand<int>, ITransactionalCommand;

public sealed class RevokeAllMySessionsCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<RevokeAllMySessionsCommand, int>
{
    public Task<int> Handle(RevokeAllMySessionsCommand request, CancellationToken cancellationToken)
        => identityService.RevokeAllSessionsForCurrentUserAsync(request.IncludeCurrentSession, cancellationToken);
}

// 6. Revoke Single Session
[RequirePermission(PermissionCatalog.Audit.ViewOwnHistory)]
public sealed record RevokeSingleMySessionCommand(Guid SessionId) : ICommand, ITransactionalCommand;

public sealed class RevokeSingleMySessionCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<RevokeSingleMySessionCommand>
{
    public Task Handle(RevokeSingleMySessionCommand request, CancellationToken cancellationToken)
        => identityService.RevokeSingleSessionForCurrentUserAsync(request.SessionId, cancellationToken);
}
