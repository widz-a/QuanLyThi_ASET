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

public sealed class Slice3ATeachingScheduleIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = $"QuanLyThi_ASET_Slice3A_{Guid.NewGuid():N}";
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
    public async Task Full_TeachingSchedule_Lifecycle_4DimensionConflicts_Cancel_MakeUp_Progress_AffectedRosterHistory_And_RoleDataScopes_Should_Work_EndToEnd()
    {
        // 0. Production environment must start clean with 0 seeded TeachingSchedules / ScheduledLessons
        await using (var initScope = _provider.CreateAsyncScope())
        {
            var aDb = initScope.ServiceProvider.GetRequiredService<AcademicDbContext>();
            (await aDb.TeachingSchedules.CountAsync()).Should().Be(0);
            (await aDb.ScheduledLessons.CountAsync()).Should().Be(0);
            (await aDb.ScheduleChangeHistories.CountAsync()).Should().Be(0);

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

        // 1. Setup Accounts across roles: QLDT, PQLHV, Homeroom B1, Faculty Head CNTT, 3 Lecturers (GV1, GV2, GV3), Invigilator, Student 1
        Guid homeroomB1UserId;
        Guid gv1UserId;
        Guid gv2UserId;
        Guid gv3UserId;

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

            homeroomB1UserId = await mediator.Send(new CreateUserAccountCommand(
                "cb_cn_b1", "Chủ nhiệm B1", "cnb1@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CN-B1", "PQLHV", "Phòng QLHV", "Chủ nhiệm",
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
                AccountCategory.Staff, "GV-03", "K-ANM", "Khoa ANM", "Giảng viên",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            await mediator.Send(new CreateUserAccountCommand(
                "cb_coithi", "Cán bộ Coi thi", "coithi@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CT", "QLDT", "Coi thi", "Cán bộ",
                [SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.SessionRoom, Guid.NewGuid(), "P101", "Phòng 101")]));
        }

        // 2. Setup Faculties, Lecturers, Semester, Subjects, Classes (PLATOON B1, PLATOON B2, CUSTOM ANH-N1), Students & 3 Course Offerings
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

            var hrStaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-CN-B1", "Chủ nhiệm B1", Gender.Male, null, "cnb1@aset.edu.vn", null,
                "Phòng QLHV", "Chủ nhiệm", homeroomB1UserId));
            await mediator.Send(new AssignHomeroomTeacherCommand(platoonB1Id, hrStaffId, "Phân công chủ nhiệm B1"));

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

            // Enroll S1 (from B1) and S3 (from B2) into CUSTOM class ANH-N1
            await mediator.Send(new AddStudentToCustomClassCommand(customEng1Id, stu1Id, "Xếp nhóm ngoại ngữ 1"));
            await mediator.Send(new AddStudentToCustomClassCommand(customEng1Id, stu3B2Id, "Xếp nhóm ngoại ngữ 1"));
        }

        Guid coAtpmB1Id;
        Guid coDtsoB2Id;
        Guid coTacnCustomId;

        await using (var qldtOpenScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtOpenScope.ServiceProvider.GetRequiredService<IMediator>();
            coAtpmB1Id = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-ATPM-B1", semesterId, subAtpmId, platoonB1Id, lec1Id, [lec2Id]));
            coDtsoB2Id = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-DTSO-B2", semesterId, subDtsoId, platoonB2Id, lec3Id, []));
            coTacnCustomId = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-TACN-N1", semesterId, subTacnId, customEng1Id, lec2Id, []));
        }

        // 3. Authorization Boundaries (DEC-ADR-016 / OQ-02): Only QLDT has Academic.Schedule.Manage; ADMIN & COI_THI cannot even view schedules!
        var tkCnttAuth = await LoginAsync("tk_cntt", "MatKhau@123");
        var hrB1Auth = await LoginAsync("cb_cn_b1", "MatKhau@123");
        var gv1Auth = await LoginAsync("gv_01", "MatKhau@123");
        var gv3Auth = await LoginAsync("gv_03", "MatKhau@123");
        var stu1Auth = await LoginAsync("hv480001", "HocVien@123");
        var coiThiAuth = await LoginAsync("cb_coithi", "MatKhau@123");

        foreach (var noManageAuth in new[] { adminAuth, pqlhvAuth, tkCnttAuth, hrB1Auth, gv1Auth, stu1Auth, coiThiAuth })
        {
            await using var s = await CreateAuthenticatedScopeAsync(noManageAuth);
            var mediator = s.ServiceProvider.GetRequiredService<IMediator>();
            var createAct = async () => await mediator.Send(new CreateScheduledLessonCommand(
                coAtpmB1Id, new DateOnly(2026, 10, 5), 1, 4, lec1Id, [], "P.201", "Bài 1"));
            await createAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        foreach (var noViewAuth in new[] { adminAuth, coiThiAuth })
        {
            await using var s = await CreateAuthenticatedScopeAsync(noViewAuth);
            var mediator = s.ServiceProvider.GetRequiredService<IMediator>();
            var viewAct = async () => await mediator.Send(new GetTeachingScheduleCalendarQuery(
                ScheduleCalendarViewMode.Week, new DateOnly(2026, 10, 5)));
            await viewAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 4. QLDT sets TargetPlannedPeriods = 40, validates Lecturer assignment rules (FR-TT-003), creates 3 recurring weekly lessons, and tests all 4 Conflict Dimensions (FR-TT-005)!
        IReadOnlyList<Guid> atpmLessonIds;
        await using (var qldtScheduleScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtScheduleScope.ServiceProvider.GetRequiredService<IMediator>();

            await mediator.Send(new UpsertTeachingSchedulePlanCommand(coAtpmB1Id, TargetPlannedPeriods: 40, Notes: "Kế hoạch 40 tiết ATPM"));

            // FR-TT-003: Assigning GV3 (not in CO_ATPM_B1) without IsAuthorizedAssignmentOverride + Reason must fail!
            var unauthorizedLecAct = async () => await mediator.Send(new CreateScheduledLessonCommand(
                coAtpmB1Id, new DateOnly(2026, 10, 5), 1, 4, lec3Id, [], "P.201", "Bài 1"));
            await unauthorizedLecAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "LESSON_UNAUTHORIZED_LECTURER_OVERRIDE");

            // Schedule 3 weekly Monday lessons (2026-10-05, 2026-10-12, 2026-10-19) periods 1..4 at "P.201" with Main GV1 + Supporting GV2
            atpmLessonIds = await mediator.Send(new CreateScheduledLessonCommand(
                CourseOfferingId: coAtpmB1Id,
                FirstLessonDate: new DateOnly(2026, 10, 5),
                StartPeriod: 1,
                EndPeriod: 4,
                MainLecturerId: lec1Id,
                SupportingLecturerIds: [lec2Id],
                RoomOrLocationName: "P.201",
                PlannedContent: "Chuyên đề Bảo mật phần mềm",
                RepeatWeeksCount: 3));

            atpmLessonIds.Should().HaveCount(3);

            // 4a. ROOM CONFLICT (case & whitespace normalized: " p. 201 " vs "P.201" on overlapping periods 3..6)
            var roomConflictAct = async () => await mediator.Send(new CreateScheduledLessonCommand(
                coDtsoB2Id, new DateOnly(2026, 10, 5), 3, 6, lec3Id, [], "  p. 201 ", "Điều tra số Bài 1"));
            await roomConflictAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "SCHEDULE_CONFLICT_DETECTED" && e.Message.Contains("P.201"));

            // 4b. LECTURER CONFLICT (GV2 is Supporting Lecturer on CO_ATPM_B1 periods 1..4, cannot teach CO_DTSO_B2 at P.305 on periods 2..4!)
            var lecConflictAct = async () => await mediator.Send(new CreateScheduledLessonCommand(
                coDtsoB2Id, new DateOnly(2026, 10, 5), 2, 4, lec2Id, [], "P.305", "Dạy thay trùng tiết",
                IsAuthorizedAssignmentOverride: true, AssignmentOverrideReason: "Điều động thử trùng lịch"));
            await lecConflictAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "SCHEDULE_CONFLICT_DETECTED" && e.Message.Contains("Nguyễn Thị Thu Hà"));

            // Schedule CO_DTSO_B2 (GV3, B2-D48, P.302) cleanly on Tuesday 2026-10-06 periods 1..4
            await mediator.Send(new CreateScheduledLessonCommand(
                coDtsoB2Id, new DateOnly(2026, 10, 6), 1, 4, lec3Id, [], "P.302", "Điều tra số Bài 1"));

            // 4c. CROSS-CLASS PLATOON <-> CUSTOM STUDENT ROSTER CONFLICT!
            // CO_TACN_N1 (CUSTOM ANH-N1, GV2, P.105) has a different ClassId, different Lecturer (GV2 is free on Tuesday!), and different Room (P.105),
            // BUT shares Student 3 (HV480003) with CO_DTSO_B2 on Tuesday 2026-10-06 periods 1..4!
            var crossClassPreview = await mediator.Send(new CheckScheduledLessonConflictsQuery(
                coTacnCustomId, new DateOnly(2026, 10, 6), 2, 4, lec2Id, [], "P.105"));
            crossClassPreview.Should().ContainSingle(c =>
                c.Kind == ScheduleConflictKind.CrossClassStudentRosterConflict
                && c.Description.Contains("HV480003"));

            var crossClassSaveAct = async () => await mediator.Send(new CreateScheduledLessonCommand(
                coTacnCustomId, new DateOnly(2026, 10, 6), 2, 4, lec2Id, [], "P.105", "Tiếng Anh Unit 1"));
            await crossClassSaveAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "SCHEDULE_CONFLICT_DETECTED");

            // Schedule CO_TACN_N1 cleanly on Wednesday 2026-10-07 periods 1..3 at P.105
            await mediator.Send(new CreateScheduledLessonCommand(
                coTacnCustomId, new DateOnly(2026, 10, 7), 1, 3, lec2Id, [], "P.105", "Tiếng Anh Unit 1"));

            // 5. Substitute / Room Change, Cancellation freeing slot, Make-Up linkage, Publish, Progress & Affected Roster History (FR-TT-004..008)
            // 5a. Update week-1 lesson (2026-10-05) of CO_ATPM_B1: change room to P.205 and assign GV3 as authorized Substitute!
            await mediator.Send(new UpdateScheduledLessonCommand(
                ScheduledLessonId: atpmLessonIds[0],
                NewLessonDate: new DateOnly(2026, 10, 5),
                NewStartPeriod: 1,
                NewEndPeriod: 4,
                LessonKind: ScheduledLessonKind.Substitute,
                NewMainLecturerId: lec3Id,
                NewSupportingLecturerIds: [lec2Id],
                NewRoomOrLocationName: "P.205",
                NewPlannedContent: "Chuyên đề Bảo mật phần mềm (GV3 dạy thay)",
                IsAuthorizedAssignmentOverride: true,
                AssignmentOverrideReason: "GV1 đi công tác đột xuất theo quyết định Học viện",
                ChangeReason: "Đổi sang phòng P.205 và phân công TS. Trần Hải Đăng dạy thay buổi 1"));

            // 5b. Cancel week-2 lesson (2026-10-12) -> verify P.201 on 2026-10-12 periods 1..4 is immediately freed for CO_DTSO_B2!
            await mediator.Send(new CancelScheduledLessonCommand(
                atpmLessonIds[1],
                "Nghỉ học tập trung huấn luyện điều lệnh Học viện"));

            var reuseFreedRoomIds = await mediator.Send(new CreateScheduledLessonCommand(
                coDtsoB2Id, new DateOnly(2026, 10, 12), 1, 4, lec3Id, [], "P.201", "Điều tra số dùng phòng P.201 sau khi B1 báo nghỉ"));
            reuseFreedRoomIds.Should().HaveCount(1);

            // 5c. Schedule Make-Up lesson for cancelled week-2 lesson onto Friday 2026-10-16 periods 1..4, AND reschedule active week-3 lesson (2026-10-19) onto Friday 2026-10-23!
            var makeUpForWeek2Id = await mediator.Send(new CreateMakeUpScheduledLessonCommand(
                CourseOfferingId: coAtpmB1Id,
                ReferenceOriginalLessonId: atpmLessonIds[1],
                CancelOrRescheduleOriginalIfActive: false,
                MakeUpDate: new DateOnly(2026, 10, 16),
                StartPeriod: 1,
                EndPeriod: 4,
                MainLecturerId: lec1Id,
                SupportingLecturerIds: [lec2Id],
                RoomOrLocationName: "P.201",
                PlannedContent: "Học bù tuần 2",
                IsAuthorizedAssignmentOverride: false,
                AssignmentOverrideReason: null,
                Reason: "Xếp lịch học bù cho buổi nghỉ huấn luyện điều lệnh ngày 12/10"));

            var makeUpForWeek3Id = await mediator.Send(new CreateMakeUpScheduledLessonCommand(
                CourseOfferingId: coAtpmB1Id,
                ReferenceOriginalLessonId: atpmLessonIds[2],
                CancelOrRescheduleOriginalIfActive: true,
                MakeUpDate: new DateOnly(2026, 10, 23),
                StartPeriod: 1,
                EndPeriod: 4,
                MainLecturerId: lec1Id,
                SupportingLecturerIds: [lec2Id],
                RoomOrLocationName: "P.203",
                PlannedContent: "Dời lịch tuần 3 sang Thứ Sáu",
                IsAuthorizedAssignmentOverride: false,
                AssignmentOverrideReason: null,
                Reason: "Dời buổi ngày 19/10 sang 23/10 do hội thảo Khoa"));

            makeUpForWeek2Id.Should().NotBeEmpty();
            makeUpForWeek3Id.Should().NotBeEmpty();

            // 5d. Publish CO_ATPM_B1 Teaching Schedule
            await mediator.Send(new PublishTeachingScheduleCommand(coAtpmB1Id, "Công bố thời khóa biểu chính thức học phần ATPM"));

            // Verify Progress Metrics (Target = 40; Active slots = week1 [4] + makeUpWeek2 [4] + makeUpWeek3 [4] = 12 periods; Inactive = week2 Cancelled + week3 RescheduledOut = 2)
            var progressPage = await mediator.Send(new GetCourseTeachingProgressPagedQuery
            {
                PageIndex = 1,
                PageSize = 10,
                CourseOfferingIdFilter = coAtpmB1Id
            });
            var atpmProgress = progressPage.Items.Should().ContainSingle().Subject;
            atpmProgress.ScheduleStatus.Should().Be(TeachingScheduleStatus.Published);
            atpmProgress.TargetPlannedPeriods.Should().Be(40);
            atpmProgress.ScheduledPlannedPeriods.Should().Be(12);
            atpmProgress.EffectivePlannedPeriods.Should().Be(40);
            atpmProgress.RemainingPeriods.Should().Be(40);
            atpmProgress.UnscheduledPeriods.Should().Be(28);
            atpmProgress.ActiveLessonsCount.Should().Be(3);
            atpmProgress.CancelledLessonsCount.Should().Be(2);
            atpmProgress.MakeUpLessonsCount.Should().Be(2);

            // Verify Immutable ScheduleChangeHistories captured Before/After JSON + Affected Class & Active Students Snapshot (FR-TT-008)
            var histories = await mediator.Send(new GetScheduleChangeHistoriesQuery(coAtpmB1Id));
            histories.Select(h => h.ChangeType).Should().Contain([
                ScheduleChangeType.ScheduleCreated,
                ScheduleChangeType.LessonCreated,
                ScheduleChangeType.SubstituteScheduled,
                ScheduleChangeType.LessonCancelled,
                ScheduleChangeType.MakeUpScheduled,
                ScheduleChangeType.SchedulePublished
            ]);

            var subHistory = histories.First(h => h.ChangeType == ScheduleChangeType.SubstituteScheduled);
            subHistory.BeforeSnapshotJson.Should().Contain("P.201");
            subHistory.AfterSnapshotJson.Should().Contain("P.205");
            subHistory.AffectedClassCode.Should().Be("B1-D48");
            subHistory.AffectedStudentCount.Should().Be(2);
            subHistory.AffectedStudents.Select(s => s.StudentId).Should().BeEquivalentTo([stu1Id, stu2Id]);

            // Verify Week / Month / Semester calendar views
            var weekCal = await mediator.Send(new GetTeachingScheduleCalendarQuery(
                ScheduleCalendarViewMode.Week, new DateOnly(2026, 10, 7)));
            weekCal.RangeStartDate.Should().Be(new DateOnly(2026, 10, 5));
            weekCal.RangeEndDate.Should().Be(new DateOnly(2026, 10, 11));
            weekCal.TotalActiveLessons.Should().Be(3);

            var monthCal = await mediator.Send(new GetTeachingScheduleCalendarQuery(
                ScheduleCalendarViewMode.Month, new DateOnly(2026, 10, 15), IncludeCancelled: false));
            monthCal.RangeStartDate.Should().Be(new DateOnly(2026, 10, 1));
            monthCal.RangeEndDate.Should().Be(new DateOnly(2026, 10, 31));
            monthCal.Lessons.All(l => l.Status == ScheduledLessonStatus.Scheduled).Should().BeTrue();
        }

        // 6. Verify Data Scope Isolation across GIANG_VIEN, KHOA, CHU_NHIEM, and HOC_VIEN
        // 6a. GV3 (assigned to CO_DTSO_B2 + 1 Substitute lesson on CO_ATPM_B1; NOT assigned to CO_TACN_N1!)
        await using (var gv3Scope = await CreateAuthenticatedScopeAsync(gv3Auth))
        {
            var mediator = gv3Scope.ServiceProvider.GetRequiredService<IMediator>();
            var semCal = await mediator.Send(new GetTeachingScheduleCalendarQuery(
                ScheduleCalendarViewMode.Semester, new DateOnly(2026, 10, 10)));

            semCal.Lessons.Select(l => l.CourseOfferingId).Distinct()
                .Should().BeEquivalentTo([coDtsoB2Id, coAtpmB1Id]);
            semCal.Lessons.Select(l => l.CourseOfferingId).Should().NotContain(coTacnCustomId);

            var peekCustomHistoryAct = async () => await mediator.Send(new GetScheduleChangeHistoriesQuery(coTacnCustomId));
            await peekCustomHistoryAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 6b. KHOA CNTT sees CNTT schedules (ATPM & TACN), NOT ANM schedule (DTSO)
        await using (var tkScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = tkScope.ServiceProvider.GetRequiredService<IMediator>();
            var tkCal = await mediator.Send(new GetTeachingScheduleCalendarQuery(
                ScheduleCalendarViewMode.Semester, new DateOnly(2026, 10, 10)));
            tkCal.Lessons.Select(l => l.CourseOfferingId).Distinct()
                .Should().BeEquivalentTo([coAtpmB1Id, coTacnCustomId]);
        }

        // 6c. CHU_NHIEM B1-D48 sees ONLY B1-D48 schedule (CO_ATPM_B1)
        await using (var hrScope = await CreateAuthenticatedScopeAsync(hrB1Auth))
        {
            var mediator = hrScope.ServiceProvider.GetRequiredService<IMediator>();
            var hrCal = await mediator.Send(new GetTeachingScheduleCalendarQuery(
                ScheduleCalendarViewMode.Semester, new DateOnly(2026, 10, 10)));
            hrCal.Lessons.Select(l => l.CourseOfferingId).Distinct()
                .Should().ContainSingle().Which.Should().Be(coAtpmB1Id);
        }

        // 6d. HOC_VIEN S1 (enrolled in CO_ATPM_B1 [PLATOON] and CO_TACN_N1 [CUSTOM]) sees both, NOT CO_DTSO_B2, and peer identities in change history are redacted!
        await using (var stuScope = await CreateAuthenticatedScopeAsync(stu1Auth))
        {
            var mediator = stuScope.ServiceProvider.GetRequiredService<IMediator>();
            var stuCal = await mediator.Send(new GetTeachingScheduleCalendarQuery(
                ScheduleCalendarViewMode.Semester, new DateOnly(2026, 10, 10)));
            stuCal.Lessons.Select(l => l.CourseOfferingId).Distinct()
                .Should().BeEquivalentTo([coAtpmB1Id, coTacnCustomId]);

            var stuHistories = await mediator.Send(new GetScheduleChangeHistoriesQuery(coAtpmB1Id));
            var subItem = stuHistories.First(h => h.ChangeType == ScheduleChangeType.SubstituteScheduled);
            subItem.AffectedStudentCount.Should().Be(2);
            subItem.AffectedStudents.Select(s => s.StudentId).Should().ContainSingle().Which.Should().Be(stu1Id);
        }

        // Verify AuditLogs recorded Slice 3A operations
        await using (var auditScope = _provider.CreateAsyncScope())
        {
            var auditDb = auditScope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var actions = await auditDb.AuditLogs.Select(a => a.Action).ToListAsync();
            actions.Should().Contain([
                "TEACHING_SCHEDULE_CREATED",
                "SCHEDULED_LESSONS_CREATED",
                "SCHEDULED_LESSON_UPDATED",
                "SCHEDULED_LESSON_CANCELLED",
                "MAKEUP_LESSON_SCHEDULED",
                "TEACHING_SCHEDULE_PUBLISHED"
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
