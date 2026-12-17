using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Academic;

// 1. Academic Years
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Academic.ViewCatalog,
    PermissionCatalog.Academic.ManageCatalog,
    PermissionCatalog.Academic.ManageCourseOfferings)]
public sealed record GetAcademicYearsQuery(bool IncludeInactive = true)
    : IQuery<IReadOnlyList<AcademicYearItemDto>>;

public sealed class GetAcademicYearsQueryHandler(IAcademicService academicService)
    : IRequestHandler<GetAcademicYearsQuery, IReadOnlyList<AcademicYearItemDto>>
{
    public Task<IReadOnlyList<AcademicYearItemDto>> Handle(GetAcademicYearsQuery request, CancellationToken cancellationToken)
        => academicService.GetAcademicYearsAsync(request.IncludeInactive, cancellationToken);
}

[RequirePermission(PermissionCatalog.Academic.ManageCatalog)]
public sealed record CreateAcademicYearCommand(
    string Code,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateAcademicYearCommandValidator : AbstractValidator<CreateAcademicYearCommand>
{
    public CreateAcademicYearCommandValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Mã năm học không được để trống (ví dụ: 2026-2027).")
            .MaximumLength(32)
            .Matches("^[a-zA-Z0-9_-]+$").WithMessage("Mã năm học chỉ gồm chữ cái không dấu, số, dấu gạch ngang hoặc gạch dưới.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Tên năm học không được để trống.")
            .MaximumLength(150);

        RuleFor(x => x.EndDate)
            .GreaterThan(x => x.StartDate)
            .WithMessage("Ngày kết thúc năm học phải lớn hơn ngày bắt đầu.");
    }
}

public sealed class CreateAcademicYearCommandHandler(IAcademicService academicService)
    : IRequestHandler<CreateAcademicYearCommand, Guid>
{
    public Task<Guid> Handle(CreateAcademicYearCommand request, CancellationToken cancellationToken)
        => academicService.CreateAcademicYearAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Academic.ManageCatalog)]
public sealed record UpdateAcademicYearCommand(
    Guid AcademicYearId,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent,
    bool IsActive) : ICommand, ITransactionalCommand;

public sealed class UpdateAcademicYearCommandValidator : AbstractValidator<UpdateAcademicYearCommand>
{
    public UpdateAcademicYearCommandValidator()
    {
        RuleFor(x => x.AcademicYearId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên năm học không được để trống.").MaximumLength(150);
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate).WithMessage("Ngày kết thúc phải lớn hơn ngày bắt đầu.");
    }
}

public sealed class UpdateAcademicYearCommandHandler(IAcademicService academicService)
    : IRequestHandler<UpdateAcademicYearCommand>
{
    public Task Handle(UpdateAcademicYearCommand request, CancellationToken cancellationToken)
        => academicService.UpdateAcademicYearAsync(request, cancellationToken);
}

// 2. Semesters
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Academic.ViewCatalog,
    PermissionCatalog.Academic.ManageCatalog,
    PermissionCatalog.Academic.ManageCourseOfferings)]
public sealed record GetSemestersQuery(Guid? AcademicYearId = null, bool IncludeInactive = true)
    : IQuery<IReadOnlyList<SemesterItemDto>>;

public sealed class GetSemestersQueryHandler(IAcademicService academicService)
    : IRequestHandler<GetSemestersQuery, IReadOnlyList<SemesterItemDto>>
{
    public Task<IReadOnlyList<SemesterItemDto>> Handle(GetSemestersQuery request, CancellationToken cancellationToken)
        => academicService.GetSemestersAsync(request.AcademicYearId, request.IncludeInactive, cancellationToken);
}

[RequirePermission(PermissionCatalog.Academic.ManageCatalog)]
public sealed record CreateSemesterCommand(
    Guid AcademicYearId,
    string Code,
    string Name,
    int TermNumber,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateSemesterCommandValidator : AbstractValidator<CreateSemesterCommand>
{
    public CreateSemesterCommandValidator()
    {
        RuleFor(x => x.AcademicYearId).NotEmpty().WithMessage("Bắt buộc chọn Năm học.");
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Mã học kỳ không được để trống.")
            .MaximumLength(40)
            .Matches("^[a-zA-Z0-9_-]+$").WithMessage("Mã học kỳ chỉ gồm chữ cái không dấu, số, dấu gạch ngang hoặc gạch dưới.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên học kỳ không được để trống.").MaximumLength(150);
        RuleFor(x => x.TermNumber).InclusiveBetween(1, 4).WithMessage("Thứ tự học kỳ trong năm phải từ 1 đến 4.");
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate).WithMessage("Ngày kết thúc học kỳ phải lớn hơn ngày bắt đầu.");
    }
}

public sealed class CreateSemesterCommandHandler(IAcademicService academicService)
    : IRequestHandler<CreateSemesterCommand, Guid>
{
    public Task<Guid> Handle(CreateSemesterCommand request, CancellationToken cancellationToken)
        => academicService.CreateSemesterAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Academic.ManageCatalog)]
public sealed record UpdateSemesterCommand(
    Guid SemesterId,
    string Name,
    int TermNumber,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsCurrent,
    bool IsActive) : ICommand, ITransactionalCommand;

public sealed class UpdateSemesterCommandValidator : AbstractValidator<UpdateSemesterCommand>
{
    public UpdateSemesterCommandValidator()
    {
        RuleFor(x => x.SemesterId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên học kỳ không được để trống.").MaximumLength(150);
        RuleFor(x => x.TermNumber).InclusiveBetween(1, 4);
        RuleFor(x => x.EndDate).GreaterThan(x => x.StartDate).WithMessage("Ngày kết thúc phải lớn hơn ngày bắt đầu.");
    }
}

public sealed class UpdateSemesterCommandHandler(IAcademicService academicService)
    : IRequestHandler<UpdateSemesterCommand>
{
    public Task Handle(UpdateSemesterCommand request, CancellationToken cancellationToken)
        => academicService.UpdateSemesterAsync(request, cancellationToken);
}

// 3. Subjects (User-entered or system-generated unique Code per FR-DATA-009; no credits/hours per SOURCE_REQUIREMENTS 3.2)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Academic.ViewCatalog,
    PermissionCatalog.Academic.ManageCatalog,
    PermissionCatalog.Academic.ManageCourseOfferings)]
public sealed record GetSubjectsPagedQuery : PagedQuery<SubjectItemDto>
{
    public Guid? FacultyIdFilter { get; init; }
    public bool? ActiveOnly { get; init; }
}

public sealed class GetSubjectsPagedQueryHandler(IAcademicService academicService)
    : IRequestHandler<GetSubjectsPagedQuery, PagedResult<SubjectItemDto>>
{
    public Task<PagedResult<SubjectItemDto>> Handle(GetSubjectsPagedQuery request, CancellationToken cancellationToken)
        => academicService.GetSubjectsPagedAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Academic.ManageCatalog)]
public sealed record CreateSubjectCommand(
    string? Code,
    string Name,
    Guid FacultyId,
    bool DefaultHasPractice,
    string? Description) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateSubjectCommandValidator : AbstractValidator<CreateSubjectCommand>
{
    public CreateSubjectCommandValidator()
    {
        RuleFor(x => x.Code)
            .MaximumLength(40)
            .Matches("^[a-zA-Z0-9_-]+$").When(x => !string.IsNullOrWhiteSpace(x.Code))
            .WithMessage("Mã môn học chỉ gồm chữ cái không dấu, số, dấu gạch ngang hoặc gạch dưới.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Tên môn học không được để trống.")
            .MaximumLength(200);

        RuleFor(x => x.FacultyId)
            .NotEmpty().WithMessage("Bắt buộc chọn Khoa phụ trách môn học.");
    }
}

public sealed class CreateSubjectCommandHandler(IAcademicService academicService)
    : IRequestHandler<CreateSubjectCommand, Guid>
{
    public Task<Guid> Handle(CreateSubjectCommand request, CancellationToken cancellationToken)
        => academicService.CreateSubjectAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Academic.ManageCatalog)]
public sealed record UpdateSubjectCommand(
    Guid SubjectId,
    string Name,
    Guid FacultyId,
    bool DefaultHasPractice,
    string? Description,
    bool IsActive) : ICommand, ITransactionalCommand;

public sealed class UpdateSubjectCommandValidator : AbstractValidator<UpdateSubjectCommand>
{
    public UpdateSubjectCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên môn học không được để trống.").MaximumLength(200);
        RuleFor(x => x.FacultyId).NotEmpty().WithMessage("Bắt buộc chọn Khoa phụ trách môn học.");
    }
}

public sealed class UpdateSubjectCommandHandler(IAcademicService academicService)
    : IRequestHandler<UpdateSubjectCommand>
{
    public Task Handle(UpdateSubjectCommand request, CancellationToken cancellationToken)
        => academicService.UpdateSubjectAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Academic.ManageCatalog)]
public sealed record DeleteSubjectCommand(Guid SubjectId, string Reason) : ICommand, ITransactionalCommand;

public sealed class DeleteSubjectCommandValidator : AbstractValidator<DeleteSubjectCommand>
{
    public DeleteSubjectCommandValidator()
    {
        RuleFor(x => x.SubjectId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Bắt buộc nhập lý do khi xóa mềm môn học.");
    }
}

public sealed class DeleteSubjectCommandHandler(IAcademicService academicService)
    : IRequestHandler<DeleteSubjectCommand>
{
    public Task Handle(DeleteSubjectCommand request, CancellationToken cancellationToken)
        => academicService.DeleteSubjectAsync(request.SubjectId, request.Reason, cancellationToken);
}
