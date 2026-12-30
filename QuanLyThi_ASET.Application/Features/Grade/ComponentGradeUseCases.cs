using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Grade;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Grade;

// =========================================================================
// 1. QUERIES (Overview, Lecturer Offerings, Paged Sheets, Detail, Student Self-View, Correction Requests, Excel Template & Export)
// =========================================================================

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Grades.ViewGrades,
    PermissionCatalog.Grades.EnterComponentGrades,
    PermissionCatalog.Grades.ConfirmComponentGrades,
    PermissionCatalog.Grades.LockOrUnlockGradeSheet)]
public sealed record GetComponentGradeOverviewQuery(
    Guid? SemesterIdFilter = null,
    Guid? FacultyIdFilter = null) : IQuery<ComponentGradeOverviewKpiDto>;

public sealed class GetComponentGradeOverviewQueryHandler(IComponentGradeService gradeService)
    : IRequestHandler<GetComponentGradeOverviewQuery, ComponentGradeOverviewKpiDto>
{
    public Task<ComponentGradeOverviewKpiDto> Handle(
        GetComponentGradeOverviewQuery request,
        CancellationToken cancellationToken)
        => gradeService.GetOverviewAsync(request.SemesterIdFilter, request.FacultyIdFilter, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.EnterComponentGrades)]
public sealed record GetLecturerAssignedOfferingsForGradesQuery(Guid? SemesterIdFilter = null)
    : IQuery<IReadOnlyList<GradeCourseCandidateOptionDto>>;

public sealed class GetLecturerAssignedOfferingsForGradesQueryHandler(IComponentGradeService gradeService)
    : IRequestHandler<GetLecturerAssignedOfferingsForGradesQuery, IReadOnlyList<GradeCourseCandidateOptionDto>>
{
    public Task<IReadOnlyList<GradeCourseCandidateOptionDto>> Handle(
        GetLecturerAssignedOfferingsForGradesQuery request,
        CancellationToken cancellationToken)
        => gradeService.GetLecturerAssignedOfferingsAsync(request.SemesterIdFilter, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Grades.ViewGrades,
    PermissionCatalog.Grades.EnterComponentGrades,
    PermissionCatalog.Grades.ConfirmComponentGrades,
    PermissionCatalog.Grades.LockOrUnlockGradeSheet)]
public sealed record GetComponentGradeSheetsPagedQuery : PagedQuery<ComponentGradeSheetListItemDto>
{
    public Guid? SemesterIdFilter { get; init; }
    public Guid? FacultyIdFilter { get; init; }
    public Guid? ClassIdFilter { get; init; }
    public Guid? CourseOfferingIdFilter { get; init; }
    public ComponentGradeSheetStatus? StatusFilter { get; init; }
    public bool OnlyWithOpenCorrectionRequest { get; init; }
}

public sealed class GetComponentGradeSheetsPagedQueryHandler(IComponentGradeService gradeService)
    : IRequestHandler<GetComponentGradeSheetsPagedQuery, PagedResult<ComponentGradeSheetListItemDto>>
{
    public Task<PagedResult<ComponentGradeSheetListItemDto>> Handle(
        GetComponentGradeSheetsPagedQuery request,
        CancellationToken cancellationToken)
        => gradeService.GetGradeSheetsPagedAsync(request, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Grades.ViewGrades,
    PermissionCatalog.Grades.EnterComponentGrades,
    PermissionCatalog.Grades.ConfirmComponentGrades,
    PermissionCatalog.Grades.LockOrUnlockGradeSheet)]
public sealed record GetComponentGradeSheetDetailQuery(Guid GradeSheetId)
    : IQuery<ComponentGradeSheetDetailDto>;

public sealed class GetComponentGradeSheetDetailQueryHandler(IComponentGradeService gradeService)
    : IRequestHandler<GetComponentGradeSheetDetailQuery, ComponentGradeSheetDetailDto>
{
    public Task<ComponentGradeSheetDetailDto> Handle(
        GetComponentGradeSheetDetailQuery request,
        CancellationToken cancellationToken)
        => gradeService.GetGradeSheetDetailAsync(request.GradeSheetId, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.ViewGrades)]
public sealed record GetMyStudentComponentGradesQuery(Guid? SemesterIdFilter = null)
    : IQuery<IReadOnlyList<StudentSelfComponentGradeItemDto>>;

public sealed class GetMyStudentComponentGradesQueryHandler(IComponentGradeService gradeService)
    : IRequestHandler<GetMyStudentComponentGradesQuery, IReadOnlyList<StudentSelfComponentGradeItemDto>>
{
    public Task<IReadOnlyList<StudentSelfComponentGradeItemDto>> Handle(
        GetMyStudentComponentGradesQuery request,
        CancellationToken cancellationToken)
        => gradeService.GetMyStudentConfirmedComponentGradesAsync(request.SemesterIdFilter, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Grades.EnterComponentGrades,
    PermissionCatalog.Grades.ConfirmComponentGrades,
    PermissionCatalog.Grades.LockOrUnlockGradeSheet,
    PermissionCatalog.Grades.ViewGrades)]
public sealed record GetGradeCorrectionRequestsPagedQuery : PagedQuery<GradeCorrectionRequestDto>
{
    public Guid? SemesterIdFilter { get; init; }
    public Guid? FacultyIdFilter { get; init; }
    public GradeCorrectionRequestStatus? StatusFilter { get; init; }
}

public sealed class GetGradeCorrectionRequestsPagedQueryHandler(IComponentGradeService gradeService)
    : IRequestHandler<GetGradeCorrectionRequestsPagedQuery, PagedResult<GradeCorrectionRequestDto>>
{
    public Task<PagedResult<GradeCorrectionRequestDto>> Handle(
        GetGradeCorrectionRequestsPagedQuery request,
        CancellationToken cancellationToken)
        => gradeService.GetCorrectionRequestsPagedAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.EnterComponentGrades)]
public sealed record DownloadComponentGradeExcelTemplateQuery(Guid GradeSheetId)
    : IQuery<ExportedGradeFileDto>;

public sealed class DownloadComponentGradeExcelTemplateQueryHandler(IComponentGradeService gradeService)
    : IRequestHandler<DownloadComponentGradeExcelTemplateQuery, ExportedGradeFileDto>
{
    public Task<ExportedGradeFileDto> Handle(
        DownloadComponentGradeExcelTemplateQuery request,
        CancellationToken cancellationToken)
        => gradeService.BuildExcelImportTemplateAsync(request.GradeSheetId, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Grades.ViewGrades,
    PermissionCatalog.Grades.EnterComponentGrades,
    PermissionCatalog.Grades.ConfirmComponentGrades,
    PermissionCatalog.Grades.LockOrUnlockGradeSheet)]
public sealed record ExportComponentGradeSheetQuery(
    Guid GradeSheetId,
    ComponentGradeExportFormat Format) : IQuery<ExportedGradeFileDto>;

public sealed class ExportComponentGradeSheetQueryHandler(IComponentGradeService gradeService)
    : IRequestHandler<ExportComponentGradeSheetQuery, ExportedGradeFileDto>
{
    public Task<ExportedGradeFileDto> Handle(
        ExportComponentGradeSheetQuery request,
        CancellationToken cancellationToken)
        => gradeService.ExportComponentGradeSheetAsync(request.GradeSheetId, request.Format, cancellationToken);
}

// =========================================================================
// 2. COMMANDS (Open Sheet, Save Scores, Import Excel, Submit, Faculty Confirm/Return, 3-Party Correction Workflow)
// =========================================================================

[RequirePermission(PermissionCatalog.Grades.EnterComponentGrades)]
public sealed record EnsureOrOpenComponentGradeSheetCommand(Guid CourseOfferingId)
    : ICommand<Guid>, ITransactionalCommand;

public sealed class EnsureOrOpenComponentGradeSheetCommandValidator : AbstractValidator<EnsureOrOpenComponentGradeSheetCommand>
{
    public EnsureOrOpenComponentGradeSheetCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId)
            .NotEmpty()
            .WithMessage("Vui lòng chọn Lớp học phần cần nhập điểm thành phần.");
    }
}

public sealed class EnsureOrOpenComponentGradeSheetCommandHandler(IComponentGradeService gradeService)
    : IRequestHandler<EnsureOrOpenComponentGradeSheetCommand, Guid>
{
    public Task<Guid> Handle(
        EnsureOrOpenComponentGradeSheetCommand request,
        CancellationToken cancellationToken)
        => gradeService.EnsureOrOpenComponentGradeSheetAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.EnterComponentGrades)]
public sealed record SaveComponentGradeEntriesCommand(
    Guid GradeSheetId,
    IReadOnlyList<ComponentGradeRowInputDto> Rows,
    string? ChangeReason = null) : ICommand, ITransactionalCommand;

public sealed class SaveComponentGradeEntriesCommandValidator : AbstractValidator<SaveComponentGradeEntriesCommand>
{
    public SaveComponentGradeEntriesCommandValidator()
    {
        RuleFor(x => x.GradeSheetId).NotEmpty();
        RuleFor(x => x.Rows)
            .NotNull()
            .NotEmpty()
            .WithMessage("Không có dòng điểm nào để lưu.");

        RuleForEach(x => x.Rows).ChildRules(row =>
        {
            row.RuleFor(r => r.GradeEntryId).NotEmpty();
            row.RuleFor(r => r.RegularScore)
                .InclusiveBetween(GradeCalculator.MinScore, GradeCalculator.MaxScore)
                .When(r => r.RegularScore.HasValue)
                .WithMessage("Điểm KTTX phải nằm trong thang từ 0,0 đến 10,0.")
                .Must(s => !s.HasValue || GradeCalculator.IsHalfStepMultiple(s.Value))
                .WithMessage("Điểm KTTX chỉ được nhập theo bậc 0,5 (ví dụ: 0,0; 0,5; 1,0 ... 10,0).");

            row.RuleFor(r => r.PracticeScore)
                .InclusiveBetween(GradeCalculator.MinScore, GradeCalculator.MaxScore)
                .When(r => r.PracticeScore.HasValue)
                .WithMessage("Điểm TH phải nằm trong thang từ 0,0 đến 10,0.")
                .Must(s => !s.HasValue || GradeCalculator.IsHalfStepMultiple(s.Value))
                .WithMessage("Điểm TH chỉ được nhập theo bậc 0,5 (ví dụ: 0,0; 0,5; 1,0 ... 10,0).");

            row.RuleFor(r => r.MidtermScore)
                .InclusiveBetween(GradeCalculator.MinScore, GradeCalculator.MaxScore)
                .When(r => r.MidtermScore.HasValue)
                .WithMessage("Điểm GHP phải nằm trong thang từ 0,0 đến 10,0.")
                .Must(s => !s.HasValue || GradeCalculator.IsHalfStepMultiple(s.Value))
                .WithMessage("Điểm GHP chỉ được nhập theo bậc 0,5 (ví dụ: 0,0; 0,5; 1,0 ... 10,0).");

            row.RuleFor(r => r.EntryNote)
                .MaximumLength(300)
                .WithMessage("Ghi chú dòng điểm không vượt quá 300 ký tự.");
        });

        RuleFor(x => x.ChangeReason)
            .MaximumLength(500)
            .WithMessage("Lý do cập nhật điểm không vượt quá 500 ký tự.");
    }
}

public sealed class SaveComponentGradeEntriesCommandHandler(IComponentGradeService gradeService)
    : IRequestHandler<SaveComponentGradeEntriesCommand>
{
    public Task Handle(
        SaveComponentGradeEntriesCommand request,
        CancellationToken cancellationToken)
        => gradeService.SaveComponentGradeEntriesAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.EnterComponentGrades)]
public sealed record ImportComponentGradesFromExcelCommand(
    Guid GradeSheetId,
    string FileName,
    byte[] ExcelBytes,
    string? ChangeReason = null) : ICommand<ComponentGradeExcelImportResultDto>, ITransactionalCommand;

public sealed class ImportComponentGradesFromExcelCommandValidator : AbstractValidator<ImportComponentGradesFromExcelCommand>
{
    public ImportComponentGradesFromExcelCommandValidator()
    {
        RuleFor(x => x.GradeSheetId).NotEmpty();
        RuleFor(x => x.FileName)
            .NotEmpty().WithMessage("Thiếu tên tệp Excel.")
            .Must(f => f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Hệ thống chỉ nhận tệp bảng tính Excel định dạng .xlsx.");
        RuleFor(x => x.ExcelBytes)
            .NotNull()
            .Must(b => b.Length > 0 && b.Length <= 5 * 1024 * 1024)
            .WithMessage("Tệp Excel không hợp lệ hoặc vượt quá giới hạn dung lượng 5 MB.");
    }
}

public sealed class ImportComponentGradesFromExcelCommandHandler(IComponentGradeService gradeService)
    : IRequestHandler<ImportComponentGradesFromExcelCommand, ComponentGradeExcelImportResultDto>
{
    public Task<ComponentGradeExcelImportResultDto> Handle(
        ImportComponentGradesFromExcelCommand request,
        CancellationToken cancellationToken)
        => gradeService.ImportComponentGradesFromExcelAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.EnterComponentGrades)]
public sealed record SubmitComponentGradeSheetToFacultyCommand(
    Guid GradeSheetId,
    string? SubmissionNote = null) : ICommand, ITransactionalCommand;

public sealed class SubmitComponentGradeSheetToFacultyCommandValidator : AbstractValidator<SubmitComponentGradeSheetToFacultyCommand>
{
    public SubmitComponentGradeSheetToFacultyCommandValidator()
    {
        RuleFor(x => x.GradeSheetId).NotEmpty();
        RuleFor(x => x.SubmissionNote)
            .MaximumLength(500)
            .WithMessage("Ghi chú gửi Khoa không vượt quá 500 ký tự.");
    }
}

public sealed class SubmitComponentGradeSheetToFacultyCommandHandler(IComponentGradeService gradeService)
    : IRequestHandler<SubmitComponentGradeSheetToFacultyCommand>
{
    public Task Handle(
        SubmitComponentGradeSheetToFacultyCommand request,
        CancellationToken cancellationToken)
        => gradeService.SubmitComponentGradeSheetToFacultyAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.ConfirmComponentGrades)]
public sealed record ConfirmComponentGradeSheetByFacultyCommand(
    Guid GradeSheetId,
    string? ConfirmationNote = null) : ICommand, ITransactionalCommand;

public sealed class ConfirmComponentGradeSheetByFacultyCommandValidator : AbstractValidator<ConfirmComponentGradeSheetByFacultyCommand>
{
    public ConfirmComponentGradeSheetByFacultyCommandValidator()
    {
        RuleFor(x => x.GradeSheetId).NotEmpty();
        RuleFor(x => x.ConfirmationNote)
            .MaximumLength(500)
            .WithMessage("Ý kiến xác nhận của Khoa không vượt quá 500 ký tự.");
    }
}

public sealed class ConfirmComponentGradeSheetByFacultyCommandHandler(IComponentGradeService gradeService)
    : IRequestHandler<ConfirmComponentGradeSheetByFacultyCommand>
{
    public Task Handle(
        ConfirmComponentGradeSheetByFacultyCommand request,
        CancellationToken cancellationToken)
        => gradeService.ConfirmComponentGradeSheetByFacultyAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.ConfirmComponentGrades)]
public sealed record ReturnComponentGradeSheetByFacultyCommand(
    Guid GradeSheetId,
    string ReturnReason) : ICommand, ITransactionalCommand;

public sealed class ReturnComponentGradeSheetByFacultyCommandValidator : AbstractValidator<ReturnComponentGradeSheetByFacultyCommand>
{
    public ReturnComponentGradeSheetByFacultyCommandValidator()
    {
        RuleFor(x => x.GradeSheetId).NotEmpty();
        RuleFor(x => x.ReturnReason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do khi Khoa trả lại bảng điểm thành phần cho Giảng viên.")
            .MaximumLength(500).WithMessage("Lý do trả lại không vượt quá 500 ký tự.");
    }
}

public sealed class ReturnComponentGradeSheetByFacultyCommandHandler(IComponentGradeService gradeService)
    : IRequestHandler<ReturnComponentGradeSheetByFacultyCommand>
{
    public Task Handle(
        ReturnComponentGradeSheetByFacultyCommand request,
        CancellationToken cancellationToken)
        => gradeService.ReturnComponentGradeSheetByFacultyAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.EnterComponentGrades)]
public sealed record CreateGradeCorrectionRequestCommand(
    Guid GradeSheetId,
    string RequestReason,
    IReadOnlyList<GradeCorrectionRequestItemInputDto> Items) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateGradeCorrectionRequestCommandValidator : AbstractValidator<CreateGradeCorrectionRequestCommand>
{
    public CreateGradeCorrectionRequestCommandValidator()
    {
        RuleFor(x => x.GradeSheetId).NotEmpty();
        RuleFor(x => x.RequestReason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do yêu cầu sửa điểm sau khi bảng điểm đã được Khoa xác nhận.")
            .MaximumLength(500).WithMessage("Lý do yêu cầu sửa điểm không vượt quá 500 ký tự.");
        RuleFor(x => x.Items)
            .NotNull()
            .NotEmpty()
            .WithMessage("Vui lòng chọn ít nhất 1 học viên cần đề nghị mở khóa sửa điểm.");
    }
}

public sealed class CreateGradeCorrectionRequestCommandHandler(IComponentGradeService gradeService)
    : IRequestHandler<CreateGradeCorrectionRequestCommand, Guid>
{
    public Task<Guid> Handle(
        CreateGradeCorrectionRequestCommand request,
        CancellationToken cancellationToken)
        => gradeService.CreateGradeCorrectionRequestAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.ConfirmComponentGrades)]
public sealed record ReviewGradeCorrectionRequestByFacultyCommand(
    Guid CorrectionRequestId,
    bool Approved,
    string? ReviewNote = null) : ICommand, ITransactionalCommand;

public sealed class ReviewGradeCorrectionRequestByFacultyCommandValidator : AbstractValidator<ReviewGradeCorrectionRequestByFacultyCommand>
{
    public ReviewGradeCorrectionRequestByFacultyCommandValidator()
    {
        RuleFor(x => x.CorrectionRequestId).NotEmpty();
        RuleFor(x => x.ReviewNote)
            .NotEmpty()
            .When(x => !x.Approved)
            .WithMessage("Bắt buộc nhập lý do khi Khoa từ chối phiếu yêu cầu sửa điểm.");
        RuleFor(x => x.ReviewNote)
            .MaximumLength(500)
            .WithMessage("Ý kiến của Khoa không vượt quá 500 ký tự.");
    }
}

public sealed class ReviewGradeCorrectionRequestByFacultyCommandHandler(IComponentGradeService gradeService)
    : IRequestHandler<ReviewGradeCorrectionRequestByFacultyCommand>
{
    public Task Handle(
        ReviewGradeCorrectionRequestByFacultyCommand request,
        CancellationToken cancellationToken)
        => gradeService.ReviewGradeCorrectionRequestByFacultyAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Grades.LockOrUnlockGradeSheet)]
public sealed record ProcessGradeCorrectionRequestByQldtCommand(
    Guid CorrectionRequestId,
    bool ApproveToReopen,
    string DecisionNote) : ICommand, ITransactionalCommand;

public sealed class ProcessGradeCorrectionRequestByQldtCommandValidator : AbstractValidator<ProcessGradeCorrectionRequestByQldtCommand>
{
    public ProcessGradeCorrectionRequestByQldtCommandValidator()
    {
        RuleFor(x => x.CorrectionRequestId).NotEmpty();
        RuleFor(x => x.DecisionNote)
            .NotEmpty().WithMessage("Phòng QLĐT bắt buộc nhập lý do khi mở khóa hoặc từ chối mở khóa bảng điểm (FR-GR-005, FR-GR-020).")
            .MaximumLength(500).WithMessage("Nội dung quyết định không vượt quá 500 ký tự.");
    }
}

public sealed class ProcessGradeCorrectionRequestByQldtCommandHandler(IComponentGradeService gradeService)
    : IRequestHandler<ProcessGradeCorrectionRequestByQldtCommand>
{
    public Task Handle(
        ProcessGradeCorrectionRequestByQldtCommand request,
        CancellationToken cancellationToken)
        => gradeService.ProcessGradeCorrectionRequestByQldtAsync(request, cancellationToken);
}
