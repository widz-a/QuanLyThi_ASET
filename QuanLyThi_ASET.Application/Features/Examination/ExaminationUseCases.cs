using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Examination;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Examination;

// =========================================================================
// 1. QUERIES (Overview, ExamRooms, Approved Offerings, Paged Exams, Detail, Conflict & Timetable Check, Self-Views, Export)
// =========================================================================

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Examination.ViewSchedule,
    PermissionCatalog.Examination.ManageExams,
    PermissionCatalog.Examination.RecordAttendanceAndIncidents)]
public sealed record GetExaminationOverviewQuery(
    Guid? SemesterIdFilter = null,
    Guid? FacultyIdFilter = null) : IQuery<ExamOverviewKpiDto>;

public sealed class GetExaminationOverviewQueryHandler(IExaminationService examinationService)
    : IRequestHandler<GetExaminationOverviewQuery, ExamOverviewKpiDto>
{
    public Task<ExamOverviewKpiDto> Handle(GetExaminationOverviewQuery request, CancellationToken cancellationToken)
        => examinationService.GetOverviewAsync(request.SemesterIdFilter, request.FacultyIdFilter, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Examination.ViewSchedule,
    PermissionCatalog.Examination.ManageExams)]
public sealed record GetExamRoomsQuery(
    bool OnlyActive = false,
    string? SearchTerm = null) : IQuery<IReadOnlyList<ExamRoomItemDto>>;

public sealed class GetExamRoomsQueryHandler(IExaminationService examinationService)
    : IRequestHandler<GetExamRoomsQuery, IReadOnlyList<ExamRoomItemDto>>
{
    public Task<IReadOnlyList<ExamRoomItemDto>> Handle(GetExamRoomsQuery request, CancellationToken cancellationToken)
        => examinationService.GetExamRoomsAsync(request.OnlyActive, request.SearchTerm, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record GetExamStaffingLookupsQuery(Guid? FacultyIdForOralLecturers = null)
    : IQuery<ExamStaffingLookupsDto>;

public sealed class GetExamStaffingLookupsQueryHandler(IExaminationService examinationService)
    : IRequestHandler<GetExamStaffingLookupsQuery, ExamStaffingLookupsDto>
{
    public Task<ExamStaffingLookupsDto> Handle(GetExamStaffingLookupsQuery request, CancellationToken cancellationToken)
        => examinationService.GetStaffingLookupsAsync(request.FacultyIdForOralLecturers, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record GetApprovedOfferingsForExamQuery(
    Guid SemesterId,
    Guid? ExcludeExamId = null) : IQuery<IReadOnlyList<EligibleCourseOfferingForExamOptionDto>>;

public sealed class GetApprovedOfferingsForExamQueryHandler(IExaminationService examinationService)
    : IRequestHandler<GetApprovedOfferingsForExamQuery, IReadOnlyList<EligibleCourseOfferingForExamOptionDto>>
{
    public Task<IReadOnlyList<EligibleCourseOfferingForExamOptionDto>> Handle(
        GetApprovedOfferingsForExamQuery request,
        CancellationToken cancellationToken)
        => examinationService.GetApprovedOfferingsForExamAsync(request.SemesterId, request.ExcludeExamId, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Examination.ViewSchedule,
    PermissionCatalog.Examination.ManageExams,
    PermissionCatalog.Examination.RecordAttendanceAndIncidents)]
public sealed record GetExamsPagedQuery : PagedQuery<ExamListItemDto>
{
    public Guid? SemesterIdFilter { get; init; }
    public Guid? FacultyIdFilter { get; init; }
    public ExamType? ExamTypeFilter { get; init; }
    public ExamStatus? StatusFilter { get; init; }
}

public sealed class GetExamsPagedQueryHandler(IExaminationService examinationService)
    : IRequestHandler<GetExamsPagedQuery, PagedResult<ExamListItemDto>>
{
    public Task<PagedResult<ExamListItemDto>> Handle(GetExamsPagedQuery request, CancellationToken cancellationToken)
        => examinationService.GetExamsPagedAsync(request, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Examination.ViewSchedule,
    PermissionCatalog.Examination.ManageExams,
    PermissionCatalog.Examination.RecordAttendanceAndIncidents)]
public sealed record GetExamDetailQuery(Guid ExamId) : IQuery<ExamDetailDto>;

public sealed class GetExamDetailQueryHandler(IExaminationService examinationService)
    : IRequestHandler<GetExamDetailQuery, ExamDetailDto>
{
    public Task<ExamDetailDto> Handle(GetExamDetailQuery request, CancellationToken cancellationToken)
        => examinationService.GetExamDetailAsync(request.ExamId, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record CheckExamSessionScheduleQuery(
    Guid SubjectExamId,
    DateOnly SessionDate,
    TimeOnly StartTime,
    TimeOnly EndTime,
    IReadOnlyList<Guid> SelectedExamRoomIds) : IQuery<ExamScheduleCheckResultDto>;

public sealed class CheckExamSessionScheduleQueryHandler(IExaminationService examinationService)
    : IRequestHandler<CheckExamSessionScheduleQuery, ExamScheduleCheckResultDto>
{
    public Task<ExamScheduleCheckResultDto> Handle(CheckExamSessionScheduleQuery request, CancellationToken cancellationToken)
        => examinationService.CheckSessionScheduleAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ViewSchedule)]
public sealed record GetMyStudentExamScheduleQuery(Guid? SemesterIdFilter = null)
    : IQuery<IReadOnlyList<StudentSelfExamScheduleItemDto>>;

public sealed class GetMyStudentExamScheduleQueryHandler(IExaminationService examinationService)
    : IRequestHandler<GetMyStudentExamScheduleQuery, IReadOnlyList<StudentSelfExamScheduleItemDto>>
{
    public Task<IReadOnlyList<StudentSelfExamScheduleItemDto>> Handle(
        GetMyStudentExamScheduleQuery request,
        CancellationToken cancellationToken)
        => examinationService.GetMyStudentExamScheduleAsync(request.SemesterIdFilter, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Examination.ViewSchedule,
    PermissionCatalog.Examination.RecordAttendanceAndIncidents)]
public sealed record GetMyAssignedExamDutiesQuery(Guid? SemesterIdFilter = null)
    : IQuery<IReadOnlyList<StaffAssignedExamDutyItemDto>>;

public sealed class GetMyAssignedExamDutiesQueryHandler(IExaminationService examinationService)
    : IRequestHandler<GetMyAssignedExamDutiesQuery, IReadOnlyList<StaffAssignedExamDutyItemDto>>
{
    public Task<IReadOnlyList<StaffAssignedExamDutyItemDto>> Handle(
        GetMyAssignedExamDutiesQuery request,
        CancellationToken cancellationToken)
        => examinationService.GetMyAssignedExamDutiesAsync(request.SemesterIdFilter, cancellationToken);
}

[RequirePermission(
    requireAll: false,
    PermissionCatalog.Examination.ViewSchedule,
    PermissionCatalog.Examination.ManageExams,
    PermissionCatalog.Reporting.ExportReports)]
public sealed record ExportExamScheduleOrRoomRosterQuery(
    Guid ExamId,
    Guid? SubjectExamId,
    Guid? SessionRoomId,
    ExamExportFormat Format) : IQuery<ExportedExamFileDto>;

public sealed class ExportExamScheduleOrRoomRosterQueryHandler(IExaminationService examinationService)
    : IRequestHandler<ExportExamScheduleOrRoomRosterQuery, ExportedExamFileDto>
{
    public Task<ExportedExamFileDto> Handle(
        ExportExamScheduleOrRoomRosterQuery request,
        CancellationToken cancellationToken)
        => examinationService.ExportExamScheduleOrRoomRosterAsync(request, cancellationToken);
}

// =========================================================================
// 2. COMMANDS (ExamRooms, Exams, SubjectExams, Session & Room Allocation, Invigilator Staffing, Eligibility Reconcile, Publish)
// =========================================================================

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record CreateExamRoomCommand(
    string Code,
    string Name,
    string BuildingOrLocation,
    int Capacity,
    string? Notes = null) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateExamRoomCommandValidator : AbstractValidator<CreateExamRoomCommand>
{
    public CreateExamRoomCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("Mã phòng thi không được để trống.").MaximumLength(40);
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên phòng thi không được để trống.").MaximumLength(150);
        RuleFor(x => x.BuildingOrLocation).NotEmpty().WithMessage("Vị trí / Tòa nhà không được để trống.").MaximumLength(200);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 1000).WithMessage("Sức chứa phòng thi phải từ 1 đến 1.000 thí sinh.");
        RuleFor(x => x.Notes).MaximumLength(300);
    }
}

public sealed class CreateExamRoomCommandHandler(IExaminationService examinationService)
    : IRequestHandler<CreateExamRoomCommand, Guid>
{
    public Task<Guid> Handle(CreateExamRoomCommand request, CancellationToken cancellationToken)
        => examinationService.CreateExamRoomAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record UpdateExamRoomCommand(
    Guid ExamRoomId,
    string Name,
    string BuildingOrLocation,
    int Capacity,
    bool IsActive,
    string? Notes = null) : ICommand, ITransactionalCommand;

public sealed class UpdateExamRoomCommandValidator : AbstractValidator<UpdateExamRoomCommand>
{
    public UpdateExamRoomCommandValidator()
    {
        RuleFor(x => x.ExamRoomId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên phòng thi không được để trống.").MaximumLength(150);
        RuleFor(x => x.BuildingOrLocation).NotEmpty().WithMessage("Vị trí / Tòa nhà không được để trống.").MaximumLength(200);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 1000).WithMessage("Sức chứa phòng thi phải từ 1 đến 1.000 thí sinh.");
        RuleFor(x => x.Notes).MaximumLength(300);
    }
}

public sealed class UpdateExamRoomCommandHandler(IExaminationService examinationService)
    : IRequestHandler<UpdateExamRoomCommand>
{
    public Task Handle(UpdateExamRoomCommand request, CancellationToken cancellationToken)
        => examinationService.UpdateExamRoomAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record CreateExamCommand(
    string Code,
    string Name,
    Guid SemesterId,
    ExamType ExamType,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Description = null) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateExamCommandValidator : AbstractValidator<CreateExamCommand>
{
    public CreateExamCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("Mã kỳ thi không được để trống.").MaximumLength(60);
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên kỳ thi không được để trống.").MaximumLength(200);
        RuleFor(x => x.SemesterId).NotEmpty().WithMessage("Bắt buộc chọn Học kỳ tổ chức thi.");
        RuleFor(x => x.EndDate)
            .GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("Ngày kết thúc kỳ thi phải lớn hơn hoặc bằng ngày bắt đầu kỳ thi.");
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public sealed class CreateExamCommandHandler(IExaminationService examinationService)
    : IRequestHandler<CreateExamCommand, Guid>
{
    public Task<Guid> Handle(CreateExamCommand request, CancellationToken cancellationToken)
        => examinationService.CreateExamAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record UpdateExamHeaderCommand(
    Guid ExamId,
    string Name,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Description = null,
    string? PostPublishReason = null) : ICommand, ITransactionalCommand;

public sealed class UpdateExamHeaderCommandValidator : AbstractValidator<UpdateExamHeaderCommand>
{
    public UpdateExamHeaderCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().WithMessage("Tên kỳ thi không được để trống.").MaximumLength(200);
        RuleFor(x => x.EndDate)
            .GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("Ngày kết thúc kỳ thi không được nhỏ hơn ngày bắt đầu.");
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.PostPublishReason).MaximumLength(500);
    }
}

public sealed class UpdateExamHeaderCommandHandler(IExaminationService examinationService)
    : IRequestHandler<UpdateExamHeaderCommand>
{
    public Task Handle(UpdateExamHeaderCommand request, CancellationToken cancellationToken)
        => examinationService.UpdateExamHeaderAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record CancelExamCommand(
    Guid ExamId,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class CancelExamCommandValidator : AbstractValidator<CancelExamCommand>
{
    public CancelExamCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do khi hủy kỳ thi.")
            .MaximumLength(500);
    }
}

public sealed class CancelExamCommandHandler(IExaminationService examinationService)
    : IRequestHandler<CancelExamCommand>
{
    public Task Handle(CancelExamCommand request, CancellationToken cancellationToken)
        => examinationService.CancelExamAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record AddSubjectExamCommand(
    Guid ExamId,
    Guid CourseOfferingId,
    ExamFormat ExamFormat,
    int DurationMinutes,
    string? Notes = null,
    IReadOnlyList<Guid>? ExplicitRetakeOrSupplementaryStudentIds = null) : ICommand<Guid>, ITransactionalCommand;

public sealed class AddSubjectExamCommandValidator : AbstractValidator<AddSubjectExamCommand>
{
    public AddSubjectExamCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
        RuleFor(x => x.CourseOfferingId).NotEmpty().WithMessage("Bắt buộc chọn Lớp học phần đã được Chủ nhiệm phê duyệt tư cách dự thi.");
        RuleFor(x => x.DurationMinutes).InclusiveBetween(15, 1440).WithMessage("Thời lượng thi phải nằm trong khoảng từ 15 đến 1.440 phút.");
        RuleFor(x => x.Notes).MaximumLength(400);
    }
}

public sealed class AddSubjectExamCommandHandler(IExaminationService examinationService)
    : IRequestHandler<AddSubjectExamCommand, Guid>
{
    public Task<Guid> Handle(AddSubjectExamCommand request, CancellationToken cancellationToken)
        => examinationService.AddSubjectExamAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record ScheduleSessionAndAllocateRoomsCommand(
    Guid SubjectExamId,
    DateOnly SessionDate,
    TimeOnly StartTime,
    TimeOnly EndTime,
    IReadOnlyList<Guid> SelectedExamRoomIds,
    string? SessionNotes = null,
    string? PostPublishReason = null) : ICommand<ExamScheduleCheckResultDto>, ITransactionalCommand;

public sealed class ScheduleSessionAndAllocateRoomsCommandValidator : AbstractValidator<ScheduleSessionAndAllocateRoomsCommand>
{
    public ScheduleSessionAndAllocateRoomsCommandValidator()
    {
        RuleFor(x => x.SubjectExamId).NotEmpty();
        RuleFor(x => x.EndTime)
            .GreaterThan(x => x.StartTime)
            .WithMessage("Giờ kết thúc ca thi phải lớn hơn giờ bắt đầu ca thi.");
        RuleFor(x => x.SelectedExamRoomIds).NotNull();
        RuleFor(x => x.SessionNotes).MaximumLength(400);
        RuleFor(x => x.PostPublishReason).MaximumLength(500);
    }
}

public sealed class ScheduleSessionAndAllocateRoomsCommandHandler(IExaminationService examinationService)
    : IRequestHandler<ScheduleSessionAndAllocateRoomsCommand, ExamScheduleCheckResultDto>
{
    public Task<ExamScheduleCheckResultDto> Handle(
        ScheduleSessionAndAllocateRoomsCommand request,
        CancellationToken cancellationToken)
        => examinationService.ScheduleSessionAndAllocateRoomsAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record AssignSessionRoomStaffingCommand(
    Guid SubjectExamId,
    IReadOnlyList<SessionRoomStaffingInputDto> RoomStaffings,
    string? PostPublishReason = null) : ICommand, ITransactionalCommand;

public sealed class AssignSessionRoomStaffingCommandValidator : AbstractValidator<AssignSessionRoomStaffingCommand>
{
    public AssignSessionRoomStaffingCommandValidator()
    {
        RuleFor(x => x.SubjectExamId).NotEmpty();
        RuleFor(x => x.RoomStaffings)
            .NotNull()
            .NotEmpty()
            .WithMessage("Không có thông tin phân công cán bộ coi thi nào để lưu.");

        RuleForEach(x => x.RoomStaffings).ChildRules(room =>
        {
            room.RuleFor(r => r.SessionRoomId).NotEmpty();
            room.RuleFor(r => r.Invigilator1StaffId).NotEmpty().WithMessage("Vui lòng chọn Cán bộ coi thi số 1.");
            room.RuleFor(r => r.Invigilator2StaffId).NotEmpty().WithMessage("Vui lòng chọn Cán bộ coi thi số 2.");
            room.RuleFor(r => r)
                .Must(r => r.Invigilator1StaffId != r.Invigilator2StaffId)
                .WithMessage("Hai cán bộ coi thi trong cùng một phòng thi phải là hai người khác nhau.");
        });

        RuleFor(x => x.PostPublishReason).MaximumLength(500);
    }
}

public sealed class AssignSessionRoomStaffingCommandHandler(IExaminationService examinationService)
    : IRequestHandler<AssignSessionRoomStaffingCommand>
{
    public Task Handle(AssignSessionRoomStaffingCommand request, CancellationToken cancellationToken)
        => examinationService.AssignSessionRoomStaffingAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record ReconcileExamCandidatesEligibilityCommand(
    Guid ExamId,
    string? TriggerReason = null) : ICommand<CandidateEligibilityReconcileResultDto>, ITransactionalCommand;

public sealed class ReconcileExamCandidatesEligibilityCommandValidator : AbstractValidator<ReconcileExamCandidatesEligibilityCommand>
{
    public ReconcileExamCandidatesEligibilityCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
        RuleFor(x => x.TriggerReason).MaximumLength(400);
    }
}

public sealed class ReconcileExamCandidatesEligibilityCommandHandler(IExaminationService examinationService)
    : IRequestHandler<ReconcileExamCandidatesEligibilityCommand, CandidateEligibilityReconcileResultDto>
{
    public Task<CandidateEligibilityReconcileResultDto> Handle(
        ReconcileExamCandidatesEligibilityCommand request,
        CancellationToken cancellationToken)
        => examinationService.ReconcileExamCandidatesEligibilityAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record PublishExamCommand(
    Guid ExamId,
    string? PublicationNote = null) : ICommand, ITransactionalCommand;

public sealed class PublishExamCommandValidator : AbstractValidator<PublishExamCommand>
{
    public PublishExamCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
        RuleFor(x => x.PublicationNote).MaximumLength(500);
    }
}

public sealed class PublishExamCommandHandler(IExaminationService examinationService)
    : IRequestHandler<PublishExamCommand>
{
    public Task Handle(PublishExamCommand request, CancellationToken cancellationToken)
        => examinationService.PublishExamAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Examination.ManageExams)]
public sealed record StartExamInProgressCommand(Guid ExamId) : ICommand, ITransactionalCommand;

public sealed class StartExamInProgressCommandValidator : AbstractValidator<StartExamInProgressCommand>
{
    public StartExamInProgressCommandValidator()
    {
        RuleFor(x => x.ExamId).NotEmpty();
    }
}

public sealed class StartExamInProgressCommandHandler(IExaminationService examinationService)
    : IRequestHandler<StartExamInProgressCommand>
{
    public Task Handle(StartExamInProgressCommand request, CancellationToken cancellationToken)
        => examinationService.StartExamInProgressAsync(request, cancellationToken);
}
