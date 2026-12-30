using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Audit;
using QuanLyThi_ASET.Infrastructure.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;
using QuanLyThi_ASET.Infrastructure.Persistence.Examination;
using QuanLyThi_ASET.Infrastructure.Persistence.Grade;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Seed;

namespace QuanLyThi_ASET.Infrastructure.Persistence;

/// <summary>
/// Applies EF Core migrations across all bounded DbContexts, seeds confirmed baseline BusinessConfigurations,
/// seeds Roles/Permissions metadata, and optionally seeds Development-only demo accounts.
/// </summary>
public static class DatabaseInitializer
{
    public static async Task InitializeDatabaseAsync(
        IServiceProvider rootServices,
        CancellationToken cancellationToken = default)
    {
        await using var scope = rootServices.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseInitializer");
        var clock = sp.GetRequiredService<IBusinessClock>();
        var environment = sp.GetRequiredService<IHostEnvironment>();
        var configuration = sp.GetRequiredService<IConfiguration>();

        var contexts = new IBoundedDbContext[]
        {
            sp.GetRequiredService<AuditDbContext>(),
            sp.GetRequiredService<NotificationDbContext>(),
            sp.GetRequiredService<IdentityDbContext>(),
            sp.GetRequiredService<PersonnelDbContext>(),
            sp.GetRequiredService<AcademicDbContext>(),
            sp.GetRequiredService<ExaminationDbContext>(),
            sp.GetRequiredService<GradeDbContext>()
        };

        foreach (var context in contexts)
        {
            var db = context.AsDbContext.Database;
            if (db.GetMigrations().Any())
            {
                logger.LogInformation(
                    "Applying EF Core migrations for {ContextName} (Schema: [{Schema}])...",
                    context.GetType().Name,
                    context.SchemaName);
                await db.MigrateAsync(cancellationToken);
            }
        }

        var auditDb = sp.GetRequiredService<AuditDbContext>();
        var identityDb = sp.GetRequiredService<IdentityDbContext>();
        var personnelDb = sp.GetRequiredService<PersonnelDbContext>();
        var academicDb = sp.GetRequiredService<AcademicDbContext>();
        var gradeDb = sp.GetRequiredService<GradeDbContext>();
        var examinationDb = sp.GetRequiredService<ExaminationDbContext>();
        var approvedCandidateProvider = sp.GetRequiredService<IEligibilityApprovedCandidateProvider>();
        var passwordHasher = sp.GetRequiredService<IPasswordHasher<ApplicationUser>>();

        await SeedConfirmedBusinessConfigurationsAsync(auditDb, clock.BusinessNow, cancellationToken);

        await IdentityCatalogAndDemoSeeder.SeedAsync(
            identityDb,
            auditDb,
            passwordHasher,
            environment,
            configuration,
            clock.BusinessNow,
            logger,
            cancellationToken);

        await PersonnelDemoSeeder.SeedDevelopmentPersonnelAsync(
            personnelDb,
            identityDb,
            environment,
            configuration,
            clock.BusinessNow,
            logger,
            cancellationToken);

        await AcademicDemoSeeder.SeedDevelopmentAcademicAsync(
            academicDb,
            personnelDb,
            environment,
            configuration,
            clock.BusinessNow,
            logger,
            cancellationToken);

        await GradeDemoSeeder.SeedDevelopmentComponentGradesAsync(
            gradeDb,
            academicDb,
            personnelDb,
            environment,
            configuration,
            clock.BusinessNow,
            logger,
            cancellationToken);

        var attendanceSynchronizer = sp.GetRequiredService<IAttendanceSummarySynchronizer>();
        await attendanceSynchronizer.SynchronizeAllMissingSummariesAsync(cancellationToken);

        await ExaminationDemoSeeder.SeedDevelopmentExaminationsAsync(
            examinationDb,
            academicDb,
            personnelDb,
            approvedCandidateProvider,
            environment,
            configuration,
            clock.BusinessNow,
            logger,
            cancellationToken);
    }

    private static async Task SeedConfirmedBusinessConfigurationsAsync(
        AuditDbContext auditDb,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var defaults = new (string Key, string Category, string ValueJson, string DisplayName, string Description)[]
        {
            (
                "Auth.SessionTimeoutMinutes",
                "Security",
                "30",
                "Thời gian hết hạn phiên đăng nhập (phút)",
                "Mặc định đề xuất 30 phút theo tài liệu yêu cầu mục 13."
            ),
            (
                "Auth.LockoutPolicy",
                "Security",
                """{"maxFailedAttempts":5,"lockoutMinutes":15}""",
                "Chính sách khóa tạm thời khi đăng nhập sai",
                "Khóa tạm thời 15 phút sau 5 lần đăng nhập sai liên tiếp (FR-IAM-008)."
            ),
            (
                "Grade.FormulaParameters",
                "Grade",
                """{"componentWeight":0.4,"finalExamWeight":0.6,"roundingStep":0.5,"roundBpBeforeHp":true,"passThreshold":5.0}""",
                "Tham số công thức tính điểm học phần",
                "HP = BP * 40% + CP * 60%, làm tròn BP đến 0,5 trước khi tính HP (FR-GR-007..013)."
            ),
            (
                "Grade.ImprovementScoreSelection",
                "Grade",
                "\"HIGHEST_SCORE\"",
                "Quy tắc chọn điểm CP chính thức khi thi cải thiện",
                "Chọn điểm CP cao nhất giữa các lần thi, cho phép cấu hình (FR-GR-015)."
            ),
            (
                "Examination.AttemptLimits",
                "Examination",
                """{"maxRetakeAttempts":1,"maxImprovementAttempts":1,"invigilatorsPerRoom":2}""",
                "Giới hạn số lần thi lại/cải thiện và định biên coi thi",
                "Tối đa 1 lần thi lại CP, 1 lần cải thiện CP, cố định 2 cán bộ coi thi mỗi phòng (FR-REG-014, FR-EX-012)."
            ),
            (
                AttendanceEligibilityEvaluator.BusinessConfigurationKey,
                "Academic",
                """{"maxAllowedAbsenceRate":0.20,"includeExcusedAbsences":true}""",
                "Quy tắc điều kiện chuyên cần dự thi theo tỷ lệ tiết kế hoạch",
                "Học viên vắng vượt quá 20% tổng số tiết kế hoạch của Học phần (AttendanceRate > 0.20) không đủ điều kiện dự thi; đúng bằng 20% vẫn đủ điều kiện (FR-ATT-007, DEC-ADR-017)."
            ),
            (
                ClassJournalPeriodVariancePolicy.BusinessConfigurationKey,
                "Academic",
                """{"maxExtraPeriodsOverScheduled":0,"maxAdHocPeriodsWithoutExplanation":6,"absoluteMaxPeriodsPerSession":12}""",
                "Chính sách kiểm soát giới hạn số tiết thực tế trên Sổ đầu bài",
                "Yêu cầu bắt buộc nhập giải trình khi số tiết thực tế vượt số tiết lịch dự kiến hoặc buổi phát sinh vượt ngưỡng cấu hình (FR-LOG-010, DEC-ADR-016)."
            ),
            (
                ExamEligibilityPolicyOptions.BusinessConfigurationKey,
                "Academic",
                """{"minComponentScoreBp":5.0,"additionalConditions":[]}""",
                "Quy tắc mặc định xét duyệt tư cách dự thi kết thúc học phần",
                "Điểm bộ phận BP tối thiểu 5,0 đã được Khoa xác nhận, kết hợp điều kiện chuyên cần (vắng <= 20% tiết kế hoạch), trạng thái học viên Đang học và danh sách điều kiện bổ sung do QLĐT cấu hình (FR-ELG-001..008, FR-EX-016)."
            )
        };

        var existingKeys = await auditDb.BusinessConfigurations
            .Select(x => x.Key)
            .ToListAsync(cancellationToken);

        var existingSet = existingKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool addedAny = false;

        foreach (var item in defaults)
        {
            if (!existingSet.Contains(item.Key))
            {
                auditDb.BusinessConfigurations.Add(BusinessConfiguration.Create(
                    item.Key,
                    item.Category,
                    item.ValueJson,
                    item.DisplayName,
                    item.Description,
                    now,
                    "system-bootstrap"));
                addedAny = true;
            }
        }

        if (addedAny)
        {
            await auditDb.SaveChangesAsync(cancellationToken);
        }
    }
}
