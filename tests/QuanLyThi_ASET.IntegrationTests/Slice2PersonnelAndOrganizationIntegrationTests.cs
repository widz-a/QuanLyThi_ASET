using FluentAssertions;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using QuanLyThi_ASET.Application;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.IntegrationTests;

public sealed class Slice2PersonnelAndOrganizationIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = $"QuanLyThi_ASET_Slice2_{Guid.NewGuid():N}";
    private string _testConnectionString = string.Empty;
    private ServiceProvider _provider = null!;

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

        _provider = services.BuildServiceProvider();
        await DatabaseInitializer.InitializeDatabaseAsync(_provider);
    }

    public async Task DisposeAsync()
    {
        await _provider.DisposeAsync();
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
    public async Task Full_Personnel_Lifecycle_Faculties_Lecturers_Classes_PlatoonTransfer_CustomMemberships_HomeroomSync_And_DataScopes_Should_Work_EndToEnd()
    {
        // 0. Production must start clean with 0 seeded personnel records
        await using (var initScope = _provider.CreateAsyncScope())
        {
            var pDb = initScope.ServiceProvider.GetRequiredService<PersonnelDbContext>();
            (await pDb.Faculties.CountAsync()).Should().Be(0);
            (await pDb.Students.CountAsync()).Should().Be(0);

            var mediator = initScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new InitializeFirstAdminCommand(
                "sysadmin",
                "sysadmin@aset.edu.vn",
                "Quản trị viên Hệ thống",
                "Admin@2026!",
                "Admin@2026!",
                "127.0.0.1"));
        }

        var adminAuth = await LoginAsync("sysadmin", "Admin@2026!");

        // 1. Admin creates QLDT and PQLHV accounts; QLDT creates 2 Faculties; Admin creates Faculty Head CNTT & 2 Homeroom Staff accounts + 2 Student accounts
        Guid facCnttId;
        Guid facAnmId;
        Guid homeroomUser1Id;
        Guid homeroomUser2Id;

        await using (var adminScope = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminScope.ServiceProvider.GetRequiredService<IMediator>();

            await mediator.Send(new CreateUserAccountCommand(
                "cb_qldt", "Cán bộ QLĐT", "qldt@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-QLDT", "QLDT", "Phòng QLĐT", "Cán bộ",
                [SystemRoles.AcademicAffairs],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "ALL", "Toàn trường")]));

            await mediator.Send(new CreateUserAccountCommand(
                "cb_pqlhv", "Cán bộ PQLHV", "pqlhv@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-PQLHV", "PQLHV", "Phòng QLHV", "Cán bộ",
                [SystemRoles.StudentAffairs],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "ALL", "Toàn trường")]));

            homeroomUser1Id = await mediator.Send(new CreateUserAccountCommand(
                "cb_cn_01", "Cán bộ Chủ nhiệm 1", "cn01@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CN-01", "PQLHV", "Phòng QLHV", "Cán bộ",
                [SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            homeroomUser2Id = await mediator.Send(new CreateUserAccountCommand(
                "cb_cn_02", "Cán bộ Chủ nhiệm 2", "cn02@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CN-02", "PQLHV", "Phòng QLHV", "Cán bộ",
                [SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            // Technical Admin must NOT be allowed to browse Student profiles by default (04_RBAC_PERMISSION_MATRIX L45)
            var adminViewStudents = async () => await mediator.Send(new GetStudentsPagedQuery { PageIndex = 1, PageSize = 10 });
            await adminViewStudents.Should().ThrowAsync<ForbiddenAccessException>();
        }

        var qldtAuth = await LoginAsync("cb_qldt", "MatKhau@123");
        await using (var qldtScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtScope.ServiceProvider.GetRequiredService<IMediator>();
            facCnttId = await mediator.Send(new CreateFacultyCommand("K-CNTT", "Khoa Công nghệ thông tin", "CNTT & ATTT"));
            facAnmId = await mediator.Send(new CreateFacultyCommand("K-ANM", "Khoa An ninh mạng", "An ninh mạng"));
        }

        // Create Faculty Head scoped strictly to K-CNTT
        await using (var adminScope2 = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminScope2.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new CreateUserAccountCommand(
                "tk_cntt", "Trưởng khoa CNTT", "tkcntt@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-TK-CNTT", "K-CNTT", "Khoa CNTT", "Trưởng khoa",
                [SystemRoles.Faculty],
                [new ScopeAssignmentSpec(DataScopeType.Faculty, facCnttId, "K-CNTT", "Khoa CNTT")]));
        }

        // 2. Faculty Head CNTT creates Lecturer in K-CNTT, is blocked from K-ANM, and Faculty with Lecturers cannot be soft-deleted
        var tkCnttAuth = await LoginAsync("tk_cntt", "MatKhau@123");
        await using (var tkScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = tkScope.ServiceProvider.GetRequiredService<IMediator>();

            var lecId = await mediator.Send(new CreateLecturerCommand(
                "GV-CNTT-10", "Đặng Bảo Nam", Gender.Male, new DateOnly(1985, 4, 12),
                "baonam@aset.edu.vn", null, facCnttId, "Giảng viên", "Tiến sĩ", "An toàn phần mềm", null));
            lecId.Should().NotBeEmpty();

            var crossFacultyLecturer = async () => await mediator.Send(new CreateLecturerCommand(
                "GV-ANM-10", "Lê Hải Sơn", Gender.Male, null,
                null, null, facAnmId, "Giảng viên", "Thạc sĩ", "Điều tra số", null));
            await crossFacultyLecturer.Should().ThrowAsync<ForbiddenAccessException>();
        }

        await using (var qldtDeleteCheck = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtDeleteCheck.ServiceProvider.GetRequiredService<IMediator>();
            var deleteActiveFaculty = async () => await mediator.Send(new DeleteFacultyCommand(facCnttId, "Thử xóa khoa đang có GV"));
            await deleteActiveFaculty.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "FACULTY_HAS_LECTURERS");
        }

        // 3. PQLHV creates PLATOON & auto-coded CUSTOM classes, Staff profiles, Homeroom Assignments, Students, Status changes & Platoon transfers
        var pqlhvAuth = await LoginAsync("cb_pqlhv", "MatKhau@123");
        Guid platoonB1Id;
        Guid platoonB2Id;
        Guid customEng1Id;
        Guid customEng2Id;
        Guid student1UserId;
        Guid student1Id;
        Guid student2Id;

        await using (var pqlhvScope = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = pqlhvScope.ServiceProvider.GetRequiredService<IMediator>();

            platoonB1Id = await mediator.Send(new CreateClassCommand("B1-D48", "Trung đội B1-D48", ClassType.Platoon, "D48", null));
            platoonB2Id = await mediator.Send(new CreateClassCommand("B2-D48", "Trung đội B2-D48", ClassType.Platoon, "D48", null));

            // FR-DATA-009: Leave Code blank to verify automatic unique code generation
            customEng1Id = await mediator.Send(new CreateClassCommand(null, "Tiếng Anh Nhóm 1", ClassType.Custom, "D48", null));
            customEng2Id = await mediator.Send(new CreateClassCommand(null, "Tiếng Anh Nhóm 2", ClassType.Custom, "D48", null));

            var detailCustom1 = await mediator.Send(new GetClassDetailQuery(customEng1Id));
            var detailCustom2 = await mediator.Send(new GetClassDetailQuery(customEng2Id));
            detailCustom1.ClassInfo.Code.Should().StartWith("GRP-");
            detailCustom2.ClassInfo.Code.Should().NotBe(detailCustom1.ClassInfo.Code);

            // Create Staff profiles linked to homeroomUser1Id & homeroomUser2Id
            var staffHr1Id = await mediator.Send(new CreateStaffProfileCommand(
                "CB-CN-01", "Cán bộ Chủ nhiệm 1", Gender.Male, null, "cn01@aset.edu.vn", null,
                "Phòng Quản lý học viên", "Chủ nhiệm", homeroomUser1Id));

            var staffHr2Id = await mediator.Send(new CreateStaffProfileCommand(
                "CB-CN-02", "Cán bộ Chủ nhiệm 2", Gender.Male, null, "cn02@aset.edu.vn", null,
                "Phòng Quản lý học viên", "Chủ nhiệm", homeroomUser2Id));

            // Assign Staff 1 as Homeroom of BOTH B1-D48 and CUSTOM English 1 (1 officer -> multiple classes per FR-DATA-008)
            await mediator.Send(new AssignHomeroomTeacherCommand(platoonB1Id, staffHr1Id, "Phân công đầu năm"));
            await mediator.Send(new AssignHomeroomTeacherCommand(customEng1Id, staffHr1Id, "Phụ trách lớp Tiếng Anh 1"));

            // Now replace Staff 1 with Staff 2 on B1-D48 -> Staff 1 history preserved, Staff 2 becomes sole active homeroom on B1-D48
            await mediator.Send(new AssignHomeroomTeacherCommand(platoonB1Id, staffHr2Id, "Điều chuyển công tác chủ nhiệm"));

            var b1Detail = await mediator.Send(new GetClassDetailQuery(platoonB1Id));
            b1Detail.ClassInfo.ActiveHomeroomStaffId.Should().Be(staffHr2Id);
            b1Detail.HomeroomHistory.Should().HaveCount(2);
            b1Detail.HomeroomHistory.Count(h => h.EndAt == null).Should().Be(1);

            // Create Student user account + Student profile in B1-D48, plus a second Student in B1-D48
            student1UserId = await mediator.Send(new CreateUserAccountCommand(
                "hv480100", "Học viên Vũ Minh Khôi", null, null, "HocVien@123",
                AccountCategory.Student, "HV480100", "B1-D48", "Trung đội B1-D48", "Học viên",
                [SystemRoles.Student],
                [new ScopeAssignmentSpec(DataScopeType.Class, platoonB1Id, "B1-D48", "Trung đội B1-D48")]));

            student1Id = await mediator.Send(new CreateStudentCommand(
                "HV480100", "Vũ Minh Khôi", new DateOnly(2006, 9, 2), Gender.Male, "Hà Nội",
                null, null, platoonB1Id, student1UserId));

            student2Id = await mediator.Send(new CreateStudentCommand(
                "HV480101", "Lê Quốc Bảo", new DateOnly(2006, 2, 14), Gender.Male, "Hải Dương",
                null, null, platoonB1Id, null));

            // Enroll Student 1 into TWO CUSTOM classes simultaneously (FR-DATA-006)
            await mediator.Send(new AddStudentToCustomClassCommand(customEng1Id, student1Id, "Nhóm tiếng Anh 1"));
            await mediator.Send(new AddStudentToCustomClassCommand(customEng2Id, student1Id, "Bồi dưỡng thêm nhóm 2"));

            // Transfer Student 1 from PLATOON B1-D48 to PLATOON B2-D48 (FR-DATA-006, FR-DATA-007)
            await mediator.Send(new TransferStudentPlatoonCommand(student1Id, platoonB2Id, "Điều chuyển sang Trung đội B2"));

            // Change Student 1 status to OnLeave with date & reason (FR-DATA-003)
            await mediator.Send(new ChangeStudentStatusCommand(
                student1Id,
                StudentStatus.OnLeave,
                new DateOnly(2026, 12, 17),
                "Bảo lưu học tập tạm thời"));

            var stu1Detail = await mediator.Send(new GetStudentDetailQuery(student1Id));
            stu1Detail.Profile.CurrentPlatoonClassId.Should().Be(platoonB2Id);
            stu1Detail.Profile.ActiveCustomClassCodes.Should().HaveCount(2);
            stu1Detail.StatusHistories.Should().HaveCount(2);
            // 1 ended PLATOON (B1) + 1 active PLATOON (B2) + 2 active CUSTOM = 4 membership rows preserved!
            stu1Detail.ClassMemberships.Should().HaveCount(4);
            stu1Detail.ClassMemberships.Count(m => m.ClassType == ClassType.Platoon && m.EndDate == null).Should().Be(1);
            stu1Detail.ClassMemberships.Count(m => m.ClassType == ClassType.Platoon && m.EndDate != null).Should().Be(1);
        }

        // 4. Verify SQL Server Filtered Unique Index physically rejects a second active PLATOON membership for the same student!
        await using (var rawDbScope = _provider.CreateAsyncScope())
        {
            var pDb = rawDbScope.ServiceProvider.GetRequiredService<PersonnelDbContext>();
            pDb.ClassMemberships.Add(ClassMembership.Enroll(
                student1Id,
                platoonB1Id,
                ClassType.Platoon,
                DateTimeOffset.UtcNow,
                "bypass-attempt"));

            var duplicatePlatoonAct = async () => await pDb.SaveChangesAsync();
            await duplicatePlatoonAct.Should().ThrowAsync<DbUpdateException>(
                "SQL Server filtered unique index UX_ClassMemberships_Student_ActivePlatoon must block a second active PLATOON");
        }

        // 5. Verify Homeroom Staff 2 (assigned ONLY to B1-D48 via AssignHomeroomTeacherCommand!) sees Student 2 (in B1) and CANNOT see Student 1 (transferred to B2)!
        var hr2Auth = await LoginAsync("cb_cn_02", "MatKhau@123");
        await using (var hr2Scope = await CreateAuthenticatedScopeAsync(hr2Auth))
        {
            var mediator = hr2Scope.ServiceProvider.GetRequiredService<IMediator>();

            var hr2Classes = await mediator.Send(new GetClassesPagedQuery { PageIndex = 1, PageSize = 20 });
            hr2Classes.Items.Select(c => c.Id).Should().ContainSingle().Which.Should().Be(platoonB1Id);

            var hr2Students = await mediator.Send(new GetStudentsPagedQuery { PageIndex = 1, PageSize = 20 });
            hr2Students.Items.Select(s => s.Id).Should().ContainSingle().Which.Should().Be(student2Id);

            var viewOtherClassStudent = async () => await mediator.Send(new GetStudentDetailQuery(student1Id));
            await viewOtherClassStudent.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 6. Verify Student 1 logging in sees ONLY their own profile (1 row) and cannot access Student 2's detail!
        var stu1Auth = await LoginAsync("hv480100", "HocVien@123");
        await using (var stu1Scope = await CreateAuthenticatedScopeAsync(stu1Auth))
        {
            var mediator = stu1Scope.ServiceProvider.GetRequiredService<IMediator>();

            var ownList = await mediator.Send(new GetStudentsPagedQuery { PageIndex = 1, PageSize = 20 });
            ownList.Items.Select(s => s.Id).Should().ContainSingle().Which.Should().Be(student1Id);

            var peekPeerAct = async () => await mediator.Send(new GetStudentDetailQuery(student2Id));
            await peekPeerAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 7. Verify Profile-Linked Account Creation (Selecting Student / Lecturer without manual GUIDs or re-typing names)
        Guid student2UserId;
        await using (var hr2AccountScope = await CreateAuthenticatedScopeAsync(hr2Auth))
        {
            var mediator = hr2AccountScope.ServiceProvider.GetRequiredService<IMediator>();

            var hrLookups = await mediator.Send(new GetAccountManagementLookupsQuery());
            var unlinkedStu2 = hrLookups.UnlinkedStudents.Should().ContainSingle().Subject;
            unlinkedStu2.StudentId.Should().Be(student2Id);
            unlinkedStu2.SuggestedUserName.Should().Be("hv480101");

            student2UserId = await mediator.Send(new CreateUserAccountCommand(
                UserName: unlinkedStu2.SuggestedUserName,
                FullName: string.Empty,
                Email: null,
                PhoneNumber: null,
                InitialPassword: "Aset@480101",
                Category: AccountCategory.Student,
                OrganizationCode: null,
                UnitOrClassCode: null,
                UnitOrClassName: null,
                PositionTitle: null,
                RoleCodes: [SystemRoles.Student],
                Scopes: [],
                LinkedStudentId: student2Id));

            student2UserId.Should().NotBeEmpty();

            var hrLookupsAfter = await mediator.Send(new GetAccountManagementLookupsQuery());
            hrLookupsAfter.UnlinkedStudents.Should().BeEmpty();

            var duplicateLinkAct = async () => await mediator.Send(new CreateUserAccountCommand(
                UserName: "hv480101_dup",
                FullName: string.Empty,
                Email: null,
                PhoneNumber: null,
                InitialPassword: "Aset@480101",
                Category: AccountCategory.Student,
                OrganizationCode: null,
                UnitOrClassCode: null,
                UnitOrClassName: null,
                PositionTitle: null,
                RoleCodes: [SystemRoles.Student],
                Scopes: [],
                LinkedStudentId: student2Id));
            await duplicateLinkAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "STUDENT_ALREADY_HAS_ACCOUNT");
        }

        // Student 2 logs in immediately and sees their own linked Student profile
        var stu2Auth = await LoginAsync("hv480101", "Aset@480101");
        await using (var stu2Scope = await CreateAuthenticatedScopeAsync(stu2Auth))
        {
            var mediator = stu2Scope.ServiceProvider.GetRequiredService<IMediator>();
            var stu2Own = await mediator.Send(new GetStudentsPagedQuery { PageIndex = 1, PageSize = 10 });
            var stu2Row = stu2Own.Items.Should().ContainSingle().Subject;
            stu2Row.Id.Should().Be(student2Id);
            stu2Row.UserId.Should().Be(student2UserId);
        }

        // Faculty Head K-CNTT selects unlinked Lecturer GV-CNTT-10 and creates their account without manual GUIDs
        await using (var tkAccountScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = tkAccountScope.ServiceProvider.GetRequiredService<IMediator>();

            var tkLookups = await mediator.Send(new GetAccountManagementLookupsQuery());
            var unlinkedLec = tkLookups.UnlinkedStaff.Should().ContainSingle().Subject;
            unlinkedLec.StaffCode.Should().Be("GV-CNTT-10");
            unlinkedLec.IsLecturer.Should().BeTrue();
            unlinkedLec.SuggestedUserName.Should().Be("gv_cntt_10");

            var lecUserId = await mediator.Send(new CreateUserAccountCommand(
                UserName: unlinkedLec.SuggestedUserName,
                FullName: string.Empty,
                Email: null,
                PhoneNumber: null,
                InitialPassword: "Aset@102030",
                Category: AccountCategory.Staff,
                OrganizationCode: null,
                UnitOrClassCode: null,
                UnitOrClassName: null,
                PositionTitle: null,
                RoleCodes: [SystemRoles.Lecturer],
                Scopes: [],
                LinkedStaffId: unlinkedLec.StaffId));

            lecUserId.Should().NotBeEmpty();

            var tkLookupsAfter = await mediator.Send(new GetAccountManagementLookupsQuery());
            tkLookupsAfter.UnlinkedStaff.Should().BeEmpty();
        }

        var lecAuth = await LoginAsync("gv_cntt_10", "Aset@102030");
        await using (var lecScope = await CreateAuthenticatedScopeAsync(lecAuth))
        {
            var mediator = lecScope.ServiceProvider.GetRequiredService<IMediator>();
            var ownLecturers = await mediator.Send(new GetLecturersPagedQuery { PageIndex = 1, PageSize = 10 });
            ownLecturers.Items.Should().ContainSingle().Which.StaffCode.Should().Be("GV-CNTT-10");
        }
    }

    private async Task<AuthenticationOutcomeDto> LoginAsync(string identifier, string password)
    {
        await using var scope = _provider.CreateAsyncScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var result = await mediator.Send(new AuthenticateUserCommand(identifier, password, "127.0.0.1", "xUnit"));
        result.IsSucceeded.Should().BeTrue(result.ErrorMessage);
        return result;
    }

    private async Task<AsyncServiceScope> CreateAuthenticatedScopeAsync(AuthenticationOutcomeDto auth)
    {
        var scope = _provider.CreateAsyncScope();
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
