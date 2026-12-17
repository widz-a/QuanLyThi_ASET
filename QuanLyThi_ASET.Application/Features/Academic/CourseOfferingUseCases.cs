using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Academic;

// 1. Preview live class roster before opening Course Offering (FR-ACA-004, Workflow 1 Step 5-6)
[RequirePermission(PermissionCatalog.Academic.ManageCourseOfferings)]
public sealed record PreviewClassCurrentRosterQuery(Guid ClassId)
    : IQuery<IReadOnlyList<ClassRosterCandidateDto>>;

public sealed class PreviewClassCurrentRosterQueryHandler(IAcademicService academicService)
    : IRequestHandler<PreviewClassCurrentRosterQuery, IReadOnlyList<ClassRosterCandidateDto>>
{
    public Task<IReadOnlyList<ClassRosterCandidateDto>> Handle(
        PreviewClassCurrentRosterQuery request,
        CancellationToken cancellationToken)
        => academicService.PreviewClassCurrentRosterAsync(request.ClassId, cancellationToken);
}

// 2. Paged Course Offerings Query (strictly filtered by Actor's Data Scope)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Academic.ViewCatalog,
    PermissionCatalog.Academic.ManageCourseOfferings,
    PermissionCatalog.Academic.EditCourseRoster)]
public sealed record GetCourseOfferingsPagedQuery : PagedQuery<CourseOfferingListItemDto>
{
    public Guid? AcademicYearIdFilter { get; init; }
    public Guid? SemesterIdFilter { get; init; }
    public Guid? SubjectIdFilter { get; init; }
    public Guid? ClassIdFilter { get; init; }
    public Guid? FacultyIdFilter { get; init; }
    public CourseOfferingStatus? StatusFilter { get; init; }
}

public sealed class GetCourseOfferingsPagedQueryHandler(IAcademicService academicService)
    : IRequestHandler<GetCourseOfferingsPagedQuery, PagedResult<CourseOfferingListItemDto>>
{
    public Task<PagedResult<CourseOfferingListItemDto>> Handle(
        GetCourseOfferingsPagedQuery request,
        CancellationToken cancellationToken)
        => academicService.GetCourseOfferingsPagedAsync(request, cancellationToken);
}

// 3. Course Offering Detail (Metadata + Lecturers + Roster Snapshot + Roster Change History)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Academic.ViewCatalog,
    PermissionCatalog.Academic.ManageCourseOfferings,
    PermissionCatalog.Academic.EditCourseRoster)]
public sealed record GetCourseOfferingDetailQuery(Guid CourseOfferingId)
    : IQuery<CourseOfferingDetailDto>;

public sealed class GetCourseOfferingDetailQueryHandler(IAcademicService academicService)
    : IRequestHandler<GetCourseOfferingDetailQuery, CourseOfferingDetailDto>
{
    public Task<CourseOfferingDetailDto> Handle(
        GetCourseOfferingDetailQuery request,
        CancellationToken cancellationToken)
        => academicService.GetCourseOfferingDetailAsync(request.CourseOfferingId, cancellationToken);
}

// 4. Open / Create Course Offering (QLĐT only per FR-ACA-001..004, Workflow 1)
[RequirePermission(PermissionCatalog.Academic.ManageCourseOfferings)]
public sealed record OpenCourseOfferingCommand(
    string? Code,
    Guid SemesterId,
    Guid SubjectId,
    Guid ClassId,
    Guid MainLecturerId,
    IReadOnlyList<Guid> SupportingLecturerIds,
    IReadOnlyList<Guid>? ConfirmedStudentIds = null,
    bool? HasPracticeOverride = null,
    bool OpenImmediately = true,
    string? Notes = null) : ICommand<Guid>, ITransactionalCommand;

public sealed class OpenCourseOfferingCommandValidator : AbstractValidator<OpenCourseOfferingCommand>
{
    public OpenCourseOfferingCommandValidator()
    {
        RuleFor(x => x.Code)
            .MaximumLength(80)
            .Matches("^[a-zA-Z0-9_-]+$").When(x => !string.IsNullOrWhiteSpace(x.Code))
            .WithMessage("Mã học phần chỉ gồm chữ cái không dấu, số, gạch ngang hoặc gạch dưới.");

        RuleFor(x => x.SemesterId).NotEmpty().WithMessage("Bắt buộc chọn Học kỳ.");
        RuleFor(x => x.SubjectId).NotEmpty().WithMessage("Bắt buộc chọn Môn học.");
        RuleFor(x => x.ClassId).NotEmpty().WithMessage("Bắt buộc chọn Lớp (PLATOON hoặc CUSTOM).");
        RuleFor(x => x.MainLecturerId).NotEmpty().WithMessage("Bắt buộc chọn 1 Giảng viên chính (FR-ACA-003).");

        RuleFor(x => x)
            .Must(x => x.SupportingLecturerIds is null || !x.SupportingLecturerIds.Contains(x.MainLecturerId))
            .WithMessage("Giảng viên chính không được trùng trong danh sách Giảng viên hỗ trợ.");
    }
}

public sealed class OpenCourseOfferingCommandHandler(IAcademicService academicService)
    : IRequestHandler<OpenCourseOfferingCommand, Guid>
{
    public Task<Guid> Handle(OpenCourseOfferingCommand request, CancellationToken cancellationToken)
        => academicService.OpenCourseOfferingAsync(request, cancellationToken);
}

// 5. Update Course Offering Lecturers (1 Main + N Supporting, syncs [Identity] Data Scopes)
[RequirePermission(PermissionCatalog.Academic.ManageCourseOfferings)]
public sealed record UpdateCourseOfferingLecturersCommand(
    Guid CourseOfferingId,
    Guid MainLecturerId,
    IReadOnlyList<Guid> SupportingLecturerIds,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class UpdateCourseOfferingLecturersCommandValidator : AbstractValidator<UpdateCourseOfferingLecturersCommand>
{
    public UpdateCourseOfferingLecturersCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId).NotEmpty();
        RuleFor(x => x.MainLecturerId).NotEmpty().WithMessage("Bắt buộc chọn 1 Giảng viên chính.");
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Bắt buộc nhập lý do khi thay đổi phân công giảng viên học phần.");
        RuleFor(x => x)
            .Must(x => x.SupportingLecturerIds is null || !x.SupportingLecturerIds.Contains(x.MainLecturerId))
            .WithMessage("Giảng viên chính không được trùng trong danh sách Giảng viên hỗ trợ.");
    }
}

public sealed class UpdateCourseOfferingLecturersCommandHandler(IAcademicService academicService)
    : IRequestHandler<UpdateCourseOfferingLecturersCommand>
{
    public Task Handle(UpdateCourseOfferingLecturersCommand request, CancellationToken cancellationToken)
        => academicService.UpdateCourseOfferingLecturersAsync(request, cancellationToken);
}

// 6. Transition Course Offering Lifecycle State (DRAFT -> OPEN -> TEACHING -> EXAMINATION -> FINALIZING -> COMPLETED -> CLOSED)
[RequirePermission(PermissionCatalog.Academic.ManageCourseOfferings)]
public sealed record TransitionCourseOfferingStatusCommand(
    Guid CourseOfferingId,
    CourseOfferingStatus TargetStatus,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class TransitionCourseOfferingStatusCommandValidator : AbstractValidator<TransitionCourseOfferingStatusCommand>
{
    public TransitionCourseOfferingStatusCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Bắt buộc nhập ghi chú/lý do khi chuyển trạng thái học phần.");
    }
}

public sealed class TransitionCourseOfferingStatusCommandHandler(IAcademicService academicService)
    : IRequestHandler<TransitionCourseOfferingStatusCommand>
{
    public Task Handle(TransitionCourseOfferingStatusCommand request, CancellationToken cancellationToken)
        => academicService.TransitionCourseOfferingStatusAsync(request, cancellationToken);
}

// 7. Edit Roster: Add / Reinstate Student (QLĐT and PQLHV per FR-ACA-005)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Academic.ManageCourseOfferings,
    PermissionCatalog.Academic.EditCourseRoster)]
public sealed record AddStudentToCourseRosterCommand(
    Guid CourseOfferingId,
    Guid StudentId,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class AddStudentToCourseRosterCommandValidator : AbstractValidator<AddStudentToCourseRosterCommand>
{
    public AddStudentToCourseRosterCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId).NotEmpty();
        RuleFor(x => x.StudentId).NotEmpty().WithMessage("Vui lòng chọn học viên cần bổ sung vào roster.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do khi chỉnh sửa danh sách học viên học phần (FR-ACA-005).")
            .MaximumLength(500);
    }
}

public sealed class AddStudentToCourseRosterCommandHandler(IAcademicService academicService)
    : IRequestHandler<AddStudentToCourseRosterCommand>
{
    public Task Handle(AddStudentToCourseRosterCommand request, CancellationToken cancellationToken)
        => academicService.AddStudentToCourseRosterAsync(request, cancellationToken);
}

// 8. Edit Roster: Remove Student without deleting history (QLĐT and PQLHV per FR-ACA-005)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.Academic.ManageCourseOfferings,
    PermissionCatalog.Academic.EditCourseRoster)]
public sealed record RemoveStudentFromCourseRosterCommand(
    Guid CourseOfferingId,
    Guid StudentId,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class RemoveStudentFromCourseRosterCommandValidator : AbstractValidator<RemoveStudentFromCourseRosterCommand>
{
    public RemoveStudentFromCourseRosterCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId).NotEmpty();
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do khi rút học viên khỏi roster học phần (FR-ACA-005).")
            .MaximumLength(500);
    }
}

public sealed class RemoveStudentFromCourseRosterCommandHandler(IAcademicService academicService)
    : IRequestHandler<RemoveStudentFromCourseRosterCommand>
{
    public Task Handle(RemoveStudentFromCourseRosterCommand request, CancellationToken cancellationToken)
        => academicService.RemoveStudentFromCourseRosterAsync(request, cancellationToken);
}

// 9. Per-student Completion / Debt Tracking (FR-ACA-009)
[RequirePermission(PermissionCatalog.Academic.ManageCourseOfferings)]
public sealed record UpdateStudentCourseCompletionStatusCommand(
    Guid CourseOfferingId,
    Guid StudentId,
    StudentCourseCompletionStatus NewCompletionStatus,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class UpdateStudentCourseCompletionStatusCommandValidator : AbstractValidator<UpdateStudentCourseCompletionStatusCommand>
{
    public UpdateStudentCourseCompletionStatusCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId).NotEmpty();
        RuleFor(x => x.StudentId).NotEmpty();
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Bắt buộc nhập ghi chú/lý do khi cập nhật trạng thái hoàn thành/nợ điểm của học viên.");
    }
}

public sealed class UpdateStudentCourseCompletionStatusCommandHandler(IAcademicService academicService)
    : IRequestHandler<UpdateStudentCourseCompletionStatusCommand>
{
    public Task Handle(UpdateStudentCourseCompletionStatusCommand request, CancellationToken cancellationToken)
        => academicService.UpdateStudentCompletionStatusAsync(request, cancellationToken);
}
