using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Personnel;

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ViewClasses,
    PermissionCatalog.Personnel.ManageClasses,
    PermissionCatalog.Personnel.ManageHomeroom)]
public sealed record GetClassesPagedQuery : PagedQuery<SchoolClassListItemDto>
{
    public ClassType? TypeFilter { get; init; }
    public bool? ActiveOnly { get; init; }
}

public sealed class GetClassesPagedQueryHandler(IPersonnelService personnelService)
    : IRequestHandler<GetClassesPagedQuery, PagedResult<SchoolClassListItemDto>>
{
    public Task<PagedResult<SchoolClassListItemDto>> Handle(GetClassesPagedQuery request, CancellationToken cancellationToken)
        => personnelService.GetClassesPagedAsync(request, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ViewClasses,
    PermissionCatalog.Personnel.ManageClasses,
    PermissionCatalog.Personnel.ManageHomeroom)]
public sealed record GetClassDetailQuery(Guid ClassId) : IQuery<SchoolClassDetailDto>;

public sealed class GetClassDetailQueryHandler(IPersonnelService personnelService)
    : IRequestHandler<GetClassDetailQuery, SchoolClassDetailDto>
{
    public Task<SchoolClassDetailDto> Handle(GetClassDetailQuery request, CancellationToken cancellationToken)
        => personnelService.GetClassDetailAsync(request.ClassId, cancellationToken);
}

/// <summary>
/// Creates a PLATOON or CUSTOM class. If Code is null/empty, the system generates a unique code automatically (FR-DATA-009).
/// </summary>
[RequirePermission(PermissionCatalog.Personnel.ManageClasses)]
public sealed record CreateClassCommand(
    string? Code,
    string Name,
    ClassType Type,
    string? CohortName,
    string? Description) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateClassCommandValidator : AbstractValidator<CreateClassCommand>
{
    public CreateClassCommandValidator()
    {
        RuleFor(x => x.Code)
            .MaximumLength(40)
            .Matches("^[a-zA-Z0-9_-]+$").When(x => !string.IsNullOrWhiteSpace(x.Code))
            .WithMessage("Mã lớp chỉ gồm chữ cái không dấu, số, dấu gạch ngang hoặc gạch dưới.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Tên lớp không được để trống.")
            .MaximumLength(200);
    }
}

public sealed class CreateClassCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<CreateClassCommand, Guid>
{
    public Task<Guid> Handle(CreateClassCommand request, CancellationToken cancellationToken)
        => personnelService.CreateClassAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Personnel.ManageClasses)]
public sealed record UpdateClassCommand(
    Guid ClassId,
    string Name,
    string? CohortName,
    string? Description,
    bool IsActive) : ICommand, ITransactionalCommand;

public sealed class UpdateClassCommandValidator : AbstractValidator<UpdateClassCommand>
{
    public UpdateClassCommandValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên lớp không được để trống.").MaximumLength(200);
    }
}

public sealed class UpdateClassCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<UpdateClassCommand>
{
    public Task Handle(UpdateClassCommand request, CancellationToken cancellationToken)
        => personnelService.UpdateClassAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Personnel.ManageClasses)]
public sealed record DeleteClassCommand(Guid ClassId, string Reason) : ICommand, ITransactionalCommand;

public sealed class DeleteClassCommandValidator : AbstractValidator<DeleteClassCommand>
{
    public DeleteClassCommandValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Bắt buộc nhập lý do khi xóa mềm lớp.");
    }
}

public sealed class DeleteClassCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<DeleteClassCommand>
{
    public Task Handle(DeleteClassCommand request, CancellationToken cancellationToken)
        => personnelService.DeleteClassAsync(request.ClassId, request.Reason, cancellationToken);
}

// Custom Class Memberships (FR-DATA-006, FR-DATA-007)
[RequirePermission(PermissionCatalog.Personnel.ManageClasses)]
public sealed record AddStudentToCustomClassCommand(
    Guid ClassId,
    Guid StudentId,
    string? Reason) : ICommand<Guid>, ITransactionalCommand;

public sealed class AddStudentToCustomClassCommandValidator : AbstractValidator<AddStudentToCustomClassCommand>
{
    public AddStudentToCustomClassCommandValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.StudentId).NotEmpty();
    }
}

public sealed class AddStudentToCustomClassCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<AddStudentToCustomClassCommand, Guid>
{
    public Task<Guid> Handle(AddStudentToCustomClassCommand request, CancellationToken cancellationToken)
        => personnelService.AddStudentToCustomClassAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Personnel.ManageClasses)]
public sealed record EndCustomClassMembershipCommand(
    Guid MembershipId,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class EndCustomClassMembershipCommandValidator : AbstractValidator<EndCustomClassMembershipCommand>
{
    public EndCustomClassMembershipCommandValidator()
    {
        RuleFor(x => x.MembershipId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Bắt buộc nhập lý do kết thúc thành viên lớp chuyên đề (CUSTOM).");
    }
}

public sealed class EndCustomClassMembershipCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<EndCustomClassMembershipCommand>
{
    public Task Handle(EndCustomClassMembershipCommand request, CancellationToken cancellationToken)
        => personnelService.EndCustomClassMembershipAsync(request, cancellationToken);
}

// Homeroom Teacher Assignments (FR-DATA-007, FR-DATA-008)
[RequirePermission(PermissionCatalog.Personnel.ManageHomeroom)]
public sealed record AssignHomeroomTeacherCommand(
    Guid ClassId,
    Guid StaffId,
    string Reason) : ICommand<Guid>, ITransactionalCommand;

public sealed class AssignHomeroomTeacherCommandValidator : AbstractValidator<AssignHomeroomTeacherCommand>
{
    public AssignHomeroomTeacherCommandValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.StaffId).NotEmpty().WithMessage("Vui lòng chọn cán bộ chủ nhiệm.");
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Bắt buộc nhập căn cứ/lý do phân công chủ nhiệm.");
    }
}

public sealed class AssignHomeroomTeacherCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<AssignHomeroomTeacherCommand, Guid>
{
    public Task<Guid> Handle(AssignHomeroomTeacherCommand request, CancellationToken cancellationToken)
        => personnelService.AssignHomeroomTeacherAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Personnel.ManageHomeroom)]
public sealed record EndHomeroomAssignmentCommand(
    Guid ClassId,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class EndHomeroomAssignmentCommandValidator : AbstractValidator<EndHomeroomAssignmentCommand>
{
    public EndHomeroomAssignmentCommandValidator()
    {
        RuleFor(x => x.ClassId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Bắt buộc nhập lý do kết thúc phân công chủ nhiệm.");
    }
}

public sealed class EndHomeroomAssignmentCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<EndHomeroomAssignmentCommand>
{
    public Task Handle(EndHomeroomAssignmentCommand request, CancellationToken cancellationToken)
        => personnelService.EndHomeroomAssignmentAsync(request, cancellationToken);
}
