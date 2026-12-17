using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Personnel;

// 1. Faculties
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ViewFacultiesAndLecturers,
    PermissionCatalog.Personnel.ManageFaculties,
    PermissionCatalog.Personnel.ManageFacultyLecturers)]
public sealed record GetFacultiesQuery(string? SearchTerm = null, bool IncludeInactive = true)
    : IQuery<IReadOnlyList<FacultyItemDto>>;

public sealed class GetFacultiesQueryHandler(IPersonnelService personnelService)
    : IRequestHandler<GetFacultiesQuery, IReadOnlyList<FacultyItemDto>>
{
    public Task<IReadOnlyList<FacultyItemDto>> Handle(GetFacultiesQuery request, CancellationToken cancellationToken)
        => personnelService.GetFacultiesAsync(request.SearchTerm, request.IncludeInactive, cancellationToken);
}

[RequirePermission(PermissionCatalog.Personnel.ManageFaculties)]
public sealed record CreateFacultyCommand(
    string Code,
    string Name,
    string? Description) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateFacultyCommandValidator : AbstractValidator<CreateFacultyCommand>
{
    public CreateFacultyCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Mã khoa không được để trống.")
            .MaximumLength(32)
            .Matches("^[a-zA-Z0-9_-]+$").WithMessage("Mã khoa chỉ gồm chữ cái không dấu, số, gạch ngang hoặc gạch dưới.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Tên khoa không được để trống.")
            .MaximumLength(200);
    }
}

public sealed class CreateFacultyCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<CreateFacultyCommand, Guid>
{
    public Task<Guid> Handle(CreateFacultyCommand request, CancellationToken cancellationToken)
        => personnelService.CreateFacultyAsync(request, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ManageFaculties,
    PermissionCatalog.Personnel.ManageFacultyLecturers)]
public sealed record UpdateFacultyCommand(
    Guid FacultyId,
    string Name,
    string? Description,
    bool IsActive) : ICommand, ITransactionalCommand;

public sealed class UpdateFacultyCommandValidator : AbstractValidator<UpdateFacultyCommand>
{
    public UpdateFacultyCommandValidator()
    {
        RuleFor(x => x.FacultyId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên khoa không được để trống.").MaximumLength(200);
    }
}

public sealed class UpdateFacultyCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<UpdateFacultyCommand>
{
    public Task Handle(UpdateFacultyCommand request, CancellationToken cancellationToken)
        => personnelService.UpdateFacultyAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Personnel.ManageFaculties)]
public sealed record DeleteFacultyCommand(Guid FacultyId, string Reason) : ICommand, ITransactionalCommand;

public sealed class DeleteFacultyCommandValidator : AbstractValidator<DeleteFacultyCommand>
{
    public DeleteFacultyCommandValidator()
    {
        RuleFor(x => x.FacultyId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Bắt buộc nhập lý do khi xóa mềm danh mục Khoa.");
    }
}

public sealed class DeleteFacultyCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<DeleteFacultyCommand>
{
    public Task Handle(DeleteFacultyCommand request, CancellationToken cancellationToken)
        => personnelService.DeleteFacultyAsync(request.FacultyId, request.Reason, cancellationToken);
}

// 2. Staff Lookup & Creation (for Homeroom officers, Invigilators, and General Staff)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ManageHomeroom,
    PermissionCatalog.Personnel.ManageFaculties,
    PermissionCatalog.Personnel.ManageFacultyLecturers,
    PermissionCatalog.Identity.ManageStaffAccounts)]
public sealed record GetStaffLookupQuery(string? SearchTerm = null, bool ActiveOnly = true)
    : IQuery<IReadOnlyList<StaffLookupItemDto>>;

public sealed class GetStaffLookupQueryHandler(IPersonnelService personnelService)
    : IRequestHandler<GetStaffLookupQuery, IReadOnlyList<StaffLookupItemDto>>
{
    public Task<IReadOnlyList<StaffLookupItemDto>> Handle(GetStaffLookupQuery request, CancellationToken cancellationToken)
        => personnelService.GetStaffListAsync(request.SearchTerm, request.ActiveOnly, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ManageHomeroom,
    PermissionCatalog.Personnel.ManageFaculties,
    PermissionCatalog.Identity.ManageStaffAccounts)]
public sealed record CreateStaffProfileCommand(
    string StaffCode,
    string FullName,
    Gender Gender,
    DateOnly? DateOfBirth,
    string? Email,
    string? PhoneNumber,
    string UnitName,
    string? PositionTitle,
    Guid? UserId) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateStaffProfileCommandValidator : AbstractValidator<CreateStaffProfileCommand>
{
    public CreateStaffProfileCommandValidator()
    {
        RuleFor(x => x.StaffCode).NotEmpty().WithMessage("Mã cán bộ không được để trống.").MaximumLength(50);
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Họ và tên cán bộ không được để trống.").MaximumLength(200);
        RuleFor(x => x.UnitName).NotEmpty().WithMessage("Đơn vị công tác không được để trống.").MaximumLength(200);
        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email không đúng định dạng.");
    }
}

public sealed class CreateStaffProfileCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<CreateStaffProfileCommand, Guid>
{
    public Task<Guid> Handle(CreateStaffProfileCommand request, CancellationToken cancellationToken)
        => personnelService.CreateStaffProfileAsync(request, cancellationToken);
}

// 3. Lecturers (each Lecturer belongs to EXACTLY ONE Faculty per FR-DATA-004)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ViewFacultiesAndLecturers,
    PermissionCatalog.Personnel.ManageFacultyLecturers,
    PermissionCatalog.Personnel.ManageFaculties)]
public sealed record GetLecturersPagedQuery : PagedQuery<LecturerItemDto>
{
    public Guid? FacultyIdFilter { get; init; }
    public bool? ActiveOnly { get; init; }
}

public sealed class GetLecturersPagedQueryHandler(IPersonnelService personnelService)
    : IRequestHandler<GetLecturersPagedQuery, PagedResult<LecturerItemDto>>
{
    public Task<PagedResult<LecturerItemDto>> Handle(GetLecturersPagedQuery request, CancellationToken cancellationToken)
        => personnelService.GetLecturersPagedAsync(request, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ManageFacultyLecturers,
    PermissionCatalog.Personnel.ManageFaculties)]
public sealed record CreateLecturerCommand(
    string StaffCode,
    string FullName,
    Gender Gender,
    DateOnly? DateOfBirth,
    string? Email,
    string? PhoneNumber,
    Guid FacultyId,
    string? PositionTitle,
    string? AcademicTitle,
    string? Specialization,
    Guid? UserId) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateLecturerCommandValidator : AbstractValidator<CreateLecturerCommand>
{
    public CreateLecturerCommandValidator()
    {
        RuleFor(x => x.StaffCode).NotEmpty().WithMessage("Mã giảng viên/cán bộ không được để trống.").MaximumLength(50);
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Họ và tên giảng viên không được để trống.").MaximumLength(200);
        RuleFor(x => x.FacultyId).NotEmpty().WithMessage("Bắt buộc chọn Khoa quản lý giảng viên (FR-DATA-004).");
        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email giảng viên không đúng định dạng.");
    }
}

public sealed class CreateLecturerCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<CreateLecturerCommand, Guid>
{
    public Task<Guid> Handle(CreateLecturerCommand request, CancellationToken cancellationToken)
        => personnelService.CreateLecturerAsync(request, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Personnel.ManageFacultyLecturers,
    PermissionCatalog.Personnel.ManageFaculties)]
public sealed record UpdateLecturerCommand(
    Guid LecturerId,
    string FullName,
    Gender Gender,
    DateOnly? DateOfBirth,
    string? Email,
    string? PhoneNumber,
    Guid FacultyId,
    string? PositionTitle,
    string? AcademicTitle,
    string? Specialization,
    Guid? UserId,
    bool IsActive) : ICommand, ITransactionalCommand;

public sealed class UpdateLecturerCommandValidator : AbstractValidator<UpdateLecturerCommand>
{
    public UpdateLecturerCommandValidator()
    {
        RuleFor(x => x.LecturerId).NotEmpty();
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Họ và tên giảng viên không được để trống.").MaximumLength(200);
        RuleFor(x => x.FacultyId).NotEmpty().WithMessage("Giảng viên bắt buộc thuộc đúng một Khoa (FR-DATA-004).");
        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email không đúng định dạng.");
    }
}

public sealed class UpdateLecturerCommandHandler(IPersonnelService personnelService)
    : IRequestHandler<UpdateLecturerCommand>
{
    public Task Handle(UpdateLecturerCommand request, CancellationToken cancellationToken)
        => personnelService.UpdateLecturerAsync(request, cancellationToken);
}
