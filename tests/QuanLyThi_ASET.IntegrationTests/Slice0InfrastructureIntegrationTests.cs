using FluentAssertions;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using QuanLyThi_ASET.Application;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Features.System;
using QuanLyThi_ASET.Domain.Audit;
using QuanLyThi_ASET.Domain.Notification;
using QuanLyThi_ASET.Infrastructure;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;

namespace QuanLyThi_ASET.IntegrationTests;

public sealed class Slice0InfrastructureIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = $"QuanLyThi_ASET_Test_{Guid.NewGuid():N}";
    private string _testConnectionString = string.Empty;
    private ServiceProvider _serviceProvider = null!;

    public async Task InitializeAsync()
    {
        var baseConnection = Environment.GetEnvironmentVariable("ASET_TEST_SQL_SERVER")
            ?? "Server=localhost;Database=master;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        var builder = new SqlConnectionStringBuilder(baseConnection)
        {
            InitialCatalog = _databaseName
        };
        _testConnectionString = builder.ConnectionString;

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _testConnectionString,
                ["Smtp:Enabled"] = "false"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment
        {
            EnvironmentName = Environments.Development,
            ApplicationName = "QuanLyThi_ASET.IntegrationTests",
            ContentRootPath = AppContext.BaseDirectory
        });
        services.AddApplicationServices();
        services.AddInfrastructureServices(config, enableHostedWorkers: false);

        _serviceProvider = services.BuildServiceProvider();

        var heartbeat = _serviceProvider.GetRequiredService<IBackgroundWorkerHeartbeat>();
        var clock = _serviceProvider.GetRequiredService<IBusinessClock>();
        heartbeat.RecordHeartbeat(clock.UtcNow);

        await DatabaseInitializer.InitializeDatabaseAsync(_serviceProvider);
    }

    public async Task DisposeAsync()
    {
        await _serviceProvider.DisposeAsync();
        SqlConnection.ClearAllPools();

        var masterBuilder = new SqlConnectionStringBuilder(_testConnectionString)
        {
            InitialCatalog = "master"
        };

        await using var conn = new SqlConnection(masterBuilder.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            IF DB_ID(N'{_databaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{_databaseName}];
            END
            """;
        await cmd.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task DatabaseInitializer_Should_Apply_Migrations_And_Seed_Confirmed_BusinessConfigurations_Idempotently()
    {
        // Running initializer a second time must be idempotent
        await DatabaseInitializer.InitializeDatabaseAsync(_serviceProvider);

        await using var scope = _serviceProvider.CreateAsyncScope();
        var auditDb = scope.ServiceProvider.GetRequiredService<AuditDbContext>();

        var configs = await auditDb.BusinessConfigurations.AsNoTracking().ToListAsync();
        configs.Should().HaveCount(8);
        configs.Select(c => c.Key).Should().Contain([
            "Auth.SessionTimeoutMinutes",
            "Auth.LockoutPolicy",
            "Grade.FormulaParameters",
            "Grade.ImprovementScoreSelection",
            "Examination.AttemptLimits",
            "Eligibility.AttendanceRule",
            "ClassJournal.PeriodVariancePolicy",
            "Eligibility.DefaultRules"
        ]);
    }

    [Fact]
    public async Task SharedConnectionTransactionCoordinator_Should_Commit_And_Rollback_Across_Multiple_DbContexts_Atomically()
    {
        // 1. Atomic Commit across AuditDbContext + NotificationDbContext
        var committedActionCode = $"TEST_COMMIT_{Guid.NewGuid():N}";
        await using (var commitScope = _serviceProvider.CreateAsyncScope())
        {
            var txCoordinator = commitScope.ServiceProvider.GetRequiredService<ITransactionCoordinator>();
            var auditDb = commitScope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var notificationDb = commitScope.ServiceProvider.GetRequiredService<NotificationDbContext>();
            var clock = commitScope.ServiceProvider.GetRequiredService<IBusinessClock>();

            await txCoordinator.ExecuteInTransactionAsync(async ct =>
            {
                auditDb.AuditLogs.Add(AuditLog.Create(
                    Guid.NewGuid(),
                    "qldt_tester",
                    committedActionCode,
                    "GradeSheet",
                    "GS-100",
                    clock.BusinessNow));
                await auditDb.SaveChangesAsync(ct);

                notificationDb.OutboxMessages.Add(OutboxMessage.Create(
                    "GradeSheetPublishedEvent",
                    """{"gradeSheetCode":"GS-100"}""",
                    clock.BusinessNow,
                    idempotencyKey: committedActionCode));
                await notificationDb.SaveChangesAsync(ct);

                return true;
            });
        }

        // 2. Atomic Rollback across AuditDbContext + NotificationDbContext when failure occurs after first SaveChangesAsync
        var rolledBackActionCode = $"TEST_ROLLBACK_{Guid.NewGuid():N}";
        await using (var rollbackScope = _serviceProvider.CreateAsyncScope())
        {
            var txCoordinator = rollbackScope.ServiceProvider.GetRequiredService<ITransactionCoordinator>();
            var auditDb = rollbackScope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var notificationDb = rollbackScope.ServiceProvider.GetRequiredService<NotificationDbContext>();
            var clock = rollbackScope.ServiceProvider.GetRequiredService<IBusinessClock>();

            var act = async () => await txCoordinator.ExecuteInTransactionAsync<bool>(async ct =>
            {
                auditDb.AuditLogs.Add(AuditLog.Create(
                    Guid.NewGuid(),
                    "qldt_tester",
                    rolledBackActionCode,
                    "GradeSheet",
                    "GS-999",
                    clock.BusinessNow));
                await auditDb.SaveChangesAsync(ct);

                notificationDb.OutboxMessages.Add(OutboxMessage.Create(
                    "GradeSheetPublishedEvent",
                    """{"gradeSheetCode":"GS-999"}""",
                    clock.BusinessNow,
                    idempotencyKey: rolledBackActionCode));
                await notificationDb.SaveChangesAsync(ct);

                throw new InvalidOperationException("Simulated mid-transaction failure after saving to both schemas.");
            });

            await act.Should().ThrowAsync<InvalidOperationException>();
        }

        // 3. Verify SQL Server state in a clean scope
        await using var verifyScope = _serviceProvider.CreateAsyncScope();
        var verifyAuditDb = verifyScope.ServiceProvider.GetRequiredService<AuditDbContext>();
        var verifyNotificationDb = verifyScope.ServiceProvider.GetRequiredService<NotificationDbContext>();

        (await verifyAuditDb.AuditLogs.AnyAsync(x => x.Action == committedActionCode)).Should().BeTrue();
        (await verifyNotificationDb.OutboxMessages.AnyAsync(x => x.IdempotencyKey == committedActionCode)).Should().BeTrue();

        (await verifyAuditDb.AuditLogs.AnyAsync(x => x.Action == rolledBackActionCode)).Should().BeFalse();
        (await verifyNotificationDb.OutboxMessages.AnyAsync(x => x.IdempotencyKey == rolledBackActionCode)).Should().BeFalse();
    }

    [Fact]
    public async Task GetSystemStatusQuery_Should_Report_Connected_SqlServer_And_All_Seven_Schemas_Ready()
    {
        await using var scope = _serviceProvider.CreateAsyncScope();
        var userContext = scope.ServiceProvider.GetRequiredService<QuanLyThi_ASET.Infrastructure.Security.ScopedCurrentUserContext>();
        userContext.HydrateFromPrincipal(new System.Security.Claims.ClaimsPrincipal(
            new System.Security.Claims.ClaimsIdentity(
            [
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, "admin_health_test"),
                new System.Security.Claims.Claim(
                    QuanLyThi_ASET.Infrastructure.Security.ScopedCurrentUserContext.PermissionClaimType,
                    QuanLyThi_ASET.Domain.Identity.PermissionCatalog.System.ViewHealth)
            ], "TestAuth")));

        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var status = await mediator.Send(new GetSystemStatusQuery());

        status.IsSqlServerConnected.Should().BeTrue();
        status.IsBackgroundWorkerHealthy.Should().BeTrue();
        status.Schemas.Should().HaveCount(7);
        status.Schemas.All(s => s.IsReady).Should().BeTrue();
    }
}
