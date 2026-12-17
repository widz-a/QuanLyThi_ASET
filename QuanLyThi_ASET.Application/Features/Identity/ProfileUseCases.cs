using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Identity;

// 1. Get Own Profile (FR-IAM-007)
[RequirePermission(PermissionCatalog.Audit.ViewOwnHistory)]
public sealed record GetMyProfileQuery : IQuery<MyProfileDto>;

public sealed class GetMyProfileQueryHandler(IIdentityAccountService identityService)
    : IRequestHandler<GetMyProfileQuery, MyProfileDto>
{
    public Task<MyProfileDto> Handle(GetMyProfileQuery request, CancellationToken cancellationToken)
        => identityService.GetMyProfileAsync(cancellationToken);
}

// 2. Update Personal Contact Info ONLY (Email & PhoneNumber; organizational fields are immutable by self per FR-IAM-007)
[RequirePermission(PermissionCatalog.Audit.ViewOwnHistory)]
public sealed record UpdateMyContactInfoCommand(
    string? Email,
    string? PhoneNumber) : ICommand, ITransactionalCommand;

public sealed class UpdateMyContactInfoCommandValidator : AbstractValidator<UpdateMyContactInfoCommand>
{
    public UpdateMyContactInfoCommandValidator()
    {
        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Địa chỉ email không đúng định dạng.")
            .MaximumLength(256);

        RuleFor(x => x.PhoneNumber)
            .Matches(@"^[0-9+\-\s()]{8,20}$").When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))
            .WithMessage("Số điện thoại không hợp lệ (8–20 chữ số).");
    }
}

public sealed class UpdateMyContactInfoCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<UpdateMyContactInfoCommand>
{
    public Task Handle(UpdateMyContactInfoCommand request, CancellationToken cancellationToken)
        => identityService.UpdateMyContactInfoAsync(request.Email, request.PhoneNumber, cancellationToken);
}

// 3. Change Own Password (FR-IAM-007, SOURCE_REQUIREMENTS Section 13: >= 8 characters)
[RequirePermission(PermissionCatalog.Audit.ViewOwnHistory)]
public sealed record ChangeMyPasswordCommand(
    string CurrentPassword,
    string NewPassword,
    string ConfirmNewPassword) : ICommand, ITransactionalCommand;

public sealed class ChangeMyPasswordCommandValidator : AbstractValidator<ChangeMyPasswordCommand>
{
    public ChangeMyPasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty().WithMessage("Vui lòng nhập mật khẩu hiện tại.");

        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("Vui lòng nhập mật khẩu mới.")
            .MinimumLength(AccountDelegationPolicy.MinPasswordLength)
            .WithMessage($"Mật khẩu mới phải có ít nhất {AccountDelegationPolicy.MinPasswordLength} ký tự.")
            .NotEqual(x => x.CurrentPassword)
            .WithMessage("Mật khẩu mới phải khác mật khẩu hiện tại.");

        RuleFor(x => x.ConfirmNewPassword)
            .Equal(x => x.NewPassword)
            .WithMessage("Mật khẩu xác nhận không khớp với mật khẩu mới.");
    }
}

public sealed class ChangeMyPasswordCommandHandler(IIdentityAccountService identityService)
    : IRequestHandler<ChangeMyPasswordCommand>
{
    public Task Handle(ChangeMyPasswordCommand request, CancellationToken cancellationToken)
        => identityService.ChangeMyPasswordAsync(request.CurrentPassword, request.NewPassword, cancellationToken);
}
