using FluentValidation;
using MediatR;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Application.Features.Academic;

// =============================================================================
// SLICE 3C QUERIES – ATTENDANCE SUMMARY, HISTORY, STATISTICS, ALERTS & EXPORT
// NOTE (FR-ATT-002): Zero manual attendance-entry/override Commands exist by design;
// all attendance figures are derived strictly from confirmed ElectronicClassJournals.
// =============================================================================

[RequirePermission(PermissionCatalog.Attendance.View)]
public sealed record GetAttendanceOverviewQuery(
    Guid? AcademicYearIdFilter = null,
    Guid? SemesterIdFilter = null,
    Guid? FacultyIdFilter = null,
    Guid? ClassIdFilter = null,
    Guid? CourseOfferingIdFilter = null)
    : IQuery<AttendanceOverviewKpiDto>;

internal sealed class GetAttendanceOverviewQueryHandler(IAttendanceService service)
    : IRequestHandler<GetAttendanceOverviewQuery, AttendanceOverviewKpiDto>
{
    public Task<AttendanceOverviewKpiDto> Handle(
        GetAttendanceOverviewQuery request,
        CancellationToken cancellationToken)
        => service.GetAttendanceOverviewKpisAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Attendance.View)]
public sealed record GetStudentAttendanceSummariesPagedQuery : PagedQuery<StudentCourseAttendanceItemDto>
{
    public Guid? AcademicYearIdFilter { get; init; }
    public Guid? SemesterIdFilter { get; init; }
    public Guid? FacultyIdFilter { get; init; }
    public Guid? ClassIdFilter { get; init; }
    public ClassType? ClassTypeFilter { get; init; }
    public Guid? CourseOfferingIdFilter { get; init; }
    public AttendanceEligibilityOutcome? EligibilityFilter { get; init; }
    public AttendanceWarningLevel? WarningLevelFilter { get; init; }
    public bool OnlyWithUnexcusedAbsences { get; init; }
    public bool OnlyAbnormalWarnings { get; init; }
}

internal sealed class GetStudentAttendanceSummariesPagedQueryHandler(IAttendanceService service)
    : IRequestHandler<GetStudentAttendanceSummariesPagedQuery, PagedResult<StudentCourseAttendanceItemDto>>
{
    public Task<PagedResult<StudentCourseAttendanceItemDto>> Handle(
        GetStudentAttendanceSummariesPagedQuery request,
        CancellationToken cancellationToken)
        => service.GetStudentAttendanceSummariesPagedAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Attendance.View)]
public sealed record GetStudentCourseAttendanceDetailQuery(
    Guid CourseOfferingId,
    Guid StudentId)
    : IQuery<StudentCourseAttendanceDetailDto>;

public sealed class GetStudentCourseAttendanceDetailQueryValidator
    : AbstractValidator<GetStudentCourseAttendanceDetailQuery>
{
    public GetStudentCourseAttendanceDetailQueryValidator()
    {
        RuleFor(x => x.CourseOfferingId)
            .NotEmpty().WithMessage("Bắt buộc chọn Học phần cần tra cứu chuyên cần.");

        RuleFor(x => x.StudentId)
            .NotEmpty().WithMessage("Bắt buộc xác định Học viên cần tra cứu lịch sử chuyên cần.");
    }
}

internal sealed class GetStudentCourseAttendanceDetailQueryHandler(IAttendanceService service)
    : IRequestHandler<GetStudentCourseAttendanceDetailQuery, StudentCourseAttendanceDetailDto>
{
    public Task<StudentCourseAttendanceDetailDto> Handle(
        GetStudentCourseAttendanceDetailQuery request,
        CancellationToken cancellationToken)
        => service.GetStudentCourseAttendanceDetailAsync(
            request.CourseOfferingId,
            request.StudentId,
            cancellationToken);
}

[RequirePermission(PermissionCatalog.Attendance.View)]
public sealed record GetAttendanceStatisticsQuery(
    AttendanceStatisticsGroupBy GroupBy = AttendanceStatisticsGroupBy.ByCourseOffering,
    Guid? AcademicYearIdFilter = null,
    Guid? SemesterIdFilter = null,
    Guid? FacultyIdFilter = null,
    Guid? ClassIdFilter = null,
    ClassType? ClassTypeFilter = null)
    : IQuery<IReadOnlyList<AttendanceStatisticsRowDto>>;

public sealed class GetAttendanceStatisticsQueryValidator
    : AbstractValidator<GetAttendanceStatisticsQuery>
{
    public GetAttendanceStatisticsQueryValidator()
    {
        RuleFor(x => x.GroupBy)
            .IsInEnum().WithMessage("Tiêu chí nhóm thống kê chuyên cần không hợp lệ.");
    }
}

internal sealed class GetAttendanceStatisticsQueryHandler(IAttendanceService service)
    : IRequestHandler<GetAttendanceStatisticsQuery, IReadOnlyList<AttendanceStatisticsRowDto>>
{
    public Task<IReadOnlyList<AttendanceStatisticsRowDto>> Handle(
        GetAttendanceStatisticsQuery request,
        CancellationToken cancellationToken)
        => service.GetAttendanceStatisticsAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Attendance.View)]
public sealed record GetAbnormalAttendanceAlertsQuery(
    Guid? SemesterIdFilter = null,
    Guid? FacultyIdFilter = null,
    Guid? ClassIdFilter = null,
    Guid? CourseOfferingIdFilter = null,
    AttendanceAlertKind? AlertKindFilter = null)
    : IQuery<IReadOnlyList<AbnormalAttendanceAlertItemDto>>;

internal sealed class GetAbnormalAttendanceAlertsQueryHandler(IAttendanceService service)
    : IRequestHandler<GetAbnormalAttendanceAlertsQuery, IReadOnlyList<AbnormalAttendanceAlertItemDto>>
{
    public Task<IReadOnlyList<AbnormalAttendanceAlertItemDto>> Handle(
        GetAbnormalAttendanceAlertsQuery request,
        CancellationToken cancellationToken)
        => service.GetAbnormalAttendanceAlertsAsync(request, cancellationToken);
}

[RequirePermission(PermissionCatalog.Attendance.View)]
public sealed record ExportAttendanceReportQuery(
    AttendanceReportExportFormat Format,
    Guid? AcademicYearIdFilter = null,
    Guid? SemesterIdFilter = null,
    Guid? FacultyIdFilter = null,
    Guid? ClassIdFilter = null,
    ClassType? ClassTypeFilter = null,
    Guid? CourseOfferingIdFilter = null,
    AttendanceEligibilityOutcome? EligibilityFilter = null,
    bool OnlyAbnormalWarnings = false)
    : IQuery<ExportedFileDto>;

public sealed class ExportAttendanceReportQueryValidator
    : AbstractValidator<ExportAttendanceReportQuery>
{
    public ExportAttendanceReportQueryValidator()
    {
        RuleFor(x => x.Format)
            .IsInEnum().WithMessage("Định dạng báo cáo chuyên cần cần xuất không hợp lệ.");
    }
}

internal sealed class ExportAttendanceReportQueryHandler(IAttendanceService service)
    : IRequestHandler<ExportAttendanceReportQuery, ExportedFileDto>
{
    public Task<ExportedFileDto> Handle(
        ExportAttendanceReportQuery request,
        CancellationToken cancellationToken)
        => service.ExportAttendanceReportAsync(request, cancellationToken);
}
