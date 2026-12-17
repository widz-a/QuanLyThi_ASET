using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Features.System;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.BackgroundJobs;
using QuanLyThi_ASET.Infrastructure.Email;
using QuanLyThi_ASET.Infrastructure.HealthChecks;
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

        services.AddScoped<IAuditService, AuditService>();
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
        where TContext : BoundedDbContextBase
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
