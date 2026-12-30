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
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.IntegrationTests;

public sealed class Slice3CAttendanceSummaryIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = $"QuanLyThi_ASET_Slice3C_{Guid.NewGuid():N}";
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
    public async Task Full_Slice3C_AttendanceSummary_JournalSync_20PercentBoundary_MissingPlannedPeriods_ControlledReopen_ConfigurablePolicy_Statistics_Exports_And_RoleDataScopes_Should_Work_EndToEnd()
    {
        // 0. Production starts clean with 0 StudentCourseAttendanceSummaries
        await using (var initScope = _provider.CreateAsyncScope())
        {
            var aDb = initScope.ServiceProvider.GetRequiredService<AcademicDbContext>();
            (await aDb.StudentCourseAttendanceSummaries.CountAsync()).Should().Be(0);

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

        // 1. Setup Accounts across all 9 Roles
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
                AccountCategory.Staff, "GV-02", "K-CNTT", "Khoa CNTT", "Giảng viên",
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

        // 2. Setup Faculties, Lecturers, Semester, Subjects, PLATOON & CUSTOM Classes, Students, and 3 CourseOfferings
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
                "HP-ATPM-B1", semesterId, subAtpmId, platoonB1Id, lec1Id, []));

            // Intentionally leave coDtsoB2Id WITHOUT any TeachingSchedule or ScheduledLessons at first to verify MissingPlannedPeriods safety!
            coDtsoB2Id = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-DTSO-B2", semesterId, subDtsoId, platoonB2Id, lec3Id, []));

            coTacnCustomId = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-TACN-N1", semesterId, subTacnId, customEng1Id, lec2Id, []));

            // Set TargetPlannedPeriods = 45 for HP-ATPM-B1 (exact 20% = 9 periods)
            await mediator.Send(new UpsertTeachingSchedulePlanCommand(coAtpmB1Id, TargetPlannedPeriods: 45, Notes: "Định mức 45 tiết ATPM"));
            atpmPlannedIds = await mediator.Send(new CreateScheduledLessonCommand(
                coAtpmB1Id, new DateOnly(2026, 10, 5), 1, 5, lec1Id, [], "P.201", "Chuyên đề ATPM", RepeatWeeksCount: 4));

            // Set TargetPlannedPeriods = 30 for HP-TACN-N1 (exact 20% = 6 periods)
            await mediator.Send(new UpsertTeachingSchedulePlanCommand(coTacnCustomId, TargetPlannedPeriods: 30, Notes: "Định mức 30 tiết TACN"));
            var tacnSlots = await mediator.Send(new CreateScheduledLessonCommand(
                coTacnCustomId, new DateOnly(2026, 10, 7), 1, 4, lec2Id, [], "P.105", "Unit 1"));
            tacnPlannedId = tacnSlots.Single();
        }

        // 3. Verify MissingPlannedPeriods safety (coDtsoB2Id has 0 planned periods -> UndeterminedMissingPlannedPeriods, NEVER Eligible!)
        await using (var qldtCheckMissing = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtCheckMissing.ServiceProvider.GetRequiredService<IMediator>();
            var dtsoPage = await mediator.Send(new GetStudentAttendanceSummariesPagedQuery
            {
                PageIndex = 1,
                PageSize = 10,
                CourseOfferingIdFilter = coDtsoB2Id
            });

            var stu3Summary = dtsoPage.Items.Should().ContainSingle().Subject;
            stu3Summary.TotalPlannedPeriods.Should().Be(0);
            stu3Summary.AttendanceRate.Should().BeNull();
            stu3Summary.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods);
            stu3Summary.WarningLevel.Should().Be(AttendanceWarningLevel.MissingPlannedPeriods);

            var missingAlerts = await mediator.Send(new GetAbnormalAttendanceAlertsQuery(
                CourseOfferingIdFilter: coDtsoB2Id,
                AlertKindFilter: AttendanceAlertKind.MissingPlannedPeriodsForOffering));
            missingAlerts.Should().ContainSingle();

            // Now QLĐT configures TargetPlannedPeriods = 30 on coDtsoB2Id -> Summary automatically reconciles to Eligible (0/30 = 0%)!
            await mediator.Send(new UpsertTeachingSchedulePlanCommand(coDtsoB2Id, TargetPlannedPeriods: 30, Notes: "Bổ sung định mức 30 tiết ĐTS"));

            var dtsoAfterPlan = await mediator.Send(new GetStudentAttendanceSummariesPagedQuery
            {
                PageIndex = 1,
                PageSize = 10,
                CourseOfferingIdFilter = coDtsoB2Id
            });
            var stu3Reconciled = dtsoAfterPlan.Items.Should().ContainSingle().Subject;
            stu3Reconciled.TotalPlannedPeriods.Should().Be(30);
            stu3Reconciled.AttendanceRate.Should().Be(0m);
            stu3Reconciled.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.Eligible);
        }

        // 4. Record Draft vs Confirmed Class Journals on HP-ATPM-B1 (45 planned periods) & HP-TACN-N1 (30 planned periods)
        var gv1Auth = await LoginAsync("gv_01", "MatKhau@123");
        var gv2Auth = await LoginAsync("gv_02", "MatKhau@123");

        Guid atpmSession1Id;
        Guid atpmSession2Id;
        Guid atpmSession3Id;
        Guid atpmDraftSession4Id;

        await using (var gv1Scope = await CreateAuthenticatedScopeAsync(gv1Auth))
        {
            var mediator = gv1Scope.ServiceProvider.GetRequiredService<IMediator>();

            // 4a. Create a Draft journal first (stu2 absent 5 periods) -> must NOT count toward official TotalAbsentPeriods until confirmed!
            atpmDraftSession4Id = await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmB1Id,
                ScheduledLessonId: atpmPlannedIds[3],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 26),
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lec1Id,
                SupportingLecturerIds: [],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.201",
                LessonContent: "Bài 4 (Nháp chưa xác nhận)",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.UnexcusedAbsence, 0, 0, 5, "Bản nháp")
                ],
                ConfirmImmediately: false));

            var detailDraftOnly = await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coAtpmB1Id, stu2Id));
            detailDraftOnly.Summary.TotalAbsentPeriods.Should().Be(0, "unconfirmed Draft journals must never inflate official attendance totals");
            detailDraftOnly.Summary.ConfirmedSessionsCount.Should().Be(0);
            detailDraftOnly.Summary.UnconfirmedSessionsCount.Should().Be(1);
            detailDraftOnly.SessionHistory.Should().ContainSingle(h => !h.IsCountedInOfficialSummary);

            // 4b. Confirm Session 1 (5 periods: stu1 unexcused 4, stu2 excused 5) + Session 2 (5 periods: stu1 unexcused 5, stu2 unexcused 4)
            // -> Both stu1 (9/45 = 20.00%) and stu2 (9/45 = 20.00%) hit the EXACT 20% boundary and remain ELIGIBLE!
            atpmSession1Id = await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmB1Id,
                ScheduledLessonId: atpmPlannedIds[0],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 5),
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lec1Id,
                SupportingLecturerIds: [],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.201",
                LessonContent: "Bài 1: Tổng quan bảo mật phần mềm",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.UnexcusedAbsence, 1, 0, 4, "Đến muộn 4 tiết"),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.ExcusedAbsence, 0, 5, 0, "Khám Quân y có phép")
                ],
                ConfirmImmediately: true));

            atpmSession2Id = await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmB1Id,
                ScheduledLessonId: atpmPlannedIds[1],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 12),
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lec1Id,
                SupportingLecturerIds: [],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.201",
                LessonContent: "Bài 2: Phân tích bề mặt tấn công",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.UnexcusedAbsence, 0, 0, 5, "Nghỉ không phép"),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.UnexcusedAbsence, 1, 0, 4, "Vắng không phép 4 tiết")
                ],
                ConfirmImmediately: true));

            var stu1Boundary = await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coAtpmB1Id, stu1Id));
            stu1Boundary.Summary.TotalPlannedPeriods.Should().Be(45);
            stu1Boundary.Summary.TotalAbsentPeriods.Should().Be(9);
            stu1Boundary.Summary.AttendanceRate.Should().Be(0.2000m);
            stu1Boundary.Summary.AttendanceRatePercentage.Should().Be(20.00m);
            stu1Boundary.Summary.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.Eligible, "exact 20% boundary remains Eligible");
            stu1Boundary.Summary.WarningLevel.Should().Be(AttendanceWarningLevel.ApproachingThreshold);
            stu1Boundary.Summary.RemainingAllowedAbsentPeriods.Should().Be(0);

            // 4c. Confirm Session 3 (5 periods: stu1 Present 5, stu2 Unexcused 1 -> stu2 reaches 10/45 = 22.22% > 20% -> INELIGIBLE!)
            atpmSession3Id = await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmB1Id,
                ScheduledLessonId: atpmPlannedIds[2],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 19),
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lec1Id,
                SupportingLecturerIds: [],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.201",
                LessonContent: "Bài 3: Kiểm thử bảo mật SAST/DAST",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.UnexcusedAbsence, 4, 0, 1, "Về sớm 1 tiết không phép")
                ],
                ConfirmImmediately: true));

            var stu2Exceeded = await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coAtpmB1Id, stu2Id));
            stu2Exceeded.Summary.TotalAbsentPeriods.Should().Be(10);
            stu2Exceeded.Summary.ExcusedAbsentPeriods.Should().Be(5);
            stu2Exceeded.Summary.UnexcusedAbsentPeriods.Should().Be(5);
            stu2Exceeded.Summary.AttendanceRate.Should().Be(0.2222m);
            stu2Exceeded.Summary.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.Ineligible);
            stu2Exceeded.Summary.ExceedsAbsenceLimit.Should().BeTrue();
        }

        // 4d. Cross-CourseOffering Isolation Check: stu1 has 3 absent periods in HP-TACN-N1 (3/30 = 10%);
        // HP-ATPM-B1 must remain 9/45 (20.00%, Eligible), NOT 12/45!
        await using (var gv2Scope = await CreateAuthenticatedScopeAsync(gv2Auth))
        {
            var mediator = gv2Scope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coTacnCustomId,
                ScheduledLessonId: tacnPlannedId,
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 7),
                ActualStartPeriod: 1,
                ActualEndPeriod: 4,
                TaughtByLecturerId: lec2Id,
                SupportingLecturerIds: [],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.105",
                LessonContent: "Unit 1: Cybersecurity Reading",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.ExcusedAbsence, 1, 3, 0, "Đi thi Olympic Tin học"),
                    new StudentAttendanceInputDto(stu3B2Id, LessonAttendanceStatus.Present, 4, 0, 0)
                ],
                ConfirmImmediately: true));
        }

        // 5. Verify KPIs, Abnormal Alerts, Statistics (ByOffering / ByClass / ByFaculty), and Exports as QLĐT
        await using (var qldtMonitorScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtMonitorScope.ServiceProvider.GetRequiredService<IMediator>();

            var stu1AtpmStill20 = await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coAtpmB1Id, stu1Id));
            stu1AtpmStill20.Summary.TotalAbsentPeriods.Should().Be(9, "attendance from HP-TACN-N1 must never contaminate HP-ATPM-B1");
            stu1AtpmStill20.Summary.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.Eligible);

            var stu1Tacn = await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coTacnCustomId, stu1Id));
            stu1Tacn.Summary.TotalPlannedPeriods.Should().Be(30);
            stu1Tacn.Summary.TotalAbsentPeriods.Should().Be(3);
            stu1Tacn.Summary.AttendanceRate.Should().Be(0.1000m);
            stu1Tacn.Summary.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.Eligible);

            var kpis = await mediator.Send(new GetAttendanceOverviewQuery(SemesterIdFilter: semesterId));
            kpis.TotalStudentCourseRecords.Should().Be(5); // 2 in ATPM + 1 in DTSO + 2 in TACN
            kpis.ExceededIneligibleCount.Should().Be(1);   // stu2 in ATPM (10/45)
            kpis.ApproachingThresholdCount.Should().Be(1); // stu1 in ATPM (9/45 = 20%)
            kpis.EligibleRecordsCount.Should().Be(4);

            var alerts = await mediator.Send(new GetAbnormalAttendanceAlertsQuery(SemesterIdFilter: semesterId));
            alerts.Select(a => a.AlertKind).Should().Contain([
                AttendanceAlertKind.ExceededLimitIneligible,
                AttendanceAlertKind.ApproachingLimitWarning,
                AttendanceAlertKind.UnexcusedAbsenceDetected
            ]);

            var classStats = await mediator.Send(new GetAttendanceStatisticsQuery(
                GroupBy: AttendanceStatisticsGroupBy.ByClassOrPlatoon,
                SemesterIdFilter: semesterId));
            classStats.Should().HaveCount(3); // B1-D48 (PLATOON), B2-D48 (PLATOON), ANH-N1 (CUSTOM)
            classStats.Single(c => c.GroupCode == "B1-D48").ExceededIneligibleCount.Should().Be(1);

            var facultyStats = await mediator.Send(new GetAttendanceStatisticsQuery(
                GroupBy: AttendanceStatisticsGroupBy.ByFaculty,
                SemesterIdFilter: semesterId));
            facultyStats.Should().HaveCount(2); // K-CNTT and K-ANM

            var excel = await mediator.Send(new ExportAttendanceReportQuery(
                Format: AttendanceReportExportFormat.ExcelXlsx,
                SemesterIdFilter: semesterId));
            excel.FileName.Should().EndWith(".xlsx");
            excel.Content[0].Should().Be(0x50);
            excel.Content[1].Should().Be(0x4B);

            var pdf = await mediator.Send(new ExportAttendanceReportQuery(
                Format: AttendanceReportExportFormat.Pdf,
                SemesterIdFilter: semesterId));
            var pdfText = Encoding.ASCII.GetString(pdf.Content);
            pdfText.Should().StartWith("%PDF-1.4");
            pdfText.TrimEnd().Should().EndWith("%%EOF");
            pdfText.Should().Contain("HV480002");
        }

        // 6. Controlled Reopen of Session 3 -> Fix stu2 attendance to Present -> Re-confirm (v2) -> Summary updates back to 9/45 (20% = Eligible)!
        await using (var qldtReopen = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtReopen.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ReopenClassJournalCommand(
                atpmSession3Id,
                "Đính chính: HV480002 được cử đi trực ban đơn vị tiết 5 có xác nhận đại đội"));
        }

        await using (var gv1FixScope = await CreateAuthenticatedScopeAsync(gv1Auth))
        {
            var mediator = gv1FixScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new UpdateClassJournalCommand(
                ElectronicClassJournalId: atpmSession3Id,
                ScheduledLessonId: atpmPlannedIds[2],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 19),
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lec1Id,
                SupportingLecturerIds: [],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.201",
                LessonContent: "Bài 3: Kiểm thử bảo mật SAST/DAST",
                ContentCompletionStatus: LessonContentCompletionStatus.Completed,
                ContentAdjustmentOrIncompleteReason: null,
                LearningAndDisciplineRemarks: null,
                GeneralNotes: null,
                PeriodVarianceExplanation: null,
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.Present, 5, 0, 0)
                ]));

            await mediator.Send(new ConfirmClassJournalByLecturerCommand(atpmSession3Id));

            var stu2AfterReconfirm = await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coAtpmB1Id, stu2Id));
            stu2AfterReconfirm.Summary.TotalAbsentPeriods.Should().Be(9);
            stu2AfterReconfirm.Summary.AttendanceRate.Should().Be(0.2000m);
            stu2AfterReconfirm.Summary.EligibilityResult.Should().Be(AttendanceEligibilityOutcome.Eligible);
            stu2AfterReconfirm.Summary.ExceedsAbsenceLimit.Should().BeFalse();
        }

        // 7. Configurable Excused vs Unexcused Policy Check (DEC-ADR-017):
        // Toggle includeExcusedAbsences = false -> stu2 has 5 excused + 4 unexcused -> EvaluatedAbsentPeriods becomes 4/45 (8.89%), TotalAbsentPeriods remains 9!
        await using (var configToggleScope = _provider.CreateAsyncScope())
        {
            var auditDb = configToggleScope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var ruleRow = await auditDb.BusinessConfigurations
                .FirstAsync(c => c.Key == AttendanceEligibilityEvaluator.BusinessConfigurationKey);
            ruleRow.UpdateValue("""{"maxAllowedAbsenceRate":0.20,"includeExcusedAbsences":false}""", DateTimeOffset.UtcNow, "sysadmin");
            await auditDb.SaveChangesAsync();
        }

        await using (var qldtVerifyConfigScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtVerifyConfigScope.ServiceProvider.GetRequiredService<IMediator>();
            var stu2UnexcusedOnly = await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coAtpmB1Id, stu2Id));
            stu2UnexcusedOnly.Summary.IncludeExcusedAbsencesInRate.Should().BeFalse();
            stu2UnexcusedOnly.Summary.TotalAbsentPeriods.Should().Be(9);
            stu2UnexcusedOnly.Summary.EvaluatedAbsentPeriods.Should().Be(4);
            stu2UnexcusedOnly.Summary.AttendanceRate.Should().Be(0.0889m);
            stu2UnexcusedOnly.Summary.WarningLevel.Should().Be(AttendanceWarningLevel.Normal);
        }

        // 8. RBAC & Data Scope Enforcement Across Roles (ADMIN, COI_THI, HOC_VIEN, CHU_NHIEM, KHOA, GIANG_VIEN, BGD)
        var bgdAuth = await LoginAsync("cb_bgd", "MatKhau@123");
        var tkCnttAuth = await LoginAsync("tk_cntt", "MatKhau@123");
        var hrB1Auth = await LoginAsync("cb_cn_b1", "MatKhau@123");
        var coiThiAuth = await LoginAsync("cb_coithi", "MatKhau@123");
        var stu1Auth = await LoginAsync("hv480001", "HocVien@123");

        // 8a. ADMIN and COI_THI are blocked from Attendance queries
        foreach (var forbiddenAuth in new[] { adminAuth, coiThiAuth })
        {
            await using var s = await CreateAuthenticatedScopeAsync(forbiddenAuth);
            var mediator = s.ServiceProvider.GetRequiredService<IMediator>();
            var act = async () => await mediator.Send(new GetStudentAttendanceSummariesPagedQuery { PageIndex = 1, PageSize = 10 });
            await act.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 8b. HOC_VIEN (stu1) ONLY sees their own records (IsStudentSelfView == true) and CANNOT view classmate stu2's attendance!
        await using (var stuScope = await CreateAuthenticatedScopeAsync(stu1Auth))
        {
            var mediator = stuScope.ServiceProvider.GetRequiredService<IMediator>();

            var stuOverview = await mediator.Send(new GetAttendanceOverviewQuery(SemesterIdFilter: semesterId));
            stuOverview.IsStudentSelfView.Should().BeTrue();
            stuOverview.TotalStudentCourseRecords.Should().Be(2, "stu1 is enrolled in HP-ATPM-B1 and HP-TACN-N1");

            var stuList = await mediator.Send(new GetStudentAttendanceSummariesPagedQuery { PageIndex = 1, PageSize = 20 });
            stuList.Items.Should().HaveCount(2);
            stuList.Items.Should().OnlyContain(x => x.StudentId == stu1Id);

            var ownDetail = await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coAtpmB1Id, stu1Id));
            ownDetail.Summary.StudentId.Should().Be(stu1Id);

            var classmatePeekAct = async () => await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coAtpmB1Id, stu2Id));
            await classmatePeekAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 8c. CHU_NHIEM B1 sees B1-D48 (coAtpmB1Id) and is blocked from B2-D48 (coDtsoB2Id)
        await using (var hrB1Scope = await CreateAuthenticatedScopeAsync(hrB1Auth))
        {
            var mediator = hrB1Scope.ServiceProvider.GetRequiredService<IMediator>();
            var hrList = await mediator.Send(new GetStudentAttendanceSummariesPagedQuery { PageIndex = 1, PageSize = 20 });
            hrList.Items.Select(x => x.CourseOfferingId).Distinct().Should().Equal(coAtpmB1Id);

            var otherClassAct = async () => await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coDtsoB2Id, stu3B2Id));
            await otherClassAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 8d. KHOA CNTT sees CNTT offerings (coAtpmB1Id & coTacnCustomId) and is blocked from ANM (coDtsoB2Id)
        await using (var tkScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = tkScope.ServiceProvider.GetRequiredService<IMediator>();
            var tkList = await mediator.Send(new GetStudentAttendanceSummariesPagedQuery { PageIndex = 1, PageSize = 20 });
            tkList.Items.Select(x => x.CourseOfferingId).Distinct()
                .Should().BeEquivalentTo([coAtpmB1Id, coTacnCustomId]);

            var otherFacultyAct = async () => await mediator.Send(new GetStudentCourseAttendanceDetailQuery(coDtsoB2Id, stu3B2Id));
            await otherFacultyAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 8e. BGD has institution-wide read access
        await using (var bgdScope = await CreateAuthenticatedScopeAsync(bgdAuth))
        {
            var mediator = bgdScope.ServiceProvider.GetRequiredService<IMediator>();
            var bgdOverview = await mediator.Send(new GetAttendanceOverviewQuery(SemesterIdFilter: semesterId));
            bgdOverview.TotalStudentCourseRecords.Should().Be(5);
        }

        // 9. Verify AuditLog recorded ATTENDANCE_REPORT_EXPORTED
        await using (var auditScope = _provider.CreateAsyncScope())
        {
            var auditDb = auditScope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var actions = await auditDb.AuditLogs.Select(a => a.Action).ToListAsync();
            actions.Should().Contain("ATTENDANCE_REPORT_EXPORTED");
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
