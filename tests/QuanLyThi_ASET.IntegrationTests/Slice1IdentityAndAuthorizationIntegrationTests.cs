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
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Audit;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Infrastructure;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.IntegrationTests;

public sealed class Slice1IdentityAndAuthorizationIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = $"QuanLyThi_ASET_Slice1_{Guid.NewGuid():N}";
    private string _testConnectionString = string.Empty;
    private ServiceProvider _productionProvider = null!;

    public async Task InitializeAsync()
    {
        var baseConnection = Environment.GetEnvironmentVariable("ASET_TEST_SQL_SERVER")
            ?? "Server=localhost;Database=master;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        var builder = new SqlConnectionStringBuilder(baseConnection)
        {
            InitialCatalog = _databaseName
        };
        _testConnectionString = builder.ConnectionString;

        // Boot in Production mode with EnableDevelopmentDemoAccounts = true to prove Production NEVER seeds demo accounts!
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _testConnectionString,
                ["Smtp:Enabled"] = "false",
                ["Seed:EnableDevelopmentDemoAccounts"] = "true"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment
        {
            EnvironmentName = Environments.Production,
            ApplicationName = "QuanLyThi_ASET.IntegrationTests",
            ContentRootPath = AppContext.BaseDirectory
        });
        services.AddApplicationServices();
        services.AddInfrastructureServices(config, enableHostedWorkers: false);

        _productionProvider = services.BuildServiceProvider();
        await DatabaseInitializer.InitializeDatabaseAsync(_productionProvider);
    }

    public async Task DisposeAsync()
    {
        await _productionProvider.DisposeAsync();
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
    public async Task Full_Identity_Lifecycle_Setup_Login_Lockout_MultiRole_DataScope_Revocation_And_PersonalAudit_Should_Work_EndToEnd()
    {
        // 1. Verify Production environment seeded 9 roles & 35 permissions, and 0 demo users
        await using (var checkScope = _productionProvider.CreateAsyncScope())
        {
            var identityDb = checkScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            (await identityDb.Roles.CountAsync()).Should().Be(9);
            (await identityDb.Permissions.CountAsync()).Should().Be(PermissionCatalog.AllDefinitions.Count);
            (await identityDb.Users.CountAsync()).Should().Be(0, "Production must NEVER create demo accounts");

            var mediator = checkScope.ServiceProvider.GetRequiredService<IMediator>();
            (await mediator.Send(new GetInitialSetupStatusQuery())).Should().BeTrue();
        }

        // 2. Initialize First Admin once, then verify Setup is permanently locked on second attempt
        Guid adminUserId;
        await using (var setupScope = _productionProvider.CreateAsyncScope())
        {
            var mediator = setupScope.ServiceProvider.GetRequiredService<IMediator>();
            adminUserId = await mediator.Send(new InitializeFirstAdminCommand(
                "sysadmin",
                "sysadmin@aset.edu.vn",
                "Quản trị viên Hệ thống",
                "Admin@2026!",
                "Admin@2026!",
                "127.0.0.1"));

            adminUserId.Should().NotBeEmpty();
            (await mediator.Send(new GetInitialSetupStatusQuery())).Should().BeFalse();

            var secondSetup = async () => await mediator.Send(new InitializeFirstAdminCommand(
                "attacker",
                "attacker@aset.edu.vn",
                "Attacker",
                "Attacker@123",
                "Attacker@123",
                "127.0.0.1"));

            await secondSetup.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "SETUP_ALREADY_COMPLETED");
        }

        // 3. Login by Username AND by Email
        AuthenticationOutcomeDto adminAuth;
        await using (var loginScope = _productionProvider.CreateAsyncScope())
        {
            var mediator = loginScope.ServiceProvider.GetRequiredService<IMediator>();

            var byEmail = await mediator.Send(new AuthenticateUserCommand(
                "sysadmin@aset.edu.vn",
                "Admin@2026!",
                "127.0.0.1",
                "xUnitTestAgent"));
            byEmail.IsSucceeded.Should().BeTrue();

            adminAuth = await mediator.Send(new AuthenticateUserCommand(
                "sysadmin",
                "Admin@2026!",
                "127.0.0.1",
                "xUnitTestAgent"));
            adminAuth.IsSucceeded.Should().BeTrue();
            adminAuth.SessionKey.Should().NotBeNullOrWhiteSpace();
        }

        // 4. Create Multi-Role Officer (PQLHV + CHU_NHIEM B1 + COI_THI), Faculty Heads (CNTT & ANM), and Students (B1 & B2)
        var facultyCnttId = Guid.NewGuid();
        var facultyAnmId = Guid.NewGuid();
        var classB1Id = Guid.NewGuid();
        var classB2Id = Guid.NewGuid();

        Guid multiRoleOfficerId;
        Guid facultyCnttHeadId;
        Guid lecturerAnmId;
        Guid homeroomB1OnlyId;
        Guid studentB1Id;
        Guid studentB2Id;

        await using (var adminActionScope = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminActionScope.ServiceProvider.GetRequiredService<IMediator>();

            multiRoleOfficerId = await mediator.Send(new CreateUserAccountCommand(
                "cb_pqlhv_multi",
                "Cán bộ Đa Vai Trò",
                "multi@aset.edu.vn",
                "0912345678",
                "MatKhau@123",
                AccountCategory.Staff,
                "CB-MULTI-01",
                "P-QLHV",
                "Phòng Quản lý học viên",
                "Cán bộ PQLHV kiêm Chủ nhiệm",
                [SystemRoles.StudentAffairs, SystemRoles.HomeroomTeacher, SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.Class, classB1Id, "B1", "Trung đội B1")]));

            facultyCnttHeadId = await mediator.Send(new CreateUserAccountCommand(
                "truongkhoa_cntt",
                "Trưởng khoa CNTT",
                "tk_cntt@aset.edu.vn",
                null,
                "MatKhau@123",
                AccountCategory.Staff,
                "CB-CNTT-01",
                "K-CNTT",
                "Khoa CNTT",
                "Trưởng khoa",
                [SystemRoles.Faculty],
                [new ScopeAssignmentSpec(DataScopeType.Faculty, facultyCnttId, "K-CNTT", "Khoa CNTT")]));

            lecturerAnmId = await mediator.Send(new CreateUserAccountCommand(
                "gv_anm_01",
                "Giảng viên Khoa ANM",
                "gv_anm@aset.edu.vn",
                null,
                "MatKhau@123",
                AccountCategory.Staff,
                "GV-ANM-01",
                "K-ANM",
                "Khoa An ninh mạng",
                "Giảng viên",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Faculty, facultyAnmId, "K-ANM", "Khoa An ninh mạng")]));

            homeroomB1OnlyId = await mediator.Send(new CreateUserAccountCommand(
                "cn_b1_only",
                "Chủ nhiệm B1",
                "cnb1@aset.edu.vn",
                null,
                "MatKhau@123",
                AccountCategory.Staff,
                "CB-CNB1",
                "B1",
                "Trung đội B1",
                "Chủ nhiệm",
                [SystemRoles.HomeroomTeacher],
                [new ScopeAssignmentSpec(DataScopeType.Class, classB1Id, "B1", "Trung đội B1")]));
        }

        // Verify Multi-role permission aggregation & create students in B1 and B2 via PQLHV
        var multiOfficerAuth = await LoginAsync("cb_pqlhv_multi", "MatKhau@123");
        await using (var multiScope = await CreateAuthenticatedScopeAsync(multiOfficerAuth))
        {
            var currentUser = multiScope.ServiceProvider.GetRequiredService<ICurrentUserService>();
            // Aggregated from PQLHV + CHU_NHIEM + COI_THI
            currentUser.HasPermission(PermissionCatalog.Identity.CreateStudentAccounts).Should().BeTrue();
            currentUser.HasPermission(PermissionCatalog.Examination.ConfirmCandidateList).Should().BeTrue();
            currentUser.HasPermission(PermissionCatalog.Examination.RecordAttendanceAndIncidents).Should().BeTrue();
            // Must NOT have grade entry permission
            currentUser.HasPermission(PermissionCatalog.Grades.EnterFinalGrades).Should().BeFalse();

            var mediator = multiScope.ServiceProvider.GetRequiredService<IMediator>();

            // Student with NULL email (optional per FR-DATA-002!)
            studentB1Id = await mediator.Send(new CreateUserAccountCommand(
                "hv_b1_01",
                "Học viên B1",
                null,
                null,
                "HocVien@123",
                AccountCategory.Student,
                "HV-B1-01",
                "B1",
                "Trung đội B1",
                "Học viên",
                [SystemRoles.Student],
                [new ScopeAssignmentSpec(DataScopeType.Class, classB1Id, "B1", "Trung đội B1")]));

            studentB2Id = await mediator.Send(new CreateUserAccountCommand(
                "hv_b2_01",
                "Học viên B2",
                null,
                null,
                "HocVien@123",
                AccountCategory.Student,
                "HV-B2-01",
                "B2",
                "Trung đội B2",
                "Học viên",
                [SystemRoles.Student],
                [new ScopeAssignmentSpec(DataScopeType.Class, classB2Id, "B2", "Trung đội B2")]));
        }

        // 5. Verify Data Scope isolation:
        // 5a. Faculty Head CNTT cannot see or disable Lecturer in Faculty ANM
        var cnttHeadAuth = await LoginAsync("truongkhoa_cntt", "MatKhau@123");
        await using (var cnttScope = await CreateAuthenticatedScopeAsync(cnttHeadAuth))
        {
            var mediator = cnttScope.ServiceProvider.GetRequiredService<IMediator>();
            var visible = await mediator.Send(new GetAccountsPagedQuery { PageIndex = 1, PageSize = 50 });
            visible.Items.Select(x => x.Id).Should().Contain(facultyCnttHeadId);
            visible.Items.Select(x => x.Id).Should().NotContain(lecturerAnmId);

            var crossFacultyDisable = async () => await mediator.Send(
                new ChangeAccountStatusCommand(lecturerAnmId, AccountStatus.Disabled, "Thử khóa chéo khoa"));
            await crossFacultyDisable.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 5b. Homeroom B1 sees ONLY Student B1, NOT Student B2, and cannot reset Student B2's password
        var homeroomB1Auth = await LoginAsync("cn_b1_only", "MatKhau@123");
        await using (var homeroomScope = await CreateAuthenticatedScopeAsync(homeroomB1Auth))
        {
            var mediator = homeroomScope.ServiceProvider.GetRequiredService<IMediator>();
            var visible = await mediator.Send(new GetAccountsPagedQuery { PageIndex = 1, PageSize = 50 });
            visible.Items.Select(x => x.Id).Should().ContainSingle().Which.Should().Be(studentB1Id);
            visible.Items.Select(x => x.Id).Should().NotContain(studentB2Id);

            var crossClassReset = async () => await mediator.Send(
                new ResetUserPasswordByAuthorityCommand(studentB2Id, "NewPass@123", "Thử đặt lại chéo lớp"));
            await crossClassReset.Should().ThrowAsync<ForbiddenAccessException>();

            // Personal Audit History (FR-AUD-003): Homeroom B1 sees ONLY their own login audit, never sysadmin's or PQLHV's audits
            var myHistory = await mediator.Send(new GetMyActivityHistoryPagedQuery { PageIndex = 1, PageSize = 50 });
            myHistory.Items.Should().NotBeEmpty();
            myHistory.Items.All(a => a.ActorIdentifier == "cn_b1_only").Should().BeTrue();
        }

        // 6. Verify 5-failure temporary lockout on Student B1
        await using (var lockoutScope = _productionProvider.CreateAsyncScope())
        {
            var mediator = lockoutScope.ServiceProvider.GetRequiredService<IMediator>();
            for (int attempt = 1; attempt <= 5; attempt++)
            {
                var failed = await mediator.Send(new AuthenticateUserCommand("hv_b1_01", "SaiMatKhau!", "127.0.0.1", "Test"));
                failed.IsSucceeded.Should().BeFalse();
            }

            // 6th attempt even with CORRECT password must be rejected while temporarily locked!
            var whileLocked = await mediator.Send(new AuthenticateUserCommand("hv_b1_01", "HocVien@123", "127.0.0.1", "Test"));
            whileLocked.IsSucceeded.Should().BeFalse();
            whileLocked.ErrorMessage.Should().Contain("khóa tạm thời");
        }

        // 7. Verify immediate session revocation when Admin disables Lecturer ANM
        var lecturerAuth = await LoginAsync("gv_anm_01", "MatKhau@123");
        lecturerAuth.IsSucceeded.Should().BeTrue();

        await using (var adminDisableScope = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminDisableScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ChangeAccountStatusCommand(
                lecturerAnmId,
                AccountStatus.Disabled,
                "Tạm ngừng công tác"));
        }

        await using (var verifyRevokedScope = _productionProvider.CreateAsyncScope())
        {
            var identityService = verifyRevokedScope.ServiceProvider.GetRequiredService<IIdentityAccountService>();
            var sessionCheck = await identityService.ValidateAndHydrateSessionAsync(
                lecturerAuth.UserId!.Value,
                lecturerAuth.SessionKey!,
                lecturerAuth.SecurityStamp);

            sessionCheck.Should().BeNull("disabling an account must immediately revoke all active sessions");
        }
    }

    private async Task<AuthenticationOutcomeDto> LoginAsync(string identifier, string password)
    {
        await using var scope = _productionProvider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var result = await mediator.Send(new AuthenticateUserCommand(identifier, password, "127.0.0.1", "xUnit"));
        result.IsSucceeded.Should().BeTrue(result.ErrorMessage);
        return result;
    }

    private async Task<AsyncServiceScope> CreateAuthenticatedScopeAsync(AuthenticationOutcomeDto auth)
    {
        var scope = _productionProvider.CreateAsyncScope();
        var identityService = scope.ServiceProvider.GetRequiredService<IIdentityAccountService>();
        var userContext = scope.ServiceProvider.GetRequiredService<ScopedCurrentUserContext>();

        var validated = await identityService.ValidateAndHydrateSessionAsync(
            auth.UserId!.Value,
            auth.SessionKey!,
            auth.SecurityStamp);

        validated.Should().NotBeNull();
        userContext.HydrateFromValidatedSession(validated!, auth.SessionKey!, "127.0.0.1");
        return scope;
    }
}
