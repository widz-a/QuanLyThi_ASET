using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Identity;

namespace QuanLyThi_ASET.Application.Features.Academic;

// 1. Calendar Query supporting Week, Month, and Semester views (FR-TT-001)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.TeachingSchedule.View,
    PermissionCatalog.TeachingSchedule.Manage)]
public sealed record GetTeachingScheduleCalendarQuery(
    ScheduleCalendarViewMode ViewMode,
    DateOnly AnchorDate,
    Guid? AcademicYearIdFilter = null,
    Guid? SemesterIdFilter = null,
    Guid? FacultyIdFilter = null,
    Guid? ClassIdFilter = null,
    Guid? CourseOfferingIdFilter = null,
    Guid? LecturerIdFilter = null,
    bool IncludeCancelled = true) : IQuery<TeachingScheduleCalendarResultDto>;

public sealed class GetTeachingScheduleCalendarQueryHandler(ITeachingScheduleService scheduleService)
    : IRequestHandler<GetTeachingScheduleCalendarQuery, TeachingScheduleCalendarResultDto>
{
    public Task<TeachingScheduleCalendarResultDto> Handle(
        GetTeachingScheduleCalendarQuery request,
        CancellationToken cancellationToken)
        => scheduleService.GetCalendarAsync(request, cancellationToken);
}

// 2. Teaching Progress & Period Tracking Paged Query (FR-TT-006, FR-TT-007)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.TeachingSchedule.View,
    PermissionCatalog.TeachingSchedule.Manage)]
public sealed record GetCourseTeachingProgressPagedQuery : PagedQuery<CourseTeachingProgressItemDto>
{
    public Guid? AcademicYearIdFilter { get; init; }
    public Guid? SemesterIdFilter { get; init; }
    public Guid? FacultyIdFilter { get; init; }
    public Guid? ClassIdFilter { get; init; }
    public Guid? CourseOfferingIdFilter { get; init; }
    public TeachingScheduleStatus? ScheduleStatusFilter { get; init; }
}

public sealed class GetCourseTeachingProgressPagedQueryHandler(ITeachingScheduleService scheduleService)
    : IRequestHandler<GetCourseTeachingProgressPagedQuery, PagedResult<CourseTeachingProgressItemDto>>
{
    public Task<PagedResult<CourseTeachingProgressItemDto>> Handle(
        GetCourseTeachingProgressPagedQuery request,
        CancellationToken cancellationToken)
        => scheduleService.GetCourseTeachingProgressPagedAsync(request, cancellationToken);
}

// 3. Schedule Change History Query (FR-TT-008)
[RequirePermission(
    requireAll: false,
    PermissionCatalog.TeachingSchedule.View,
    PermissionCatalog.TeachingSchedule.Manage)]
public sealed record GetScheduleChangeHistoriesQuery(
    Guid CourseOfferingId,
    Guid? ScheduledLessonId = null) : IQuery<IReadOnlyList<ScheduleChangeHistoryItemDto>>;

public sealed class GetScheduleChangeHistoriesQueryHandler(ITeachingScheduleService scheduleService)
    : IRequestHandler<GetScheduleChangeHistoriesQuery, IReadOnlyList<ScheduleChangeHistoryItemDto>>
{
    public Task<IReadOnlyList<ScheduleChangeHistoryItemDto>> Handle(
        GetScheduleChangeHistoriesQuery request,
        CancellationToken cancellationToken)
        => scheduleService.GetScheduleChangeHistoriesAsync(request.CourseOfferingId, request.ScheduledLessonId, cancellationToken);
}

// 4. Pre-save Conflict Detection Query across Lecturers, Classes, Cross-Class Student Rosters, and Rooms (FR-TT-005)
[RequirePermission(PermissionCatalog.TeachingSchedule.Manage)]
public sealed record CheckScheduledLessonConflictsQuery(
    Guid CourseOfferingId,
    DateOnly LessonDate,
    int StartPeriod,
    int EndPeriod,
    Guid MainLecturerId,
    IReadOnlyList<Guid> SupportingLecturerIds,
    string RoomOrLocationName,
    Guid? ExcludeScheduledLessonId = null) : IQuery<IReadOnlyList<ScheduleConflictItemDto>>;

public sealed class CheckScheduledLessonConflictsQueryHandler(ITeachingScheduleService scheduleService)
    : IRequestHandler<CheckScheduledLessonConflictsQuery, IReadOnlyList<ScheduleConflictItemDto>>
{
    public Task<IReadOnlyList<ScheduleConflictItemDto>> Handle(
        CheckScheduledLessonConflictsQuery request,
        CancellationToken cancellationToken)
        => scheduleService.CheckConflictsAsync(request, cancellationToken);
}

// 5. Upsert Teaching Schedule Plan Header (TargetPlannedPeriods & Notes) (FR-TT-001, FR-TT-006)
[RequirePermission(PermissionCatalog.TeachingSchedule.Manage)]
public sealed record UpsertTeachingSchedulePlanCommand(
    Guid CourseOfferingId,
    int? TargetPlannedPeriods,
    string? Notes) : ICommand<Guid>, ITransactionalCommand;

public sealed class UpsertTeachingSchedulePlanCommandValidator : AbstractValidator<UpsertTeachingSchedulePlanCommand>
{
    public UpsertTeachingSchedulePlanCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId)
            .NotEmpty().WithMessage("Bắt buộc chọn Học phần.");

        RuleFor(x => x.TargetPlannedPeriods)
            .InclusiveBetween(1, 500)
            .When(x => x.TargetPlannedPeriods.HasValue)
            .WithMessage("Định mức tổng số tiết kế hoạch phải từ 1 đến 500 tiết.");

        RuleFor(x => x.Notes)
            .MaximumLength(500);
    }
}

public sealed class UpsertTeachingSchedulePlanCommandHandler(ITeachingScheduleService scheduleService)
    : IRequestHandler<UpsertTeachingSchedulePlanCommand, Guid>
{
    public Task<Guid> Handle(
        UpsertTeachingSchedulePlanCommand request,
        CancellationToken cancellationToken)
        => scheduleService.UpsertTeachingSchedulePlanAsync(request, cancellationToken);
}

// 6. Create Scheduled Lesson (Single or Weekly Recurring within Semester) (FR-TT-001..005)
[RequirePermission(PermissionCatalog.TeachingSchedule.Manage)]
public sealed record CreateScheduledLessonCommand(
    Guid CourseOfferingId,
    DateOnly FirstLessonDate,
    int StartPeriod,
    int EndPeriod,
    Guid MainLecturerId,
    IReadOnlyList<Guid> SupportingLecturerIds,
    string RoomOrLocationName,
    string PlannedContent,
    ScheduledLessonKind LessonKind = ScheduledLessonKind.Regular,
    int RepeatWeeksCount = 1,
    bool IsAuthorizedAssignmentOverride = false,
    string? AssignmentOverrideReason = null,
    string? NotesOrReason = null) : ICommand<IReadOnlyList<Guid>>, ITransactionalCommand;

public sealed class CreateScheduledLessonCommandValidator : AbstractValidator<CreateScheduledLessonCommand>
{
    public CreateScheduledLessonCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId).NotEmpty().WithMessage("Bắt buộc chọn Học phần.");
        RuleFor(x => x.MainLecturerId).NotEmpty().WithMessage("Bắt buộc chọn 1 Giảng viên chính cho buổi học (FR-TT-002).");

        RuleFor(x => x.StartPeriod)
            .InclusiveBetween(1, ScheduledLesson.DefaultMaxPeriodsPerDay)
            .WithMessage($"Tiết bắt đầu phải từ 1 đến {ScheduledLesson.DefaultMaxPeriodsPerDay}.");

        RuleFor(x => x.EndPeriod)
            .GreaterThanOrEqualTo(x => x.StartPeriod)
            .WithMessage("Tiết kết thúc phải lớn hơn hoặc bằng tiết bắt đầu.")
            .LessThanOrEqualTo(ScheduledLesson.DefaultMaxPeriodsPerDay)
            .WithMessage($"Tiết kết thúc không vượt quá tiết {ScheduledLesson.DefaultMaxPeriodsPerDay}.");

        RuleFor(x => x.RoomOrLocationName)
            .NotEmpty().WithMessage("Bắt buộc nhập phòng học hoặc địa điểm học (FR-TT-002).")
            .MaximumLength(200);

        RuleFor(x => x.PlannedContent)
            .NotEmpty().WithMessage("Bắt buộc nhập nội dung dự kiến của buổi học (FR-TT-002).")
            .MaximumLength(1000);

        RuleFor(x => x.RepeatWeeksCount)
            .InclusiveBetween(1, 25)
            .WithMessage("Số tuần lặp lại liên tiếp phải từ 1 đến 25 tuần.");

        RuleFor(x => x)
            .Must(x => x.SupportingLecturerIds is null || !x.SupportingLecturerIds.Contains(x.MainLecturerId))
            .WithMessage("Giảng viên chính không được trùng trong danh sách Giảng viên hỗ trợ.");

        RuleFor(x => x.AssignmentOverrideReason)
            .NotEmpty()
            .When(x => x.IsAuthorizedAssignmentOverride)
            .WithMessage("Bắt buộc nhập lý do điều động khi phân công giảng viên ngoài danh sách Học phần (FR-TT-003).");

        RuleFor(x => x.NotesOrReason)
            .NotEmpty()
            .When(x => x.LessonKind != ScheduledLessonKind.Regular)
            .WithMessage("Lịch học bù, dạy thay hoặc dời lịch bắt buộc nhập lý do (FR-TT-004).");
    }
}

public sealed class CreateScheduledLessonCommandHandler(ITeachingScheduleService scheduleService)
    : IRequestHandler<CreateScheduledLessonCommand, IReadOnlyList<Guid>>
{
    public Task<IReadOnlyList<Guid>> Handle(
        CreateScheduledLessonCommand request,
        CancellationToken cancellationToken)
        => scheduleService.CreateScheduledLessonsAsync(request, cancellationToken);
}

// 7. Adjust / Update Scheduled Lesson (Time, Room, Lecturer, Substitute, Content) with mandatory Reason & History (FR-TT-004, FR-TT-005, FR-TT-008)
[RequirePermission(PermissionCatalog.TeachingSchedule.Manage)]
public sealed record UpdateScheduledLessonCommand(
    Guid ScheduledLessonId,
    DateOnly NewLessonDate,
    int NewStartPeriod,
    int NewEndPeriod,
    ScheduledLessonKind LessonKind,
    Guid NewMainLecturerId,
    IReadOnlyList<Guid> NewSupportingLecturerIds,
    string NewRoomOrLocationName,
    string NewPlannedContent,
    bool IsAuthorizedAssignmentOverride,
    string? AssignmentOverrideReason,
    string ChangeReason) : ICommand, ITransactionalCommand;

public sealed class UpdateScheduledLessonCommandValidator : AbstractValidator<UpdateScheduledLessonCommand>
{
    public UpdateScheduledLessonCommandValidator()
    {
        RuleFor(x => x.ScheduledLessonId).NotEmpty();
        RuleFor(x => x.NewMainLecturerId).NotEmpty().WithMessage("Bắt buộc chọn 1 Giảng viên chính.");

        RuleFor(x => x.NewStartPeriod)
            .InclusiveBetween(1, ScheduledLesson.DefaultMaxPeriodsPerDay);

        RuleFor(x => x.NewEndPeriod)
            .GreaterThanOrEqualTo(x => x.NewStartPeriod)
            .WithMessage("Tiết kết thúc phải lớn hơn hoặc bằng tiết bắt đầu.")
            .LessThanOrEqualTo(ScheduledLesson.DefaultMaxPeriodsPerDay);

        RuleFor(x => x.NewRoomOrLocationName)
            .NotEmpty().WithMessage("Phòng/địa điểm học không được để trống.")
            .MaximumLength(200);

        RuleFor(x => x.NewPlannedContent)
            .NotEmpty().WithMessage("Nội dung dự kiến không được để trống.")
            .MaximumLength(1000);

        RuleFor(x => x.ChangeReason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do thay đổi lịch giảng dạy để lưu vết (FR-TT-008).")
            .MaximumLength(500);

        RuleFor(x => x)
            .Must(x => x.NewSupportingLecturerIds is null || !x.NewSupportingLecturerIds.Contains(x.NewMainLecturerId))
            .WithMessage("Giảng viên chính không được trùng trong danh sách Giảng viên hỗ trợ.");

        RuleFor(x => x.AssignmentOverrideReason)
            .NotEmpty()
            .When(x => x.IsAuthorizedAssignmentOverride)
            .WithMessage("Bắt buộc nhập lý do điều động khi phân công giảng viên ngoài danh sách Học phần (FR-TT-003).");
    }
}

public sealed class UpdateScheduledLessonCommandHandler(ITeachingScheduleService scheduleService)
    : IRequestHandler<UpdateScheduledLessonCommand>
{
    public Task Handle(
        UpdateScheduledLessonCommand request,
        CancellationToken cancellationToken)
        => scheduleService.UpdateScheduledLessonAsync(request, cancellationToken);
}

// 8. Cancel / Mark Holiday or Leave on Scheduled Lesson (FR-TT-004, FR-TT-008)
[RequirePermission(PermissionCatalog.TeachingSchedule.Manage)]
public sealed record CancelScheduledLessonCommand(
    Guid ScheduledLessonId,
    string Reason) : ICommand, ITransactionalCommand;

public sealed class CancelScheduledLessonCommandValidator : AbstractValidator<CancelScheduledLessonCommand>
{
    public CancelScheduledLessonCommandValidator()
    {
        RuleFor(x => x.ScheduledLessonId).NotEmpty();
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do báo nghỉ / hủy buổi học (FR-TT-004, FR-TT-008).")
            .MaximumLength(500);
    }
}

public sealed class CancelScheduledLessonCommandHandler(ITeachingScheduleService scheduleService)
    : IRequestHandler<CancelScheduledLessonCommand>
{
    public Task Handle(
        CancelScheduledLessonCommand request,
        CancellationToken cancellationToken)
        => scheduleService.CancelScheduledLessonAsync(request, cancellationToken);
}

// 9. Schedule Make-Up Lesson linked to an original cancelled/active lesson (FR-TT-004, FR-TT-005, FR-TT-008)
[RequirePermission(PermissionCatalog.TeachingSchedule.Manage)]
public sealed record CreateMakeUpScheduledLessonCommand(
    Guid CourseOfferingId,
    Guid? ReferenceOriginalLessonId,
    bool CancelOrRescheduleOriginalIfActive,
    DateOnly MakeUpDate,
    int StartPeriod,
    int EndPeriod,
    Guid MainLecturerId,
    IReadOnlyList<Guid> SupportingLecturerIds,
    string RoomOrLocationName,
    string PlannedContent,
    bool IsAuthorizedAssignmentOverride,
    string? AssignmentOverrideReason,
    string Reason) : ICommand<Guid>, ITransactionalCommand;

public sealed class CreateMakeUpScheduledLessonCommandValidator : AbstractValidator<CreateMakeUpScheduledLessonCommand>
{
    public CreateMakeUpScheduledLessonCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId).NotEmpty();
        RuleFor(x => x.MainLecturerId).NotEmpty().WithMessage("Bắt buộc chọn Giảng viên chính cho buổi học bù.");
        RuleFor(x => x.StartPeriod).InclusiveBetween(1, ScheduledLesson.DefaultMaxPeriodsPerDay);
        RuleFor(x => x.EndPeriod)
            .GreaterThanOrEqualTo(x => x.StartPeriod)
            .LessThanOrEqualTo(ScheduledLesson.DefaultMaxPeriodsPerDay);
        RuleFor(x => x.RoomOrLocationName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.PlannedContent).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Bắt buộc nhập lý do xếp lịch học bù (FR-TT-004, FR-TT-008).")
            .MaximumLength(500);
        RuleFor(x => x)
            .Must(x => x.SupportingLecturerIds is null || !x.SupportingLecturerIds.Contains(x.MainLecturerId))
            .WithMessage("Giảng viên chính không được trùng trong danh sách Giảng viên hỗ trợ.");
        RuleFor(x => x.AssignmentOverrideReason)
            .NotEmpty()
            .When(x => x.IsAuthorizedAssignmentOverride)
            .WithMessage("Bắt buộc nhập lý do khi phân công giảng viên ngoài danh sách Học phần.");
    }
}

public sealed class CreateMakeUpScheduledLessonCommandHandler(ITeachingScheduleService scheduleService)
    : IRequestHandler<CreateMakeUpScheduledLessonCommand, Guid>
{
    public Task<Guid> Handle(
        CreateMakeUpScheduledLessonCommand request,
        CancellationToken cancellationToken)
        => scheduleService.CreateMakeUpScheduledLessonAsync(request, cancellationToken);
}

// 10. Publish Teaching Schedule for a Course Offering (re-verifies zero conflicts before publishing) (FR-TT-005)
[RequirePermission(PermissionCatalog.TeachingSchedule.Manage)]
public sealed record PublishTeachingScheduleCommand(
    Guid CourseOfferingId,
    string? ReasonOrNotes = null) : ICommand, ITransactionalCommand;

public sealed class PublishTeachingScheduleCommandValidator : AbstractValidator<PublishTeachingScheduleCommand>
{
    public PublishTeachingScheduleCommandValidator()
    {
        RuleFor(x => x.CourseOfferingId).NotEmpty();
        RuleFor(x => x.ReasonOrNotes).MaximumLength(500);
    }
}

public sealed class PublishTeachingScheduleCommandHandler(ITeachingScheduleService scheduleService)
    : IRequestHandler<PublishTeachingScheduleCommand>
{
    public Task Handle(
        PublishTeachingScheduleCommand request,
        CancellationToken cancellationToken)
        => scheduleService.PublishTeachingScheduleAsync(request, cancellationToken);
}
