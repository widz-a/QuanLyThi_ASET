using System.Text;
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
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.IntegrationTests;

public sealed class Slice3BElectronicClassJournalIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = $"QuanLyThi_ASET_Slice3B_{Guid.NewGuid():N}";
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
    public async Task Full_ElectronicClassJournal_Lifecycle_PlanSeparation_4MonitoringAlerts_TwoTierConfirmation_ControlledReopen_ImmutableVersionSnapshots_ProgressSync_Exports_And_DataScopes_Should_Work_EndToEnd()
    {
        // 0. Production environment starts completely clean with 0 seeded journals/actual lessons
        await using (var initScope = _provider.CreateAsyncScope())
        {
            var aDb = initScope.ServiceProvider.GetRequiredService<AcademicDbContext>();
            (await aDb.ActualLessons.CountAsync()).Should().Be(0);
            (await aDb.ElectronicClassJournals.CountAsync()).Should().Be(0);
            (await aDb.AttendanceRecords.CountAsync()).Should().Be(0);
            (await aDb.ClassJournalVersionSnapshots.CountAsync()).Should().Be(0);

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

        // 1. Setup Accounts across all tested roles: BGD, QLDT, PQLHV, Homeroom B1, Homeroom B2, Faculty CNTT, GV1 (Main), GV2 (Supporting), GV3 (Other Faculty ANM), Invigilator, Student 1
        Guid homeroomB1UserId;
        Guid homeroomB2UserId;
        Guid gv1UserId;
        Guid gv2UserId;
        Guid gv3UserId;

        await using (var adminScope = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminScope.ServiceProvider.GetRequiredService<IMediator>();

            await mediator.Send(new CreateUserAccountCommand(
                "cb_bgd", "Phó Giám đốc", "bgd@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-BGD", "BGD", "Ban Giám đốc", "Phó Giám đốc",
                [SystemRoles.BoardOfDirectors],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "ALL", "Toàn Học viện")]));

            await mediator.Send(new CreateUserAccountCommand(
                "cb_qldt", "Cán bộ QLĐT", "qldt@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-QLDT", "QLDT", "Phòng QLĐT", "Cán bộ",
                [SystemRoles.AcademicAffairs],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "ALL", "Toàn Học viện")]));

            await mediator.Send(new CreateUserAccountCommand(
                "cb_pqlhv", "Cán bộ PQLHV", "pqlhv@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-PQLHV", "PQLHV", "Phòng QLHV", "Cán bộ",
                [SystemRoles.StudentAffairs],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "ALL", "Toàn Học viện")]));

            homeroomB1UserId = await mediator.Send(new CreateUserAccountCommand(
                "cb_cn_b1", "Chủ nhiệm B1", "cnb1@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CN-B1", "PQLHV", "Phòng QLHV", "Chủ nhiệm B1",
                [SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            homeroomB2UserId = await mediator.Send(new CreateUserAccountCommand(
                "cb_cn_b2", "Chủ nhiệm B2", "cnb2@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CN-B2", "PQLHV", "Phòng QLHV", "Chủ nhiệm B2",
                [SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            gv1UserId = await mediator.Send(new CreateUserAccountCommand(
                "gv_01", "Giảng viên 1", "gv01@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "GV-01", "K-CNTT", "Khoa CNTT", "Giảng viên chính",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            gv2UserId = await mediator.Send(new CreateUserAccountCommand(
                "gv_02", "Giảng viên 2", "gv02@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "GV-02", "K-CNTT", "Khoa CNTT", "Giảng viên hỗ trợ",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            gv3UserId = await mediator.Send(new CreateUserAccountCommand(
                "gv_03", "Giảng viên 3", "gv03@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "GV-03", "K-ANM", "Khoa ANM", "Giảng viên ANM",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            await mediator.Send(new CreateUserAccountCommand(
                "cb_coithi", "Cán bộ Coi thi", "coithi@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CT", "QLDT", "Coi thi", "Cán bộ",
                [SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.SessionRoom, Guid.NewGuid(), "P101", "Phòng 101")]));
        }

        // 2. Setup Faculties, Lecturers, Academic Catalog, PLATOON & CUSTOM Classes, Students, CourseOfferings & Slice 3A ScheduledLessons
        var qldtAuth = await LoginAsync("cb_qldt", "MatKhau@123");
        var pqlhvAuth = await LoginAsync("cb_pqlhv", "MatKhau@123");

        Guid facCnttId;
        Guid facAnmId;
        Guid lec1Id;
        Guid lec2Id;
        Guid lec3Id;
        Guid semesterId;
        Guid subAtpmId;
        Guid subDtsoId;
        Guid subTacnId;

        await using (var qldtSetup = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtSetup.ServiceProvider.GetRequiredService<IMediator>();
            facCnttId = await mediator.Send(new CreateFacultyCommand("K-CNTT", "Khoa Công nghệ thông tin", null));
            facAnmId = await mediator.Send(new CreateFacultyCommand("K-ANM", "Khoa An ninh mạng", null));

            lec1Id = await mediator.Send(new CreateLecturerCommand(
                "GV-01", "Đặng Quốc Bảo", Gender.Male, null, "gv01@aset.edu.vn", null,
                facCnttId, "Giảng viên chính", "Thạc sĩ", "ATPM", gv1UserId));
            lec2Id = await mediator.Send(new CreateLecturerCommand(
                "GV-02", "Nguyễn Thị Thu Hà", Gender.Female, null, "gv02@aset.edu.vn", null,
                facCnttId, "Giảng viên", "Thạc sĩ", "Ngoại ngữ CNTT", gv2UserId));
            lec3Id = await mediator.Send(new CreateLecturerCommand(
                "GV-03", "Trần Hải Đăng", Gender.Male, null, "gv03@aset.edu.vn", null,
                facAnmId, "Giảng viên chính", "Tiến sĩ", "Điều tra số", gv3UserId));

            var yearId = await mediator.Send(new CreateAcademicYearCommand(
                "2026-2027", "Năm học 2026 - 2027", new DateOnly(2026, 8, 15), new DateOnly(2027, 7, 31), IsCurrent: true));
            semesterId = await mediator.Send(new CreateSemesterCommand(
                yearId, "2026-2027-HK1", "Học kỳ 1 (2026-2027)", 1,
                new DateOnly(2026, 9, 1), new DateOnly(2027, 1, 15), IsCurrent: true));

            subAtpmId = await mediator.Send(new CreateSubjectCommand("ATPM-301", "An toàn phần mềm", facCnttId, true, null));
            subDtsoId = await mediator.Send(new CreateSubjectCommand("DTSO-301", "Điều tra số", facAnmId, true, null));
            subTacnId = await mediator.Send(new CreateSubjectCommand("TACN-201", "Tiếng Anh chuyên ngành", facCnttId, false, null));
        }

        await using (var adminScope2 = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminScope2.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new CreateUserAccountCommand(
                "tk_cntt", "Trưởng khoa CNTT", "tkcntt@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-TK-CNTT", "K-CNTT", "Khoa CNTT", "Trưởng khoa",
                [SystemRoles.Faculty],
                [new ScopeAssignmentSpec(DataScopeType.Faculty, facCnttId, "K-CNTT", "Khoa CNTT")]));
        }

        Guid platoonB1Id;
        Guid platoonB2Id;
        Guid customEng1Id;
        Guid stu1Id;
        Guid stu2Id;
        Guid stu3B2Id;

        await using (var pqlhvSetup = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = pqlhvSetup.ServiceProvider.GetRequiredService<IMediator>();
            platoonB1Id = await mediator.Send(new CreateClassCommand("B1-D48", "Trung đội B1-D48", ClassType.Platoon, "D48", null));
            platoonB2Id = await mediator.Send(new CreateClassCommand("B2-D48", "Trung đội B2-D48", ClassType.Platoon, "D48", null));
            customEng1Id = await mediator.Send(new CreateClassCommand("ANH-N1", "Tiếng Anh Nhóm 1", ClassType.Custom, "D48", null));

            var hrB1StaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-CN-B1", "Chủ nhiệm B1", Gender.Male, null, "cnb1@aset.edu.vn", null,
                "Phòng QLHV", "Chủ nhiệm", homeroomB1UserId));
            await mediator.Send(new AssignHomeroomTeacherCommand(platoonB1Id, hrB1StaffId, "Phân công chủ nhiệm B1"));

            var hrB2StaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-CN-B2", "Chủ nhiệm B2", Gender.Male, null, "cnb2@aset.edu.vn", null,
                "Phòng QLHV", "Chủ nhiệm", homeroomB2UserId));
            await mediator.Send(new AssignHomeroomTeacherCommand(platoonB2Id, hrB2StaffId, "Phân công chủ nhiệm B2"));

            var stu1UserId = await mediator.Send(new CreateUserAccountCommand(
                "hv480001", "Bùi Quốc An", null, null, "HocVien@123",
                AccountCategory.Student, "HV480001", "B1-D48", "Trung đội B1-D48", "Học viên",
                [SystemRoles.Student],
                [new ScopeAssignmentSpec(DataScopeType.Class, platoonB1Id, "B1-D48", "Trung đội B1-D48")]));

            stu1Id = await mediator.Send(new CreateStudentCommand(
                "HV480001", "Bùi Quốc An", new DateOnly(2006, 3, 15), Gender.Male, "Hà Nội", null, null, platoonB1Id, stu1UserId));
            stu2Id = await mediator.Send(new CreateStudentCommand(
                "HV480002", "Nguyễn Hoàng Dũng", new DateOnly(2006, 5, 20), Gender.Male, "Hải Phòng", null, null, platoonB1Id, null));
            stu3B2Id = await mediator.Send(new CreateStudentCommand(
                "HV480003", "Phạm Tuấn Hùng", new DateOnly(2006, 8, 12), Gender.Male, "Nghệ An", null, null, platoonB2Id, null));

            await mediator.Send(new AddStudentToCustomClassCommand(customEng1Id, stu1Id, "Xếp nhóm ngoại ngữ 1"));
            await mediator.Send(new AddStudentToCustomClassCommand(customEng1Id, stu3B2Id, "Xếp nhóm ngoại ngữ 1"));
        }

        Guid coAtpmB1Id;
        Guid coDtsoB2Id;
        Guid coTacnCustomId;
        IReadOnlyList<Guid> atpmPlannedIds;
        Guid tacnPlannedId;

        await using (var qldtPlanScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtPlanScope.ServiceProvider.GetRequiredService<IMediator>();
            coAtpmB1Id = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-ATPM-B1", semesterId, subAtpmId, platoonB1Id, lec1Id, [lec2Id]));
            coDtsoB2Id = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-DTSO-B2", semesterId, subDtsoId, platoonB2Id, lec3Id, []));
            coTacnCustomId = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-TACN-N1", semesterId, subTacnId, customEng1Id, lec2Id, []));

            await mediator.Send(new UpsertTeachingSchedulePlanCommand(coAtpmB1Id, TargetPlannedPeriods: 40, Notes: "Kế hoạch 40 tiết ATPM"));

            // Create 2 past scheduled lessons on CO_ATPM_B1 (2026-10-05 and 2026-10-12, periods 1..4 at P.201)
            atpmPlannedIds = await mediator.Send(new CreateScheduledLessonCommand(
                coAtpmB1Id, new DateOnly(2026, 10, 5), 1, 4, lec1Id, [lec2Id], "P.201", "Bảo mật phần mềm", RepeatWeeksCount: 2));

            // Create 1 past scheduled lesson on CO_DTSO_B2 (2026-10-06, periods 1..4 at P.302)
            await mediator.Send(new CreateScheduledLessonCommand(
                coDtsoB2Id, new DateOnly(2026, 10, 6), 1, 4, lec3Id, [], "P.302", "Điều tra số Bài 1"));

            // Create 1 past scheduled lesson on CO_TACN_N1 (CUSTOM class, 2026-10-07, periods 1..3 at P.105)
            var tacnIds = await mediator.Send(new CreateScheduledLessonCommand(
                coTacnCustomId, new DateOnly(2026, 10, 7), 1, 3, lec2Id, [], "P.105", "Unit 1: Security Reading"));
            tacnPlannedId = tacnIds.Single();
        }

        // 3. RBAC & Data Scope Boundary Checks (DEC-ADR-018 / BQ-3B-01..03)
        var bgdAuth = await LoginAsync("cb_bgd", "MatKhau@123");
        var tkCnttAuth = await LoginAsync("tk_cntt", "MatKhau@123");
        var hrB1Auth = await LoginAsync("cb_cn_b1", "MatKhau@123");
        var hrB2Auth = await LoginAsync("cb_cn_b2", "MatKhau@123");
        var gv1Auth = await LoginAsync("gv_01", "MatKhau@123");
        var gv2Auth = await LoginAsync("gv_02", "MatKhau@123");
        var gv3Auth = await LoginAsync("gv_03", "MatKhau@123");
        var coiThiAuth = await LoginAsync("cb_coithi", "MatKhau@123");
        var stu1Auth = await LoginAsync("hv480001", "HocVien@123");

        // 3a. ADMIN, COI_THI, HOC_VIEN have NO access to view or create Class Journals
        foreach (var noViewAuth in new[] { adminAuth, coiThiAuth, stu1Auth })
        {
            await using var s = await CreateAuthenticatedScopeAsync(noViewAuth);
            var mediator = s.ServiceProvider.GetRequiredService<IMediator>();
            var viewAct = async () => await mediator.Send(new GetClassJournalsPagedQuery { PageIndex = 1, PageSize = 10 });
            await viewAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 3b. BGD, QLDT, PQLHV, KHOA, CHU_NHIEM cannot create Class Journals (only GIANG_VIEN has WriteConfirm)
        foreach (var noWriteAuth in new[] { bgdAuth, qldtAuth, pqlhvAuth, tkCnttAuth, hrB1Auth })
        {
            await using var s = await CreateAuthenticatedScopeAsync(noWriteAuth);
            var mediator = s.ServiceProvider.GetRequiredService<IMediator>();
            var writeAct = async () => await mediator.Send(new CreateClassJournalCommand(
                coAtpmB1Id, atpmPlannedIds[0], ActualLessonOriginType.ScheduledSlot,
                new DateOnly(2026, 10, 5), 1, 4, lec1Id, [], false, null, null, "P.201", "Bài 1"));
            await writeAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 3c. BQ-3B-01 Option A: GV3 (assigned to CO_DTSO_B2, NOT CO_ATPM_B1) cannot create a journal on CO_ATPM_B1!
        await using (var gv3Scope = await CreateAuthenticatedScopeAsync(gv3Auth))
        {
            var mediator = gv3Scope.ServiceProvider.GetRequiredService<IMediator>();
            var crossOfferingWriteAct = async () => await mediator.Send(new CreateClassJournalCommand(
                coAtpmB1Id, atpmPlannedIds[0], ActualLessonOriginType.ScheduledSlot,
                new DateOnly(2026, 10, 5), 1, 4, lec3Id, [], true, lec1Id, "Tự ý dạy thay chưa duyệt", "P.201", "Bài 1"));
            await crossOfferingWriteAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 4. Lecturer GV1 records Draft Journal (with Room discrepancy + Period variance explanation) AND an Ad-Hoc Journal (ScheduledLessonId == null)
        Guid atpmJournal1Id;
        Guid atpmAdHocJournalId;
        Guid tacnJournalId;

        int initialScheduledLessonsCount;
        await using (var countScope = _provider.CreateAsyncScope())
        {
            var aDb = countScope.ServiceProvider.GetRequiredService<AcademicDbContext>();
            initialScheduledLessonsCount = await aDb.ScheduledLessons.CountAsync();
        }

        await using (var gv1Scope = await CreateAuthenticatedScopeAsync(gv1Auth))
        {
            var mediator = gv1Scope.ServiceProvider.GetRequiredService<IMediator>();

            var ctx = await mediator.Send(new GetCourseJournalCreationContextQuery(coAtpmB1Id));
            ctx.PendingScheduledLessons.Should().HaveCount(2);
            ctx.ActiveRosterStudents.Should().HaveCount(2);

            // FR-LOG-010: Recording 5 actual periods against a 4-period scheduled lesson WITHOUT explanation must be blocked!
            var noExplanationAct = async () => await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmB1Id,
                ScheduledLessonId: atpmPlannedIds[0],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 5),
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lec1Id,
                SupportingLecturerIds: [lec2Id],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.205",
                LessonContent: "Bài 1: Bảo mật SSDLC & Thực hành",
                PeriodVarianceExplanation: null));

            await noExplanationAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "JOURNAL_PERIOD_VARIANCE_EXPLANATION_REQUIRED");

            // Create Draft Journal 1 with valid PeriodVarianceExplanation + Attendance (Stu1 Present 5t, Stu2 UnexcusedAbsent 2t / Attended 3t)
            atpmJournal1Id = await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmB1Id,
                ScheduledLessonId: atpmPlannedIds[0],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 5),
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lec1Id,
                SupportingLecturerIds: [lec2Id],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.205",
                LessonContent: "Bài 1: Bảo mật SSDLC & Thực hành Lab",
                ContentCompletionStatus: LessonContentCompletionStatus.Completed,
                LearningAndDisciplineRemarks: "Lớp học nghiêm túc",
                PeriodVarianceExplanation: "Bổ sung 1 tiết hướng dẫn thực hành cài đặt công cụ SAST",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.UnexcusedAbsence, 3, 0, 2, "Vắng không phép 2 tiết cuối")
                ],
                ConfirmImmediately: false));

            // Duplicate journal on the exact same ScheduledLesson must be blocked!
            var duplicateSlotAct = async () => await mediator.Send(new CreateClassJournalCommand(
                coAtpmB1Id, atpmPlannedIds[0], ActualLessonOriginType.ScheduledSlot,
                new DateOnly(2026, 10, 5), 1, 4, lec1Id, [], false, null, null, "P.201", "Trùng slot"));
            await duplicateSlotAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "JOURNAL_SCHEDULED_SLOT_ALREADY_RECORDED");

            // FR-TT-010: Create an Unscheduled Ad-Hoc Make-Up Journal (ScheduledLessonId == null) -> must NOT create fake ScheduledLesson!
            atpmAdHocJournalId = await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmB1Id,
                ScheduledLessonId: null,
                OriginType: ActualLessonOriginType.UnscheduledMakeUp,
                ActualDate: new DateOnly(2026, 10, 9),
                ActualStartPeriod: 7,
                ActualEndPeriod: 9,
                TaughtByLecturerId: lec1Id,
                SupportingLecturerIds: [],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: "Buổi hướng dẫn thực hành bổ trợ trước bài kiểm tra theo kế hoạch Khoa",
                ActualRoomOrLocationName: "P.205",
                LessonContent: "Phụ đạo rà soát lỗi bảo mật mã nguồn",
                ConfirmImmediately: true));
        }

        // Verify ScheduledLessons count did NOT change when recording ad-hoc ActualLesson (FR-TT-010)
        await using (var checkPlanScope = _provider.CreateAsyncScope())
        {
            var aDb = checkPlanScope.ServiceProvider.GetRequiredService<AcademicDbContext>();
            (await aDb.ScheduledLessons.CountAsync()).Should().Be(initialScheduledLessonsCount, "ad-hoc ActualLesson must NEVER generate fake ScheduledLesson rows");
        }

        // Record & confirm CUSTOM class journal (HP-TACN-N1) by GV2
        await using (var gv2CustomScope = await CreateAuthenticatedScopeAsync(gv2Auth))
        {
            var mediator = gv2CustomScope.ServiceProvider.GetRequiredService<IMediator>();
            tacnJournalId = await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coTacnCustomId,
                ScheduledLessonId: tacnPlannedId,
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 7),
                ActualStartPeriod: 1,
                ActualEndPeriod: 3,
                TaughtByLecturerId: lec2Id,
                SupportingLecturerIds: [],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.105",
                LessonContent: "Unit 1: Security Reading & Vocabulary",
                ConfirmImmediately: true));
            tacnJournalId.Should().NotBeEmpty();
        }

        // 5. Verify QLĐT & BGD Monitoring Summary detects all 4 Alert Categories (FR-LOG-006..010) + BGD Read-Only Access (BQ-3B-03)
        await using (var bgdReadScope = await CreateAuthenticatedScopeAsync(bgdAuth))
        {
            var mediator = bgdReadScope.ServiceProvider.GetRequiredService<IMediator>();
            var monitoring = await mediator.Send(new GetClassJournalMonitoringSummaryQuery(SemesterIdFilter: semesterId));

            // Past scheduled lessons still missing journals: CO_ATPM_B1 week 2 (2026-10-12) + CO_DTSO_B2 week 1 (2026-10-06) = 2
            monitoring.MissingJournalPastLessonsCount.Should().Be(2);
            // Unconfirmed journal: atpmJournal1Id (Draft) = 1
            monitoring.UnconfirmedJournalsCount.Should().Be(1);
            // Schedule discrepancy: atpmJournal1Id (5 periods vs 4, room P.205 vs P.201) = 1
            monitoring.ScheduleDiscrepancyJournalsCount.Should().Be(1);
            // Excessive period variance: atpmJournal1Id (5 > 4) = 1
            monitoring.ExcessivePeriodVarianceJournalsCount.Should().Be(1);
            // Confirmed so far: atpmAdHocJournalId (3 periods) + tacnJournalId (3 periods) = 2 journals, 6 periods
            monitoring.ConfirmedJournalsTotalCount.Should().Be(2);
            monitoring.ConfirmedPeriodsTotalCount.Should().Be(6);

            monitoring.Alerts.Select(a => a.AlertKind).Should().Contain([
                ClassJournalAlertKind.MissingJournalForPastSchedule,
                ClassJournalAlertKind.UnconfirmedJournal,
                ClassJournalAlertKind.ScheduleDiscrepancy,
                ClassJournalAlertKind.ExcessivePeriodVariance
            ]);
        }

        // 6. Lecturer Confirmation, Class Manager Verification, Live Progress Sync (BQ-3B-02 & BQ-3B-04), Post-Confirmation Immutability, Controlled Reopen & Version Snapshots!
        // 6a. Supporting Lecturer GV2 cannot confirm a session taught by GV1 (FR-LOG-004)
        await using (var gv2WrongConfirm = await CreateAuthenticatedScopeAsync(gv2Auth))
        {
            var mediator = gv2WrongConfirm.ServiceProvider.GetRequiredService<IMediator>();
            var confirmOtherAct = async () => await mediator.Send(new ConfirmClassJournalByLecturerCommand(atpmJournal1Id));
            await confirmOtherAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 6b. Teaching Lecturer GV1 confirms atpmJournal1Id -> Version 1 captured, and CourseTeachingProgress immediately reflects ConfirmedActualPeriods = 5 + 3 = 8!
        await using (var gv1ConfirmScope = await CreateAuthenticatedScopeAsync(gv1Auth))
        {
            var mediator = gv1ConfirmScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ConfirmClassJournalByLecturerCommand(atpmJournal1Id));

            var progress = await mediator.Send(new GetCourseTeachingProgressPagedQuery
            {
                PageIndex = 1,
                PageSize = 10,
                CourseOfferingIdFilter = coAtpmB1Id
            });
            var atpmProg = progress.Items.Should().ContainSingle().Subject;
            atpmProg.ConfirmedActualPeriods.Should().Be(8, "5 periods from slot 1 + 3 periods from ad-hoc make-up count immediately at LecturerConfirmed (BQ-3B-02 & BQ-3B-04)");
            atpmProg.RemainingPeriods.Should().Be(32);

            // Direct edit or delete on confirmed journal must be blocked!
            var detailAfterConfirm = await mediator.Send(new GetClassJournalDetailQuery(atpmJournal1Id));
            detailAfterConfirm.CanCurrentUserEdit.Should().BeFalse();

            var editConfirmedAct = async () => await mediator.Send(new UpdateClassJournalCommand(
                atpmJournal1Id, atpmPlannedIds[0], ActualLessonOriginType.ScheduledSlot,
                new DateOnly(2026, 10, 5), 1, 5, lec1Id, [lec2Id], false, null, null, "P.205",
                "Sửa trái phép sau xác nhận", LessonContentCompletionStatus.Completed, null, null, null,
                "Giải trình",
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.Present, 5, 0, 0)
                ]));
            await editConfirmedAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "CLASS_JOURNAL_CONFIRMED_IMMUTABLE");

            var deleteConfirmedAct = async () => await mediator.Send(new DeleteDraftClassJournalCommand(atpmJournal1Id, "Thử xóa sau xác nhận"));
            await deleteConfirmedAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "JOURNAL_DELETE_FORBIDDEN_AFTER_CONFIRMATION");

            // GV1 cannot reopen their own confirmed journal!
            var gvReopenAct = async () => await mediator.Send(new ReopenClassJournalCommand(atpmJournal1Id, "Tự mở khóa"));
            await gvReopenAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 6c. Homeroom B2 cannot verify Homeroom B1's class journal; Homeroom B1 verifies B1's class journal!
        await using (var hrB2WrongVerify = await CreateAuthenticatedScopeAsync(hrB2Auth))
        {
            var mediator = hrB2WrongVerify.ServiceProvider.GetRequiredService<IMediator>();
            var crossClassVerifyAct = async () => await mediator.Send(
                new VerifyClassJournalByClassManagerCommand(atpmJournal1Id, "Thử duyệt chéo lớp"));
            await crossClassVerifyAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        await using (var hrB1VerifyScope = await CreateAuthenticatedScopeAsync(hrB1Auth))
        {
            var mediator = hrB1VerifyScope.ServiceProvider.GetRequiredService<IMediator>();
            // Homeroom B1 sees ONLY B1-D48 journals (2 journals), NOT CUSTOM ANH-N1 journal!
            var hrList = await mediator.Send(new GetClassJournalsPagedQuery { PageIndex = 1, PageSize = 20 });
            hrList.Items.Select(x => x.CourseOfferingId).Distinct().Should().ContainSingle().Which.Should().Be(coAtpmB1Id);

            await mediator.Send(new VerifyClassJournalByClassManagerCommand(
                atpmJournal1Id,
                "Đã kiểm tra đối chiếu quân số Trung đội B1-D48"));

            // Homeroom B1 cannot reopen confirmed journals!
            var hrReopenAct = async () => await mediator.Send(new ReopenClassJournalCommand(atpmJournal1Id, "Chủ nhiệm thử mở khóa"));
            await hrReopenAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 6d. QLĐT reopens atpmJournal1Id with mandatory reason -> GV1 corrects Stu2 attendance to ExcusedAbsence & re-confirms -> Version 2 created alongside immutable Version 1!
        await using (var qldtReopenScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtReopenScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ReopenClassJournalCommand(
                atpmJournal1Id,
                "Mở lại theo đề nghị Khoa CNTT để cập nhật giấy phép Quân y cho học viên HV480002"));
        }

        await using (var gv1ReconfirmScope = await CreateAuthenticatedScopeAsync(gv1Auth))
        {
            var mediator = gv1ReconfirmScope.ServiceProvider.GetRequiredService<IMediator>();

            await mediator.Send(new UpdateClassJournalCommand(
                ElectronicClassJournalId: atpmJournal1Id,
                ScheduledLessonId: atpmPlannedIds[0],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 5),
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lec1Id,
                SupportingLecturerIds: [lec2Id],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.205",
                LessonContent: "Bài 1: Bảo mật SSDLC & Thực hành Lab (Đã cập nhật phép Quân y)",
                ContentCompletionStatus: LessonContentCompletionStatus.Completed,
                ContentAdjustmentOrIncompleteReason: null,
                LearningAndDisciplineRemarks: "Lớp học nghiêm túc, HV480002 nộp bổ sung giấy Quân y",
                GeneralNotes: null,
                PeriodVarianceExplanation: "Bổ sung 1 tiết hướng dẫn thực hành cài đặt công cụ SAST",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.ExcusedAbsence, 3, 2, 0, "Có giấy khám Quân y hợp lệ")
                ]));

            await mediator.Send(new ConfirmClassJournalByLecturerCommand(atpmJournal1Id));

            var detailV2 = await mediator.Send(new GetClassJournalDetailQuery(atpmJournal1Id));
            detailV2.Header.Status.Should().Be(ClassJournalStatus.LecturerConfirmed);
            detailV2.Header.CurrentVersionNumber.Should().Be(2);
            detailV2.Header.ExcusedAbsentCount.Should().Be(1);
            detailV2.Header.UnexcusedAbsentCount.Should().Be(0);

            // Both v1 snapshots (LecturerConfirmed + ClassManagerVerified) AND the new v2 snapshot MUST exist unmodified!
            detailV2.VersionSnapshots.Should().HaveCount(3);
            var v1LecSnap = detailV2.VersionSnapshots.Single(s => s.VersionNumber == 1 && s.SnapshotStage == ClassJournalSnapshotStage.LecturerConfirmed);
            var v2LecSnap = detailV2.VersionSnapshots.Single(s => s.VersionNumber == 2 && s.SnapshotStage == ClassJournalSnapshotStage.LecturerConfirmed);

            v1LecSnap.SnapshotPayloadJson.Should().Contain("UnexcusedAbsence");
            v2LecSnap.SnapshotPayloadJson.Should().Contain("ExcusedAbsence");
        }

        // 7. Verify Faculty Scope Isolation & In-Memory Excel (.xlsx) and PDF (%PDF-1.4) Export (FR-LOG-013)
        await using (var tkScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = tkScope.ServiceProvider.GetRequiredService<IMediator>();
            var tkJournals = await mediator.Send(new GetClassJournalsPagedQuery { PageIndex = 1, PageSize = 20 });
            tkJournals.Items.Select(x => x.CourseOfferingId).Distinct()
                .Should().BeEquivalentTo([coAtpmB1Id, coTacnCustomId]);

            var excelFile = await mediator.Send(new ExportClassJournalsReportQuery(
                Format: ClassJournalExportFormat.ExcelXlsx,
                SemesterIdFilter: semesterId));
            excelFile.FileName.Should().EndWith(".xlsx");
            excelFile.Content.Length.Should().BeGreaterThan(2000);
            // XLSX ZIP magic header "PK" (0x50, 0x4B)
            excelFile.Content[0].Should().Be(0x50);
            excelFile.Content[1].Should().Be(0x4B);

            var pdfFile = await mediator.Send(new ExportClassJournalsReportQuery(
                Format: ClassJournalExportFormat.Pdf,
                ElectronicClassJournalId: atpmJournal1Id));
            pdfFile.FileName.Should().EndWith(".pdf");
            var pdfAscii = Encoding.ASCII.GetString(pdfFile.Content);
            pdfAscii.Should().StartWith("%PDF-1.4");
            pdfAscii.TrimEnd().Should().EndWith("%%EOF");
            pdfAscii.Should().Contain("HP-ATPM-B1");
        }

        // 8. Verify Business AuditLogs recorded all Slice 3B sensitive actions
        await using (var auditVerifyScope = _provider.CreateAsyncScope())
        {
            var auditDb = auditVerifyScope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var actions = await auditDb.AuditLogs.Select(a => a.Action).ToListAsync();
            actions.Should().Contain([
                "CLASS_JOURNAL_CREATED",
                "CLASS_JOURNAL_CREATED_AND_CONFIRMED",
                "CLASS_JOURNAL_LECTURER_CONFIRMED",
                "CLASS_JOURNAL_MANAGER_VERIFIED",
                "CLASS_JOURNAL_REOPENED",
                "CLASS_JOURNAL_UPDATED_AFTER_REOPEN",
                "CLASS_JOURNAL_REPORT_EXPORTED"
            ]);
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
