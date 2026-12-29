using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Academic;

// 1. Creation Context Lookup for a Course Offering (Pending Scheduled Slots + Authorized Lecturers + Active Roster)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.ClassJournal.View,
    PermissionCatalog.ClassJournal.WriteAndConfirm)]
public sealed record GetCourseJournalCreationContextQuery(
    Guid CourseOfferingId) : IQuery<CourseJournalCreationContextDto>;

public sealed class GetCourseJournalCreationContextQueryHandler(IClassJournalService journalService)
    : IRequestHandler<GetCourseJournalCreationContextQuery, CourseJournalCreationContextDto>
{
    public Task<CourseJournalCreationContextDto> Handle(
        GetCourseJournalCreationContextQuery request,
        CancellationToken cancellationToken)
        => journalService.GetCourseJournalCreationContextAsync(request.CourseOfferingId, cancellationToken);
}

// 2. Paged Class Journals Query enforcing Server-Side Data Scope (FR-LOG-001, FR-LOG-006)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.ClassJournal.View,
    PermissionCatalog.ClassJournal.WriteAndConfirm,
    PermissionCatalog.ClassJournal.VerifyClass,
    PermissionCatalog.ClassJournal.Reopen)]
public sealed record GetClassJournalsPagedQuery : PagedQuery<ClassJournalListItemDto>
{
    public Guid? AcademicYearIdFilter { get; init; }
    public Guid? SemesterIdFilter { get; init; }
    public Guid? FacultyIdFilter { get; init; }
    public Guid? ClassIdFilter { get; init; }
    public Guid? CourseOfferingIdFilter { get; init; }
    public Guid? LecturerIdFilter { get; init; }
    public ClassJournalStatus? StatusFilter { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public bool OnlyScheduleDiscrepancies { get; init; }
    public bool OnlyExceedingPeriodThreshold { get; init; }
}

public sealed class GetClassJournalsPagedQueryHandler(IClassJournalService journalService)
    : IRequestHandler<GetClassJournalsPagedQuery, PagedResult<ClassJournalListItemDto>>
{
    public Task<PagedResult<ClassJournalListItemDto>> Handle(
        GetClassJournalsPagedQuery request,
        CancellationToken cancellationToken)
        => journalService.GetClassJournalsPagedAsync(request, cancellationToken);
}

// 3. Detailed Electronic Class Journal Query (Actual vs. Planned, Attendance Roster, Version Snapshots & Workflow Events)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.ClassJournal.View,
    PermissionCatalog.ClassJournal.WriteAndConfirm,
    PermissionCatalog.ClassJournal.VerifyClass,
    PermissionCatalog.ClassJournal.Reopen)]
public sealed record GetClassJournalDetailQuery(
    Guid ElectronicClassJournalId) : IQuery<ClassJournalDetailDto>;

public sealed class GetClassJournalDetailQueryHandler(IClassJournalService journalService)
    : IRequestHandler<GetClassJournalDetailQuery, ClassJournalDetailDto>
{
    public Task<ClassJournalDetailDto> Handle(
        GetClassJournalDetailQuery request,
        CancellationToken cancellationToken)
        => journalService.GetClassJournalDetailAsync(request.ElectronicClassJournalId, cancellationToken);
}

// 4. QLĐT & Supervisor Monitoring Summary Query covering all 4 SRS Alert Categories (FR-LOG-006..010)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.ClassJournal.View,
    PermissionCatalog.ClassJournal.WriteAndConfirm,
    PermissionCatalog.ClassJournal.VerifyClass,
    PermissionCatalog.ClassJournal.Reopen)]
public sealed record GetClassJournalMonitoringSummaryQuery(
    Guid? SemesterIdFilter = null,
    Guid? FacultyIdFilter = null,
    Guid? ClassIdFilter = null,
    Guid? CourseOfferingIdFilter = null,
    ClassJournalAlertKind? AlertKindFilter = null) : IQuery<ClassJournalMonitoringSummaryDto>;

public sealed class GetClassJournalMonitoringSummaryQueryHandler(IClassJournalService journalService)
    : IRequestHandler<GetClassJournalMonitoringSummaryQuery, ClassJournalMonitoringSummaryDto>
{
    public Task<ClassJournalMonitoringSummaryDto> Handle(
        GetClassJournalMonitoringSummaryQuery request,
        CancellationToken cancellationToken)
        => journalService.GetMonitoringSummaryAsync(request, cancellationToken);
}

// 5. Export Class Journals / Single Class Journal to Excel (.xlsx) or PDF In-Memory (FR-LOG-013)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.ClassJournal.View,
    PermissionCatalog.ClassJournal.WriteAndConfirm,
    PermissionCatalog.ClassJournal.VerifyClass,
    PermissionCatalog.ClassJournal.Reopen)]
public sealed record ExportClassJournalsReportQuery(
    ClassJournalExportFormat Format,
    Guid? ElectronicClassJournalId = null,
    Guid? SemesterIdFilter = null,
    Guid? FacultyIdFilter = null,
    Guid? ClassIdFilter = null,
    Guid? CourseOfferingIdFilter = null,
    ClassJournalStatus? StatusFilter = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null) : IQuery<ExportedFileDto>;

public sealed class ExportClassJournalsReportQueryHandler(IClassJournalService journalService)
    : IRequestHandler<ExportClassJournalsReportQuery, ExportedFileDto>
{
    public Task<ExportedFileDto> Handle(
        ExportClassJournalsReportQuery request,
        CancellationToken cancellationToken)
        => journalService.ExportClassJournalsReportAsync(request, cancellationToken);
}

// 6. Create Electronic Class Journal Entry (Draft, optionally ConfirmImmediately by teaching lecturer) (FR-LOG-001..004, FR-TT-009..010)
[RequirePermission(PermissionCatalog.ClassJournal.WriteAndConfirm)]
public sealed record CreateClassJournalCommand(
    Guid CourseOfferingId,
    Guid? ScheduledLessonId,
    ActualLessonOriginType OriginType,
    DateOnly ActualDate,
    int ActualStartPeriod,
    int ActualEndPeriod,
    Guid TaughtByLecturerId,
    IReadOnlyList<Guid> SupportingLecturerIds,
    bool IsSubstituteTeaching,
    Guid? ReplacedLecturerId,
    string? SubstituteOrAdHocReason,
    string ActualRoomOrLocationName,
    string LessonContent,
    LessonContentCompletionStatus ContentCompletionStatus = LessonContentCompletionStatus.Completed,
    string? ContentAdjustmentOrIncompleteReason = null,
    string? LearningAndDisciplineRemarks = null,
    string? GeneralNotes = null,
    string? PeriodVarianceExplanation = null,
    IReadOnlyList<StudentAttendanceInputDto>? AttendanceInputs = null,
    bool ConfirmImmediately = false) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateClassJournalCommandValidator : AbstractValidator<CreateClassJournalCommand>
{
    public CreateClassJournalCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId).NotEmpty().WithMessage("Bắt buộc chọn Học phần.");
        RuleFor(x => x.TaughtByLecturerId).NotEmpty().WithMessage("Bắt buộc chọn Giảng viên trực tiếp giảng dạy (FR-LOG-002).");

        RuleFor(x => x.ActualStartPeriod)
            .InclusiveBetween(1, ScheduledLesson.DefaultMaxPeriodsPerDay)
            .WithMessage($"Tiết bắt đầu thực tế phải từ 1 đến {ScheduledLesson.DefaultMaxPeriodsPerDay}.");

        RuleFor(x => x.ActualEndPeriod)
            .GreaterThanOrEqualTo(x => x.ActualStartPeriod)
            .WithMessage("Tiết kết thúc thực tế phải lớn hơn hoặc bằng tiết bắt đầu.")
            .LessThanOrEqualTo(ScheduledLesson.DefaultMaxPeriodsPerDay)
            .WithMessage($"Tiết kết thúc thực tế không vượt quá tiết {ScheduledLesson.DefaultMaxPeriodsPerDay}.");

        RuleFor(x => x.ActualRoomOrLocationName)
            .NotEmpty().WithMessage("Bắt buộc nhập phòng học hoặc địa điểm giảng dạy thực tế.")
            .MaximumLength(200);

        RuleFor(x => x.LessonContent)
            .NotEmpty().WithMessage("Bắt buộc nhập nội dung bài học đã giảng dạy (FR-LOG-002).")
            .MaximumLength(2000);

        RuleFor(x => x)
            .Must(x => x.SupportingLecturerIds is null || !x.SupportingLecturerIds.Contains(x.TaughtByLecturerId))
            .WithMessage("Giảng viên trực tiếp giảng dạy không được trùng trong danh sách Giảng viên hỗ trợ.");

        RuleFor(x => x.ScheduledLessonId)
            .NotEmpty()
            .When(x => x.OriginType == ActualLessonOriginType.ScheduledSlot)
            .WithMessage("Khi chọn lập sổ theo lịch dự kiến, bắt buộc phải chọn buổi học dự kiến tương ứng.");

        RuleFor(x => x.SubstituteOrAdHocReason)
            .NotEmpty()
            .When(x => x.ScheduledLessonId is null || x.OriginType != ActualLessonOriginType.ScheduledSlot)
            .WithMessage("Buổi học phát sinh ngoài lịch dự kiến bắt buộc phải nhập rõ lý do phát sinh (FR-TT-010).")
            .MaximumLength(500);

        RuleFor(x => x.SubstituteOrAdHocReason)
            .NotEmpty()
            .When(x => x.IsSubstituteTeaching)
            .WithMessage("Bắt buộc nhập lý do khi ghi nhận giảng viên dạy thay (FR-LOG-003).")
            .MaximumLength(500);

        RuleFor(x => x.ContentAdjustmentOrIncompleteReason)
            .NotEmpty()
            .When(x => x.ContentCompletionStatus != LessonContentCompletionStatus.Completed)
            .WithMessage("Bắt buộc nhập lý do khi nội dung bài học chưa hoàn thành đầy đủ hoặc chuyển buổi sau (FR-LOG-003).")
            .MaximumLength(500);

        RuleFor(x => x.LearningAndDisciplineRemarks).MaximumLength(1000);
        RuleFor(x => x.GeneralNotes).MaximumLength(1000);
        RuleFor(x => x.PeriodVarianceExplanation).MaximumLength(500);
    }
}

public sealed class CreateClassJournalCommandHandler(IClassJournalService journalService)
    : IRequestHandler<CreateClassJournalCommand, Guid>
{
    public Task<Guid> Handle(
        CreateClassJournalCommand request,
        CancellationToken cancellationToken)
        => journalService.CreateClassJournalAsync(request, cancellationToken);
}

// 7. Update Draft or Reopened Electronic Class Journal (blocked when confirmed!) (FR-LOG-002..003, FR-LOG-011)
[RequirePermission(PermissionCatalog.ClassJournal.WriteAndConfirm)]
public sealed record UpdateClassJournalCommand(
    Guid ElectronicClassJournalId,
    Guid? ScheduledLessonId,
    ActualLessonOriginType OriginType,
    DateOnly ActualDate,
    int ActualStartPeriod,
    int ActualEndPeriod,
    Guid TaughtByLecturerId,
    IReadOnlyList<Guid> SupportingLecturerIds,
    bool IsSubstituteTeaching,
    Guid? ReplacedLecturerId,
    string? SubstituteOrAdHocReason,
    string ActualRoomOrLocationName,
    string LessonContent,
    LessonContentCompletionStatus ContentCompletionStatus,
    string? ContentAdjustmentOrIncompleteReason,
    string? LearningAndDisciplineRemarks,
    string? GeneralNotes,
    string? PeriodVarianceExplanation,
    IReadOnlyList<StudentAttendanceInputDto> AttendanceInputs) : ICommand, ITransactionalCommand;

public sealed class UpdateClassJournalCommandValidator : AbstractValidator<UpdateClassJournalCommand>
{
    public UpdateClassJournalCommandValidator()
    {
        RuleFor(x => x.ElectronicClassJournalId).NotEmpty();
        RuleFor(x => x.TaughtByLecturerId).NotEmpty().WithMessage("Bắt buộc chọn Giảng viên trực tiếp giảng dạy.");

        RuleFor(x => x.ActualStartPeriod)
            .InclusiveBetween(1, ScheduledLesson.DefaultMaxPeriodsPerDay);

        RuleFor(x => x.ActualEndPeriod)
            .GreaterThanOrEqualTo(x => x.ActualStartPeriod)
            .WithMessage("Tiết kết thúc thực tế phải lớn hơn hoặc bằng tiết bắt đầu.")
            .LessThanOrEqualTo(ScheduledLesson.DefaultMaxPeriodsPerDay);

        RuleFor(x => x.ActualRoomOrLocationName)
            .NotEmpty().WithMessage("Phòng học hoặc địa điểm thực tế không được để trống.")
            .MaximumLength(200);

        RuleFor(x => x.LessonContent)
            .NotEmpty().WithMessage("Nội dung bài học thực tế không được để trống.")
            .MaximumLength(2000);

        RuleFor(x => x)
            .Must(x => x.SupportingLecturerIds is null || !x.SupportingLecturerIds.Contains(x.TaughtByLecturerId))
            .WithMessage("Giảng viên trực tiếp giảng dạy không được trùng trong danh sách Giảng viên hỗ trợ.");

        RuleFor(x => x.ScheduledLessonId)
            .NotEmpty()
            .When(x => x.OriginType == ActualLessonOriginType.ScheduledSlot)
            .WithMessage("Khi chọn nguồn theo lịch dự kiến, bắt buộc phải chọn buổi lịch dự kiến.");

        RuleFor(x => x.SubstituteOrAdHocReason)
            .NotEmpty()
            .When(x => x.ScheduledLessonId is null || x.OriginType != ActualLessonOriginType.ScheduledSlot || x.IsSubstituteTeaching)
            .WithMessage("Bắt buộc nhập lý do dạy thay hoặc phát sinh buổi học ngoài lịch dự kiến.")
            .MaximumLength(500);

        RuleFor(x => x.ContentAdjustmentOrIncompleteReason)
            .NotEmpty()
            .When(x => x.ContentCompletionStatus != LessonContentCompletionStatus.Completed)
            .WithMessage("Bắt buộc nhập lý do khi nội dung bài học chưa hoàn thành đầy đủ.")
            .MaximumLength(500);

        RuleFor(x => x.AttendanceInputs)
            .NotNull().WithMessage("Danh sách điểm danh học viên không được để trống.");

        RuleFor(x => x.LearningAndDisciplineRemarks).MaximumLength(1000);
        RuleFor(x => x.GeneralNotes).MaximumLength(1000);
        RuleFor(x => x.PeriodVarianceExplanation).MaximumLength(500);
    }
}

public sealed class UpdateClassJournalCommandHandler(IClassJournalService journalService)
    : IRequestHandler<UpdateClassJournalCommand>
{
    public Task Handle(
        UpdateClassJournalCommand request,
        CancellationToken cancellationToken)
        => journalService.UpdateClassJournalAsync(request, cancellationToken);
}

// 8. Lecturer Confirms Class Journal Entry (captures immutable Version Snapshot & locks direct edits) (FR-LOG-004, FR-LOG-012)
[RequirePermission(PermissionCatalog.ClassJournal.WriteAndConfirm)]
public sealed record ConfirmClassJournalByLecturerCommand(
    Guid ElectronicClassJournalId) : ICommand, ITransactionalCommand;

public sealed class ConfirmClassJournalByLecturerCommandValidator : AbstractValidator<ConfirmClassJournalByLecturerCommand>
{
    public ConfirmClassJournalByLecturerCommandValidator()
    {
        RuleFor(x => x.ElectronicClassJournalId).NotEmpty();
    }
}

public sealed class ConfirmClassJournalByLecturerCommandHandler(IClassJournalService journalService)
    : IRequestHandler<ConfirmClassJournalByLecturerCommand>
{
    public Task Handle(
        ConfirmClassJournalByLecturerCommand request,
        CancellationToken cancellationToken)
        => journalService.ConfirmClassJournalByLecturerAsync(request, cancellationToken);
}

// 9. Authorized Class Manager / Homeroom Teacher Verifies Confirmed Class Journal (FR-LOG-005)
[RequirePermission(PermissionCatalog.ClassJournal.VerifyClass)]
public sealed record VerifyClassJournalByClassManagerCommand(
    Guid ElectronicClassJournalId,
    string? VerificationNote = null) : ICommand, ITransactionalCommand;

public sealed class VerifyClassJournalByClassManagerCommandValidator : AbstractValidator<VerifyClassJournalByClassManagerCommand>
{
    public VerifyClassJournalByClassManagerCommandValidator()
    {
        RuleFor(x => x.ElectronicClassJournalId).NotEmpty();
        RuleFor(x => x.VerificationNote).MaximumLength(500);
    }
}

public sealed class VerifyClassJournalByClassManagerCommandHandler(IClassJournalService journalService)
    : IRequestHandler<VerifyClassJournalByClassManagerCommand>
{
    public Task Handle(
        VerifyClassJournalByClassManagerCommand request,
        CancellationToken cancellationToken)
        => journalService.VerifyClassJournalByClassManagerAsync(request, cancellationToken);
}

// 10. Controlled Reopening of Confirmed Class Journal by Authorized QLĐT with Mandatory Reason (FR-LOG-011, FR-LOG-012)
[RequirePermission(PermissionCatalog.ClassJournal.Reopen)]
public sealed record ReopenClassJournalCommand(
    Guid ElectronicClassJournalId,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class ReopenClassJournalCommandValidator : AbstractValidator<ReopenClassJournalCommand>
{
    public ReopenClassJournalCommandValidator()
    {
        RuleFor(x => x.ElectronicClassJournalId).NotEmpty();
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập rõ lý do khi mở lại Sổ đầu bài đã xác nhận (FR-LOG-011).")
            .MaximumLength(500);
    }
}

public sealed class ReopenClassJournalCommandHandler(IClassJournalService journalService)
    : IRequestHandler<ReopenClassJournalCommand>
{
    public Task Handle(
        ReopenClassJournalCommand request,
        CancellationToken cancellationToken)
        => journalService.ReopenClassJournalAsync(request, cancellationToken);
}

// 11. Soft-Delete Initial Unconfirmed Draft Class Journal Only (blocked once confirmed!)
[RequirePermission(PermissionCatalog.ClassJournal.WriteAndConfirm)]
public sealed record DeleteDraftClassJournalCommand(
    Guid ElectronicClassJournalId,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class DeleteDraftClassJournalCommandValidator : AbstractValidator<DeleteDraftClassJournalCommand>
{
    public DeleteDraftClassJournalCommandValidator()
    {
        RuleFor(x => x.ElectronicClassJournalId).NotEmpty();
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do xóa bản nháp sổ đầu bài.")
            .MaximumLength(500);
    }
}

public sealed class DeleteDraftClassJournalCommandHandler(IClassJournalService journalService)
    : IRequestHandler<DeleteDraftClassJournalCommand>
{
    public Task Handle(
        DeleteDraftClassJournalCommand request,
        CancellationToken cancellationToken)
        => journalService.DeleteDraftClassJournalAsync(request, cancellationToken);
}
