using FluentAssertions;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using QuanLyThi_ASET.Application;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Infrastructure;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.IntegrationTests.Support;

public sealed record TestAccount(Guid Id, string UserName);

/// <summary>
/// One isolated SQL Server database per test class, with a signed-in officer for each delegated authority.
/// Every test creates its own target accounts, so tests never depend on each other.
/// </summary>
public sealed class AccountAuthorizationFixture : IAsyncLifetime
{
    public const string InitialPassword = "MatKhau@123";
    public const string InitialUnitCode = "DV-BAN-DAU";
    public const string InitialUnitName = "Đơn vị ban đầu";

    private readonly string _databaseName = $"QuanLyThi_ASET_AccountAuth_{Guid.NewGuid():N}";
    private string _connectionString = string.Empty;
    private int _accountCounter;

    public ServiceProvider Provider { get; private set; } = null!;

    public Guid FacultyId { get; } = Guid.NewGuid();
    public Guid OtherFacultyId { get; } = Guid.NewGuid();

    public AuthenticationOutcomeDto SystemAdmin { get; private set; } = null!;
    public AuthenticationOutcomeDto StudentAffairs { get; private set; } = null!;
    public AuthenticationOutcomeDto AcademicAffairs { get; private set; } = null!;
    public AuthenticationOutcomeDto FacultyHead { get; private set; } = null!;

    public static ScopeAssignmentSpec Scope(DataScopeType type, Guid? targetId = null)
        => new(type, targetId, null, $"Phạm vi {type}");

    public async Task InitializeAsync()
    {
        var baseConnection = Environment.GetEnvironmentVariable("ASET_TEST_SQL_SERVER")
            ?? "Server=localhost;Database=master;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        _connectionString = new SqlConnectionStringBuilder(baseConnection) { InitialCatalog = _databaseName }.ConnectionString;

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = _connectionString,
                ["Smtp:Enabled"] = "false"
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

        Provider = services.BuildServiceProvider();
        await DatabaseInitializer.InitializeDatabaseAsync(Provider);

        await using (var setupScope = Provider.CreateAsyncScope())
        {
            await setupScope.ServiceProvider.GetRequiredService<IMediator>().Send(new InitializeFirstAdminCommand(
                "sysadmin", "sysadmin@aset.edu.vn", "Quản trị viên Hệ thống", InitialPassword, InitialPassword, "127.0.0.1"));
        }

        SystemAdmin = await LoginAsync("sysadmin");
        StudentAffairs = await CreateSignedInStaffAsync([SystemRoles.StudentAffairs], Scope(DataScopeType.Institution));
        AcademicAffairs = await CreateSignedInStaffAsync([SystemRoles.AcademicAffairs], Scope(DataScopeType.Institution));
        FacultyHead = await CreateSignedInStaffAsync([SystemRoles.Faculty], Scope(DataScopeType.Faculty, FacultyId));
    }

    public async Task DisposeAsync()
    {
        await Provider.DisposeAsync();
        SqlConnection.ClearAllPools();

        var master = new SqlConnectionStringBuilder(_connectionString) { InitialCatalog = "master" };
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            IF DB_ID(N'{_databaseName}') IS NOT NULL
            BEGIN
                ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{_databaseName}];
            END
            """;
        await command.ExecuteNonQueryAsync();
    }

    public Task<TestAccount> CreateStaffAsync(IReadOnlyList<string> roles, params ScopeAssignmentSpec[] scopes)
        => CreateAccountAsync(SystemAdmin, AccountCategory.Staff, roles, scopes);

    public Task<TestAccount> CreateStudentAsync(Guid classId)
        => CreateAccountAsync(StudentAffairs, AccountCategory.Student, [SystemRoles.Student], Scope(DataScopeType.Class, classId));

    public async Task<TestAccount> CreateAccountAsync(
        AuthenticationOutcomeDto creator,
        AccountCategory category,
        IReadOnlyList<string> roles,
        params ScopeAssignmentSpec[] scopes)
    {
        var userName = $"tai_khoan_{Interlocked.Increment(ref _accountCounter):D3}";
        var id = await SendAsync(creator, new CreateUserAccountCommand(
            userName, $"Tài khoản {userName}", null, null, InitialPassword,
            category, null, InitialUnitCode, InitialUnitName, null, roles, scopes));

        return new TestAccount(id, userName);
    }

    public async Task<AuthenticationOutcomeDto> CreateSignedInStaffAsync(
        IReadOnlyList<string> roles,
        params ScopeAssignmentSpec[] scopes)
        => await LoginAsync((await CreateStaffAsync(roles, scopes)).UserName);

    public async Task<AuthenticationOutcomeDto> LoginAsync(string userName, string password = InitialPassword)
    {
        await using var scope = Provider.CreateAsyncScope();
        var outcome = await scope.ServiceProvider.GetRequiredService<IMediator>()
            .Send(new AuthenticateUserCommand(userName, password, "127.0.0.1", "xUnit"));
        outcome.IsSucceeded.Should().BeTrue(outcome.ErrorMessage);
        return outcome;
    }

    public async Task SendAsync(AuthenticationOutcomeDto actor, IRequest request)
    {
        await using var scope = await CreateAuthenticatedScopeAsync(actor);
        await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    public async Task<TResponse> SendAsync<TResponse>(AuthenticationOutcomeDto actor, IRequest<TResponse> request)
    {
        await using var scope = await CreateAuthenticatedScopeAsync(actor);
        return await scope.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    public async Task<Guid> GetAccountIdAsync(string userName)
    {
        await using var scope = Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users
            .Where(u => u.UserName == userName)
            .Select(u => u.Id)
            .SingleAsync();
    }

    public async Task<AccountStatus> GetStatusAsync(Guid userId)
    {
        await using var scope = Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users
            .Where(u => u.Id == userId)
            .Select(u => u.Status)
            .SingleAsync();
    }

    public async Task<(string? Code, string? Name)> GetUnitAsync(Guid userId)
    {
        await using var scope = Provider.CreateAsyncScope();
        var user = await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users
            .AsNoTracking()
            .SingleAsync(u => u.Id == userId);
        return (user.UnitOrClassCode, user.UnitOrClassName);
    }

    public async Task<IReadOnlyList<string>> GetRolesAsync(Guid userId)
    {
        await using var scope = Provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        return await (
            from ur in db.UserRoles
            join r in db.Roles on ur.RoleId equals r.Id
            where ur.UserId == userId
            select r.Name!)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<ScopeAssignmentSpec>> GetActiveScopesAsync(Guid userId)
    {
        await using var scope = Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().UserDataScopes
            .Where(s => s.UserId == userId && s.IsActive)
            .Select(s => new ScopeAssignmentSpec(s.ScopeType, s.TargetEntityId, s.TargetCode, s.TargetDisplayName))
            .ToListAsync();
    }

    private async Task<AsyncServiceScope> CreateAuthenticatedScopeAsync(AuthenticationOutcomeDto auth)
    {
        var scope = Provider.CreateAsyncScope();
        var validated = await scope.ServiceProvider.GetRequiredService<IIdentityAccountService>()
            .ValidateAndHydrateSessionAsync(auth.UserId!.Value, auth.SessionKey!, auth.SecurityStamp);

        validated.Should().NotBeNull();
        scope.ServiceProvider.GetRequiredService<ScopedCurrentUserContext>()
            .HydrateFromValidatedSession(validated!, auth.SessionKey!, "127.0.0.1");
        return scope;
    }
}
