using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Academic;

// =========================================================================
// 1. QUERIES (View KPIs, Manageable Offerings, Paged Reviews, Detail, Snapshot & Excel/PDF Export)
// =========================================================================

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Eligibility.View,
    PermissionCatalog.Eligibility.Manage,
    PermissionCatalog.Eligibility.Approve)]
public sealed record GetEligibilityOverviewQuery(
    Guid? AcademicYearIdFilter = null,
    Guid? SemesterIdFilter = null,
    Guid? FacultyIdFilter = null,
    Guid? ClassIdFilter = null) : IQuery<EligibilityOverviewKpiDto>;

public sealed class GetEligibilityOverviewQueryHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<GetEligibilityOverviewQuery, EligibilityOverviewKpiDto>
{
    public Task<EligibilityOverviewKpiDto> Handle(
        GetEligibilityOverviewQuery request,
        CancellationToken cancellationToken)
        => eligibilityService.GetOverviewKpisAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Eligibility.Manage)]
public sealed record GetEligibilityManageableOfferingsQuery(Guid? SemesterIdFilter = null)
    : IQuery<IReadOnlyList<EligibilityCourseCandidateOptionDto>>;

public sealed class GetEligibilityManageableOfferingsQueryHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<GetEligibilityManageableOfferingsQuery, IReadOnlyList<EligibilityCourseCandidateOptionDto>>
{
    public Task<IReadOnlyList<EligibilityCourseCandidateOptionDto>> Handle(
        GetEligibilityManageableOfferingsQuery request,
        CancellationToken cancellationToken)
        => eligibilityService.GetManageableCourseOfferingsForEligibilityAsync(request.SemesterIdFilter, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Eligibility.View,
    PermissionCatalog.Eligibility.Manage,
    PermissionCatalog.Eligibility.Approve)]
public sealed record GetEligibilityReviewsPagedQuery : PagedQuery<EligibilityApprovalListItemDto>
{
    public Guid? AcademicYearIdFilter { get; init; }
    public Guid? SemesterIdFilter { get; init; }
    public Guid? FacultyIdFilter { get; init; }
    public Guid? ClassIdFilter { get; init; }
    public ClassType? ClassTypeFilter { get; init; }
    public Guid? CourseOfferingIdFilter { get; init; }
    public EligibilityApprovalStatus? StatusFilter { get; init; }
    public bool OnlyLatestVersion { get; init; }
}

public sealed class GetEligibilityReviewsPagedQueryHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<GetEligibilityReviewsPagedQuery, PagedResult<EligibilityApprovalListItemDto>>
{
    public Task<PagedResult<EligibilityApprovalListItemDto>> Handle(
        GetEligibilityReviewsPagedQuery request,
        CancellationToken cancellationToken)
        => eligibilityService.GetEligibilityReviewsPagedAsync(request, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Eligibility.View,
    PermissionCatalog.Eligibility.Manage,
    PermissionCatalog.Eligibility.Approve)]
public sealed record GetEligibilityReviewDetailQuery(Guid ApprovalRecordId)
    : IQuery<EligibilityApprovalDetailDto>;

public sealed class GetEligibilityReviewDetailQueryHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<GetEligibilityReviewDetailQuery, EligibilityApprovalDetailDto>
{
    public Task<EligibilityApprovalDetailDto> Handle(
        GetEligibilityReviewDetailQuery request,
        CancellationToken cancellationToken)
        => eligibilityService.GetEligibilityReviewDetailAsync(request.ApprovalRecordId, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Eligibility.View,
    PermissionCatalog.Eligibility.Manage,
    PermissionCatalog.Eligibility.Approve)]
public sealed record GetApprovalSnapshotDetailQuery(Guid ApprovalRecordId)
    : IQuery<ApprovalSnapshotDetailDto>;

public sealed class GetApprovalSnapshotDetailQueryHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<GetApprovalSnapshotDetailQuery, ApprovalSnapshotDetailDto>
{
    public Task<ApprovalSnapshotDetailDto> Handle(
        GetApprovalSnapshotDetailQuery request,
        CancellationToken cancellationToken)
        => eligibilityService.GetApprovalSnapshotDetailAsync(request.ApprovalRecordId, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Eligibility.View,
    PermissionCatalog.Eligibility.Manage,
    PermissionCatalog.Eligibility.Approve)]
public sealed record ExportEligibilityApprovalRecordQuery(
    Guid ApprovalRecordId,
    EligibilityExportFormat Format,
    bool UseFrozenSnapshotWhenAvailable = true) : IQuery<ExportedEligibilityReportDto>;

public sealed class ExportEligibilityApprovalRecordQueryHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<ExportEligibilityApprovalRecordQuery, ExportedEligibilityReportDto>
{
    public Task<ExportedEligibilityReportDto> Handle(
        ExportEligibilityApprovalRecordQuery request,
        CancellationToken cancellationToken)
        => eligibilityService.ExportEligibilityApprovalRecordAsync(request, cancellationToken);
}

// =========================================================================
// 2. COMMANDS (Create/Refresh, Comparison Note, Submit, Return, Homeroom Approve + Freeze Snapshot, Re-evaluate Version)
// =========================================================================

[RequirePermission(PermissionCatalog.Eligibility.Manage)]
public sealed record CreateOrRefreshEligibilityReviewCommand(Guid CourseOfferingId)
    : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateOrRefreshEligibilityReviewCommandValidator : AbstractValidator<CreateOrRefreshEligibilityReviewCommand>
{
    public CreateOrRefreshEligibilityReviewCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId)
            .NotEmpty()
            .WithMessage("Vui lòng chọn Lớp học phần cần tổng hợp xét tư cách dự thi.");
    }
}

public sealed class CreateOrRefreshEligibilityReviewCommandHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<CreateOrRefreshEligibilityReviewCommand, Guid>
{
    public Task<Guid> Handle(
        CreateOrRefreshEligibilityReviewCommand request,
        CancellationToken cancellationToken)
        => eligibilityService.CreateOrRefreshEligibilityReviewAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Eligibility.Manage)]
public sealed record UpdateAssessmentReviewerNoteCommand(
    Guid ApprovalRecordId,
    Guid AssessmentId,
    string? ReviewerComparisonNote) : ICommand, ITransactionalCommand;

public sealed class UpdateAssessmentReviewerNoteCommandValidator : AbstractValidator<UpdateAssessmentReviewerNoteCommand>
{
    public UpdateAssessmentReviewerNoteCommandValidator()
    {
        RuleFor(x => x.ApprovalRecordId).NotEmpty();
        RuleFor(x => x.AssessmentId).NotEmpty();
        RuleFor(x => x.ReviewerComparisonNote)
            .MaximumLength(500)
            .WithMessage("Ghi chú đối chiếu không vượt quá 500 ký tự.");
    }
}

public sealed class UpdateAssessmentReviewerNoteCommandHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<UpdateAssessmentReviewerNoteCommand>
{
    public Task Handle(
        UpdateAssessmentReviewerNoteCommand request,
        CancellationToken cancellationToken)
        => eligibilityService.UpdateAssessmentReviewerNoteAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Eligibility.Manage)]
public sealed record SubmitEligibilityReviewToHomeroomCommand(
    Guid ApprovalRecordId,
    string? SubmissionNote = null) : ICommand, ITransactionalCommand;

public sealed class SubmitEligibilityReviewToHomeroomCommandValidator : AbstractValidator<SubmitEligibilityReviewToHomeroomCommand>
{
    public SubmitEligibilityReviewToHomeroomCommandValidator()
    {
        RuleFor(x => x.ApprovalRecordId).NotEmpty();
        RuleFor(x => x.SubmissionNote)
            .MaximumLength(500)
            .WithMessage("Ghi chú gửi duyệt không vượt quá 500 ký tự.");
    }
}

public sealed class SubmitEligibilityReviewToHomeroomCommandHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<SubmitEligibilityReviewToHomeroomCommand>
{
    public Task Handle(
        SubmitEligibilityReviewToHomeroomCommand request,
        CancellationToken cancellationToken)
        => eligibilityService.SubmitEligibilityReviewToHomeroomAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Eligibility.Approve)]
public sealed record ReturnEligibilityReviewByHomeroomCommand(
    Guid ApprovalRecordId,
    string ReturnReason) : ICommand, ITransactionalCommand;

public sealed class ReturnEligibilityReviewByHomeroomCommandValidator : AbstractValidator<ReturnEligibilityReviewByHomeroomCommand>
{
    public ReturnEligibilityReviewByHomeroomCommandValidator()
    {
        RuleFor(x => x.ApprovalRecordId).NotEmpty();
        RuleFor(x => x.ReturnReason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do khi Chủ nhiệm lớp trả lại biên bản để bổ sung/chỉnh sửa.")
            .MaximumLength(500).WithMessage("Lý do trả lại không vượt quá 500 ký tự.");
    }
}

public sealed class ReturnEligibilityReviewByHomeroomCommandHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<ReturnEligibilityReviewByHomeroomCommand>
{
    public Task Handle(
        ReturnEligibilityReviewByHomeroomCommand request,
        CancellationToken cancellationToken)
        => eligibilityService.ReturnEligibilityReviewByHomeroomAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Eligibility.Approve)]
public sealed record ApproveEligibilityReviewByHomeroomCommand(
    Guid ApprovalRecordId,
    string? ApprovalNotes = null) : ICommand<Guid>, ITransactionalCommand;

public sealed class ApproveEligibilityReviewByHomeroomCommandValidator : AbstractValidator<ApproveEligibilityReviewByHomeroomCommand>
{
    public ApproveEligibilityReviewByHomeroomCommandValidator()
    {
        RuleFor(x => x.ApprovalRecordId).NotEmpty();
        RuleFor(x => x.ApprovalNotes)
            .MaximumLength(500)
            .WithMessage("Ý kiến phê duyệt không vượt quá 500 ký tự.");
    }
}

public sealed class ApproveEligibilityReviewByHomeroomCommandHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<ApproveEligibilityReviewByHomeroomCommand, Guid>
{
    public Task<Guid> Handle(
        ApproveEligibilityReviewByHomeroomCommand request,
        CancellationToken cancellationToken)
        => eligibilityService.ApproveEligibilityReviewByHomeroomAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Eligibility.Manage)]
public sealed record CreateReevaluationVersionCommand(
    Guid PreviousApprovalRecordId,
    string ReevaluationReason) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateReevaluationVersionCommandValidator : AbstractValidator<CreateReevaluationVersionCommand>
{
    public CreateReevaluationVersionCommandValidator()
    {
        RuleFor(x => x.PreviousApprovalRecordId).NotEmpty();
        RuleFor(x => x.ReevaluationReason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do khi khởi tạo phiên bản xét tư cách dự thi mới.")
            .MaximumLength(500).WithMessage("Lý do xét lại không vượt quá 500 ký tự.");
    }
}

public sealed class CreateReevaluationVersionCommandHandler(IExamEligibilityService eligibilityService)
    : IRequestHandler<CreateReevaluationVersionCommand, Guid>
{
    public Task<Guid> Handle(
        CreateReevaluationVersionCommand request,
        CancellationToken cancellationToken)
        => eligibilityService.CreateReevaluationVersionAsync(request, cancellationToken);
}
