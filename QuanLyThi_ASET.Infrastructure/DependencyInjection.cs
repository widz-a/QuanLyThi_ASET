using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Application.Features.Audit;
using QuanLyThi_ASET.Application.Features.Examination;
using QuanLyThi_ASET.Application.Features.Grade;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Application.Features.System;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Infrastructure.BackgroundJobs;
using QuanLyThi_ASET.Infrastructure.Email;
using QuanLyThi_ASET.Infrastructure.HealthChecks;
using QuanLyThi_ASET.Infrastructure.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;
using QuanLyThi_ASET.Infrastructure.Persistence.Examination;
using QuanLyThi_ASET.Infrastructure.Persistence.Grade;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;
using QuanLyThi_ASET.Infrastructure.Security;
using QuanLyThi_ASET.Infrastructure.Time;

namespace QuanLyThi_ASET.Infrastructure;

public static class DependencyInjection
{
    public const string DefaultConnectionStringName = "DefaultConnection";

    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration,
        bool enableHostedWorkers = true)
    {
        var connectionString = configuration.GetConnectionString(DefaultConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Thiếu cấu hình chuỗi kết nối SQL Server 'ConnectionStrings:{DefaultConnectionStringName}'.");
        }

        services.TryAddSingleton<IConfiguration>(configuration);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IBusinessClock, VietnamBusinessClock>();
        services.AddMemoryCache();

        services.AddScoped<ScopedCorrelationContext>();
        services.AddScoped<ICorrelationContext>(sp => sp.GetRequiredService<ScopedCorrelationContext>());

        services.AddScoped<ScopedCurrentUserContext>();
        services.AddScoped<ICurrentUserService>(sp => sp.GetRequiredService<ScopedCurrentUserContext>());
        services.AddScoped<IDataScopeService>(sp => sp.GetRequiredService<ScopedCurrentUserContext>());

        // Shared SqlConnection & Cross-DbContext Transaction Coordinator per DI scope (ADR-009)
        services.AddScoped(_ => new SharedSqlConnectionHolder(connectionString));
        services.AddScoped<ITransactionCoordinator, SharedConnectionTransactionCoordinator>();
        services.AddScoped<AuditableEntitySaveChangesInterceptor>();

        // Register all 7 bounded DbContexts sharing the scope's SqlConnection with isolated __EFMigrationsHistory tables
        RegisterBoundedDbContext<IdentityDbContext>(services, DatabaseSchemas.Identity);
        RegisterBoundedDbContext<PersonnelDbContext>(services, DatabaseSchemas.Personnel);
        RegisterBoundedDbContext<AcademicDbContext>(services, DatabaseSchemas.Academic);
        RegisterBoundedDbContext<ExaminationDbContext>(services, DatabaseSchemas.Examination);
        RegisterBoundedDbContext<GradeDbContext>(services, DatabaseSchemas.Grade);
        RegisterBoundedDbContext<NotificationDbContext>(services, DatabaseSchemas.Notification);
        RegisterBoundedDbContext<AuditDbContext>(services, DatabaseSchemas.Audit);

        // ASP.NET Core Identity Core + BCrypt PasswordHasher (SRS Section 5.2, ADR-004, ADR-010)
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequiredLength = AccountDelegationPolicy.MinPasswordLength;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.User.RequireUniqueEmail = false; // Handled via filtered unique index so optional student emails can be NULL
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<IdentityDbContext>();

        // Override default PBKDF2 PasswordHasher with BCrypt
        services.AddSingleton<IPasswordHasher<ApplicationUser>, BcryptPasswordHasher<ApplicationUser>>();

        services.AddScoped<IIdentityAccountService, IdentityAccountService>();
        services.AddScoped<IPersonnelService, PersonnelService>();
        services.AddScoped<IAcademicService, AcademicService>();
        services.AddScoped<ITeachingScheduleService, TeachingScheduleService>();
        services.AddScoped<AttendanceService>();
        services.AddScoped<IAttendanceService>(sp => sp.GetRequiredService<AttendanceService>());
        services.AddScoped<IAttendanceSummarySynchronizer>(sp => sp.GetRequiredService<AttendanceService>());
        services.AddScoped<IClassJournalService, ClassJournalService>();
        services.AddScoped<IComponentGradeService, ComponentGradeService>();
        services.TryAddScoped<IComponentGradeReadProvider, GradeModuleComponentGradeReadProvider>();
        services.AddScoped<ExamEligibilityService>();
        services.AddScoped<IExamEligibilityService>(sp => sp.GetRequiredService<ExamEligibilityService>());
        services.AddScoped<IEligibilityApprovedCandidateProvider>(sp => sp.GetRequiredService<ExamEligibilityService>());
        services.AddScoped<IExaminationService, ExaminationService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<IAuditQueryService, AuditQueryService>();
        services.AddScoped<ISystemHealthQueryService, SystemHealthQueryService>();

        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.AddTransient<IEmailService, SmtpEmailService>();

        services.AddSingleton<IBackgroundWorkerHeartbeat, BackgroundWorkerHeartbeat>();
        if (enableHostedWorkers && !EF.IsDesignTime)
        {
            services.AddHostedService<DurableWorkHostedService>();
        }

        services.AddHealthChecks()
            .AddCheck<SqlServerDatabaseHealthCheck>("sqlserver")
            .AddCheck<SmtpConfigurationHealthCheck>("smtp")
            .AddCheck<BackgroundWorkerHealthCheck>("background_worker");

        return services;
    }

    private static void RegisterBoundedDbContext<TContext>(
        IServiceCollection services,
        string schemaName)
        where TContext : DbContext, IBoundedDbContext
    {
        services.AddDbContext<TContext>((sp, options) =>
        {
            var connectionHolder = sp.GetRequiredService<SharedSqlConnectionHolder>();
            var auditInterceptor = sp.GetRequiredService<AuditableEntitySaveChangesInterceptor>();

            options.UseSqlServer(
                connectionHolder.GetOrCreateConnection(),
                sql =>
                {
                    sql.MigrationsHistoryTable("__EFMigrationsHistory", schemaName);
                    sql.MigrationsAssembly(typeof(DependencyInjection).Assembly.FullName);
                });

            options.AddInterceptors(auditInterceptor);
        });
    }
}
