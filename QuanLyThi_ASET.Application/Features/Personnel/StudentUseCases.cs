using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Personnel;

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ViewStudents,
    PermissionCatalog.Personnel.ManageStudents,
    PermissionCatalog.Audit.ViewOwnHistory)]
public sealed record GetStudentsPagedQuery : PagedQuery<StudentListItemDto>
{
    public Guid? ClassIdFilter { get; init; }
    public StudentStatus? StatusFilter { get; init; }
}

public sealed class GetStudentsPagedQueryHandler(IPersonnelService personnelService)
    : IRequestHandler<GetStudentsPagedQuery, PagedResult<StudentListItemDto>>
{
    public Task<PagedResult<StudentListItemDto>> Handle(GetStudentsPagedQuery request, CancellationToken cancellationToken)
        => personnelService.GetStudentsPagedAsync(request, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ViewStudents,
    PermissionCatalog.Personnel.ManageStudents,
    PermissionCatalog.Audit.ViewOwnHistory)]
public sealed record GetStudentDetailQuery(Guid StudentId) : IQuery<StudentDetailDto>;

public sealed class GetStudentDetailQueryHandler(IPersonnelService personnelService)
    : IRequestHandler<GetStudentDetailQuery, StudentDetailDto>
{
    public Task<StudentDetailDto> Handle(GetStudentDetailQuery request, CancellationToken cancellationToken)
        => personnelService.GetStudentDetailAsync(request.StudentId, cancellationToken);
}

[RequirePermission(PermissionCatalog.Personnel.ManageStudents)]
public sealed record CreateStudentCommand(
    string StudentCode,
    string FullName,
    DateOnly DateOfBirth,
    Gender Gender,
    string Hometown,
    string? PhoneNumber,
    string? Email,
    Guid InitialPlatoonClassId,
    Guid? UserId = null) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateStudentCommandValidator : AbstractValidator<CreateStudentCommand>
{
    public CreateStudentCommandValidator()
    {
        RuleFor(x => x.StudentCode)
            .NotEmpty().WithMessage("Mã học viên không được để trống.")
            .MaximumLength(50)
            .Matches("^[a-zA-Z0-9_-]+$").WithMessage("Mã học viên chỉ gồm chữ cái không dấu, số, gạch ngang hoặc gạch dưới.");

        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Họ và tên học viên không được để trống.")
            .MaximumLength(200);

        RuleFor(x => x.Hometown)
            .NotEmpty().WithMessage("Quê quán không được để trống.")
            .MaximumLength(250);

        RuleFor(x => x.InitialPlatoonClassId)
            .NotEmpty().WithMessage("Bắt buộc chọn lớp quản lý/trung đội (PLATOON) cho học viên (FR-DATA-006).");

        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email học viên không đúng định dạng.");

        RuleFor(x => x.PhoneNumber)
            .Matches(@"^[0-9+\-\s()]{8,20}$").When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))
            .WithMessage("Số điện thoại học viên không hợp lệ.");
    }
}

public sealed class CreateStudentCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<CreateStudentCommand, Guid>
{
    public Task<Guid> Handle(CreateStudentCommand request, CancellationToken cancellationToken)
        => personnelService.CreateStudentAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Personnel.ManageStudents)]
public sealed record UpdateStudentProfileCommand(
    Guid StudentId,
    string FullName,
    DateOnly DateOfBirth,
    Gender Gender,
    string Hometown,
    string? PhoneNumber,
    string? Email,
    Guid? UserId = null) : ICommand, ITransactionalCommand;

public sealed class UpdateStudentProfileCommandValidator : AbstractValidator<UpdateStudentProfileCommand>
{
    public UpdateStudentProfileCommandValidator()
    {
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Họ và tên học viên không được để trống.").MaximumLength(200);
        RuleFor(x => x.Hometown).NotEmpty().WithMessage("Quê quán không được để trống.").MaximumLength(250);
        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email không đúng định dạng.");
    }
}

public sealed class UpdateStudentProfileCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<UpdateStudentProfileCommand>
{
    public Task Handle(UpdateStudentProfileCommand request, CancellationToken cancellationToken)
        => personnelService.UpdateStudentProfileAsync(request, cancellationToken);
}

/// <summary>
/// Changes student academic status (Studying, OnLeave, DroppedOut, Graduated) with mandatory date and reason (FR-DATA-003).
/// </summary>
[RequirePermission(PermissionCatalog.Personnel.ManageStudents)]
public sealed record ChangeStudentStatusCommand(
    Guid StudentId,
    StudentStatus NewStatus,
    DateOnly EffectiveDate,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class ChangeStudentStatusCommandValidator : AbstractValidator<ChangeStudentStatusCommand>
{
    public ChangeStudentStatusCommandValidator()
    {
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do khi thay đổi trạng thái học tập của học viên (FR-DATA-003).")
            .MaximumLength(500);
    }
}

public sealed class ChangeStudentStatusCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<ChangeStudentStatusCommand>
{
    public Task Handle(ChangeStudentStatusCommand request, CancellationToken cancellationToken)
        => personnelService.ChangeStudentStatusAsync(request, cancellationToken);
}

/// <summary>
/// Transfers a student immediately from their current PLATOON to a new PLATOON while preserving full membership history (FR-DATA-006, FR-DATA-007).
/// </summary>
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ManageStudents,
    PermissionCatalog.Personnel.ManageClasses)]
public sealed record TransferStudentPlatoonCommand(
    Guid StudentId,
    Guid NewPlatoonClassId,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class TransferStudentPlatoonCommandValidator : AbstractValidator<TransferStudentPlatoonCommand>
{
    public TransferStudentPlatoonCommandValidator()
    {
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.NewPlatoonClassId).NotEmpty().WithMessage("Vui lòng chọn trung đội/lớp quản lý chuyển đến.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập quyết định/lý do chuyển lớp.")
            .MaximumLength(500);
    }
}

public sealed class TransferStudentPlatoonCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<TransferStudentPlatoonCommand>
{
    public Task Handle(TransferStudentPlatoonCommand request, CancellationToken cancellationToken)
        => personnelService.TransferStudentPlatoonAsync(request, cancellationToken);
}
