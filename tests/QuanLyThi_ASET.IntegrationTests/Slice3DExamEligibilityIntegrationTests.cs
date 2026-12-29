using System.Collections.Concurrent;
using System.Text;
using FluentAssertions;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using QuanLyThi_ASET.Application;
using QuanLyThi_ASET.Application.Abstractions;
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
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.IntegrationTests;

public sealed class Slice3DExamEligibilityIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = $"QuanLyThi_ASET_Slice3D_{Guid.NewGuid():N}";
    private string _testConnectionString = string.Empty;
    private ServiceProvider _provider = null!;
    private readonly ControllableTestComponentGradeReadProvider _gradeProvider = new();

    private sealed class ControllableTestComponentGradeReadProvider : IComponentGradeReadProvider
    {
        private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, StudentComponentGradeSnapshotDto>> _store = new();

        public void SetStudentBp(Guid courseOfferingId, Guid studentId, decimal? roundedBp, bool isFacultyConfirmed)
        {
            var map = _store.GetOrAdd(courseOfferingId, _ => new ConcurrentDictionary<Guid, StudentComponentGradeSnapshotDto>());
            map[studentId] = new StudentComponentGradeSnapshotDto(
                StudentId: studentId,
                RoundedBp: roundedBp,
                IsFacultyConfirmed: isFacultyConfirmed,
                IsDevelopmentDemoSample: false);
        }

        public Task<IReadOnlyDictionary<Guid, StudentComponentGradeSnapshotDto>> GetComponentGradesForCourseOfferingAsync(
            Guid courseOfferingId,
            CancellationToken cancellationToken = default)
        {
            if (_store.TryGetValue(courseOfferingId, out var map))
            {
                return Task.FromResult<IReadOnlyDictionary<Guid, StudentComponentGradeSnapshotDto>>(
                    new Dictionary<Guid, StudentComponentGradeSnapshotDto>(map));
            }

            return Task.FromResult<IReadOnlyDictionary<Guid, StudentComponentGradeSnapshotDto>>(
                new Dictionary<Guid, StudentComponentGradeSnapshotDto>());
        }
    }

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
        services.Replace(ServiceDescriptor.Scoped<IComponentGradeReadProvider>(_ => _gradeProvider));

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
    public async Task Full_Slice3D_ExamEligibility_NeedsDataBlocking_HomeroomAuthority_ImmutableApprovalSnapshot_PostApprovalSourceChanges_ReevaluationVersioning_Exports_And_DataScopes_Should_Work_EndToEnd()
    {
        // 0. Production starts clean with 0 ExamEligibilityApprovalRecords and 0 ApprovalSnapshots
        await using (var initScope = _provider.CreateAsyncScope())
        {
            var aDb = initScope.ServiceProvider.GetRequiredService<AcademicDbContext>();
            (await aDb.ExamEligibilityApprovalRecords.CountAsync()).Should().Be(0);
            (await aDb.ApprovalSnapshots.CountAsync()).Should().Be(0);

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

        // 1. Setup Users across Roles
        Guid homeroomB1UserId;
        Guid homeroomB2UserId;
        Guid homeroomCustomUserId;
        Guid gv1UserId;
        Guid gv2UserId;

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
                AccountCategory.Staff, "CB-QLDT", "QLDT", "Phòng QLĐT", "Cán bộ QLĐT",
                [SystemRoles.AcademicAffairs],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "ALL", "Toàn Học viện")]));

            await mediator.Send(new CreateUserAccountCommand(
                "cb_pqlhv", "Cán bộ PQLHV", "pqlhv@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-PQLHV", "PQLHV", "Phòng QLHV", "Cán bộ QLHV",
                [SystemRoles.StudentAffairs],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "ALL", "Toàn Học viện")]));

            homeroomB1UserId = await mediator.Send(new CreateUserAccountCommand(
                "cb_cn_b1", "Đại úy Chủ nhiệm B1", "cnb1@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CN-B1", "PQLHV", "Phòng QLHV", "Chủ nhiệm B1",
                [SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            homeroomB2UserId = await mediator.Send(new CreateUserAccountCommand(
                "cb_cn_b2", "Đại úy Chủ nhiệm B2", "cnb2@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CN-B2", "PQLHV", "Phòng QLHV", "Chủ nhiệm B2",
                [SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            homeroomCustomUserId = await mediator.Send(new CreateUserAccountCommand(
                "cb_cn_custom", "Chủ nhiệm Lớp ghép ANH-N1", "cncustom@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CN-N1", "PQLHV", "Phòng QLHV", "Chủ nhiệm N1",
                [SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            gv1UserId = await mediator.Send(new CreateUserAccountCommand(
                "gv_01", "Giảng viên CNTT", "gv01@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "GV-01", "K-CNTT", "Khoa CNTT", "Giảng viên chính",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            gv2UserId = await mediator.Send(new CreateUserAccountCommand(
                "gv_02", "Giảng viên ANM", "gv02@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "GV-02", "K-ANM", "Khoa ANM", "Giảng viên chính",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));
        }

        var qldtAuth = await LoginAsync("cb_qldt", "MatKhau@123");
        var pqlhvAuth = await LoginAsync("cb_pqlhv", "MatKhau@123");

        Guid facCnttId;
        Guid facAnmId;
        Guid lec1Id;
        Guid lec2Id;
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
                "GV-01", "Thiếu tá Đặng Quốc Bảo", Gender.Male, null, "gv01@aset.edu.vn", null,
                facCnttId, "Giảng viên chính", "Thạc sĩ", "ATPM", gv1UserId));
            lec2Id = await mediator.Send(new CreateLecturerCommand(
                "GV-02", "Thiếu tá Trần Hải Đăng", Gender.Male, null, "gv02@aset.edu.vn", null,
                facAnmId, "Giảng viên chính", "Tiến sĩ", "Điều tra số", gv2UserId));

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

        // 2. Setup PLATOON (B1-D48, B2-D48) & CUSTOM (ANH-N1) Classes, Active Homeroom Assignments, and Students
        Guid platoonB1Id;
        Guid platoonB2Id;
        Guid customEng1Id;
        Guid stu1Id; // 0 absent, BP = 8.5 -> Eligible (later changed to OnLeave post-approval!)
        Guid stu2Id; // 9/45 = exact 20.00% absent, BP = 5.0 -> Eligible (later journal reopened to 11/45 = 24.44% post-approval!)
        Guid stu3Id; // 10/45 = 22.22% > 20% absent, BP = 7.5 -> Ineligible by attendance
        Guid stu4Id; // 0 absent, BP = 4.5 < 5.0 -> Ineligible by BP
        Guid stuB2Id;

        await using (var pqlhvSetup = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = pqlhvSetup.ServiceProvider.GetRequiredService<IMediator>();
            platoonB1Id = await mediator.Send(new CreateClassCommand("B1-D48", "Trung đội B1-D48", ClassType.Platoon, "D48", null));
            platoonB2Id = await mediator.Send(new CreateClassCommand("B2-D48", "Trung đội B2-D48", ClassType.Platoon, "D48", null));
            customEng1Id = await mediator.Send(new CreateClassCommand("ANH-N1", "Lớp ghép Tiếng Anh Nhóm 1", ClassType.Custom, "D48", null));

            var hrB1StaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-CN-B1", "Đại úy Chủ nhiệm B1", Gender.Male, null, "cnb1@aset.edu.vn", null,
                "Phòng QLHV", "Chủ nhiệm B1", homeroomB1UserId));
            await mediator.Send(new AssignHomeroomTeacherCommand(platoonB1Id, hrB1StaffId, "Phân công Chủ nhiệm B1-D48"));

            var hrB2StaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-CN-B2", "Đại úy Chủ nhiệm B2", Gender.Male, null, "cnb2@aset.edu.vn", null,
                "Phòng QLHV", "Chủ nhiệm B2", homeroomB2UserId));
            await mediator.Send(new AssignHomeroomTeacherCommand(platoonB2Id, hrB2StaffId, "Phân công Chủ nhiệm B2-D48"));

            var hrCustomStaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-CN-N1", "Chủ nhiệm Lớp ghép ANH-N1", Gender.Female, null, "cncustom@aset.edu.vn", null,
                "Phòng QLHV", "Chủ nhiệm N1", homeroomCustomUserId));
            await mediator.Send(new AssignHomeroomTeacherCommand(customEng1Id, hrCustomStaffId, "Phân công Chủ nhiệm lớp CUSTOM ANH-N1"));

            var stu1UserId = await mediator.Send(new CreateUserAccountCommand(
                "hv480001", "Bùi Quốc An", null, null, "HocVien@123",
                AccountCategory.Student, "HV480001", "B1-D48", "Trung đội B1-D48", "Học viên",
                [SystemRoles.Student],
                [new ScopeAssignmentSpec(DataScopeType.Class, platoonB1Id, "B1-D48", "Trung đội B1-D48")]));

            stu1Id = await mediator.Send(new CreateStudentCommand(
                "HV480001", "Bùi Quốc An", new DateOnly(2006, 3, 10), Gender.Male, "Hà Nội", null, null, platoonB1Id, stu1UserId));
            stu2Id = await mediator.Send(new CreateStudentCommand(
                "HV480002", "Nguyễn Hoàng Dũng", new DateOnly(2006, 4, 15), Gender.Male, "Hải Phòng", null, null, platoonB1Id, null));
            stu3Id = await mediator.Send(new CreateStudentCommand(
                "HV480003", "Lê Minh Quân", new DateOnly(2006, 6, 20), Gender.Male, "Nam Định", null, null, platoonB1Id, null));
            stu4Id = await mediator.Send(new CreateStudentCommand(
                "HV480004", "Phạm Tuấn Hùng", new DateOnly(2006, 8, 25), Gender.Male, "Nghệ An", null, null, platoonB1Id, null));
            stuB2Id = await mediator.Send(new CreateStudentCommand(
                "HV480005", "Trần Quốc Khánh", new DateOnly(2006, 9, 12), Gender.Male, "Thanh Hóa", null, null, platoonB2Id, null));

            await mediator.Send(new AddStudentToCustomClassCommand(customEng1Id, stu1Id, "Xếp lớp ghép ANH-N1"));
            await mediator.Send(new AddStudentToCustomClassCommand(customEng1Id, stuB2Id, "Xếp lớp ghép ANH-N1"));
        }

        // 3. Open Course Offerings, Teaching Schedules (45 planned periods for B1, 30 for CUSTOM), and Confirmed Class Journals
        Guid coAtpmB1Id;
        Guid coDtsoB2Id;
        Guid coTacnCustomId;
        IReadOnlyList<Guid> atpmSlots;
        Guid tacnSlotId;

        await using (var qldtPlan = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtPlan.ServiceProvider.GetRequiredService<IMediator>();
            coAtpmB1Id = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-ATPM-B1", semesterId, subAtpmId, platoonB1Id, lec1Id, []));
            coDtsoB2Id = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-DTSO-B2", semesterId, subDtsoId, platoonB2Id, lec2Id, []));
            coTacnCustomId = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-TACN-N1", semesterId, subTacnId, customEng1Id, lec1Id, []));

            await mediator.Send(new UpsertTeachingSchedulePlanCommand(coAtpmB1Id, TargetPlannedPeriods: 45, Notes: "Kế hoạch 45 tiết ATPM"));
            // 2 past lessons of 5 periods each = 10 periods total taught so far
            atpmSlots = await mediator.Send(new CreateScheduledLessonCommand(
                coAtpmB1Id, new DateOnly(2026, 10, 5), 1, 5, lec1Id, [], "P.201", "Chuyên đề ATPM", RepeatWeeksCount: 2));

            await mediator.Send(new UpsertTeachingSchedulePlanCommand(coTacnCustomId, TargetPlannedPeriods: 30, Notes: "Kế hoạch 30 tiết TACN"));
            var tacnSlots = await mediator.Send(new CreateScheduledLessonCommand(
                coTacnCustomId, new DateOnly(2026, 10, 7), 1, 4, lec1Id, [], "P.105", "Unit 1"));
            tacnSlotId = tacnSlots.Single();
        }

        var gv1Auth = await LoginAsync("gv_01", "MatKhau@123");
        Guid journal1Id;
        Guid journal2Id;

        await using (var gvScope = await CreateAuthenticatedScopeAsync(gv1Auth))
        {
            var mediator = gvScope.ServiceProvider.GetRequiredService<IMediator>();

            // Session 1 (5 periods): stu2 absent 5 (excused), stu3 absent 5 (unexcused), stu1 & stu4 present
            journal1Id = await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmB1Id,
                ScheduledLessonId: atpmSlots[0],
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
                LessonContent: "Bài 1 ATPM",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.ExcusedAbsence, 0, 5, 0, "Có giấy phép Quân y"),
                    new StudentAttendanceInputDto(stu3Id, LessonAttendanceStatus.UnexcusedAbsence, 0, 0, 5, "Vắng không phép"),
                    new StudentAttendanceInputDto(stu4Id, LessonAttendanceStatus.Present, 5, 0, 0)
                ],
                ConfirmImmediately: true));

            // Session 2 (5 periods): stu2 absent 4 (total = 9/45 = exact 20.00%!), stu3 absent 5 (total = 10/45 = 22.22% > 20%!)
            journal2Id = await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmB1Id,
                ScheduledLessonId: atpmSlots[1],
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
                LessonContent: "Bài 2 ATPM",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.ExcusedAbsence, 1, 4, 0, "Khám Quân y 4 tiết cuối"),
                    new StudentAttendanceInputDto(stu3Id, LessonAttendanceStatus.UnexcusedAbsence, 0, 0, 5, "Vắng không phép buổi 2"),
                    new StudentAttendanceInputDto(stu4Id, LessonAttendanceStatus.Present, 5, 0, 0)
                ],
                ConfirmImmediately: true));

            // Confirm CUSTOM class journal as well
            _ = await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coTacnCustomId,
                ScheduledLessonId: tacnSlotId,
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 7),
                ActualStartPeriod: 1,
                ActualEndPeriod: 4,
                TaughtByLecturerId: lec1Id,
                SupportingLecturerIds: [],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.105",
                LessonContent: "Unit 1",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 4, 0, 0),
                    new StudentAttendanceInputDto(stuB2Id, LessonAttendanceStatus.Present, 4, 0, 0)
                ],
                ConfirmImmediately: true));
        }

        // =========================================================================
        // 4. STAGE 1: Homeroom Owns Review Creation; QLĐT Is Read-Only; NeedsData Blocks 1-Step Final Approval
        // =========================================================================
        var homeroomB1Auth = await LoginAsync("cb_cn_b1", "MatKhau@123");
        var homeroomB2Auth = await LoginAsync("cb_cn_b2", "MatKhau@123");
        var homeroomCustomAuth = await LoginAsync("cb_cn_custom", "MatKhau@123");

        // QLĐT only monitors & consumes approved snapshots in Slice 5 -> CANNOT create/refresh or approve eligibility reviews!
        await using (var qldtReadOnlyCheck = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtReadOnlyCheck.ServiceProvider.GetRequiredService<IMediator>();
            var qldtCreateAct = async () => await mediator.Send(new CreateOrRefreshEligibilityReviewCommand(coAtpmB1Id));
            await qldtCreateAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // Homeroom B2 creates review for B2's offering (coDtsoB2Id has 0 planned periods -> NeedsData, NEVER Eligible!),
        // and is strictly blocked from creating or approving B1's offering!
        await using (var hrB2Scope = await CreateAuthenticatedScopeAsync(homeroomB2Auth))
        {
            var mediator = hrB2Scope.ServiceProvider.GetRequiredService<IMediator>();

            var manageableForB2 = await mediator.Send(new GetEligibilityManageableOfferingsQuery(semesterId));
            manageableForB2.Select(o => o.CourseOfferingId).Should().Equal([coDtsoB2Id]);

            var dtsoRecordId = await mediator.Send(new CreateOrRefreshEligibilityReviewCommand(coDtsoB2Id));
            var dtsoDetail = await mediator.Send(new GetEligibilityReviewDetailQuery(dtsoRecordId));
            dtsoDetail.NeedsDataCount.Should().Be(1);
            dtsoDetail.EligibleCount.Should().Be(0);
            dtsoDetail.Assessments.Single().ReasonCodes.Should().Contain(EligibilityReasonCodes.MissingOrZeroPlannedPeriods);

            var createOtherClassAct = async () => await mediator.Send(new CreateOrRefreshEligibilityReviewCommand(coAtpmB1Id));
            await createOtherClassAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // Homeroom B1 creates v1 for HP-ATPM-B1 while BP is not yet confirmed by Faculty -> NeedsData blocks 1-step approval!
        Guid v1RecordId;
        await using (var hrB1DraftScope = await CreateAuthenticatedScopeAsync(homeroomB1Auth))
        {
            var mediator = hrB1DraftScope.ServiceProvider.GetRequiredService<IMediator>();

            var manageableForB1 = await mediator.Send(new GetEligibilityManageableOfferingsQuery(semesterId));
            manageableForB1.Select(o => o.CourseOfferingId).Should().Equal([coAtpmB1Id]);

            v1RecordId = await mediator.Send(new CreateOrRefreshEligibilityReviewCommand(coAtpmB1Id));
            var v1Draft = await mediator.Send(new GetEligibilityReviewDetailQuery(v1RecordId));

            v1Draft.VersionNumber.Should().Be(1);
            v1Draft.Status.Should().Be(EligibilityApprovalStatus.Draft);
            v1Draft.TotalStudentsCount.Should().Be(4);
            // stu3 (10/45 = 22.22% > 20%) is already Ineligible; stu1, stu2, stu4 lack confirmed BP -> NeedsData!
            v1Draft.IneligibleCount.Should().Be(1);
            v1Draft.NeedsDataCount.Should().Be(3);
            v1Draft.EligibleCount.Should().Be(0);
            v1Draft.CanCurrentUserApproveOrReturn.Should().BeTrue();
            v1Draft.CanCurrentUserSubmitToHomeroom.Should().BeFalse();

            // Direct 1-step approval while NeedsDataCount > 0 MUST be blocked (OQ-05)
            var prematureApprove = async () => await mediator.Send(new ApproveEligibilityReviewByHomeroomCommand(v1RecordId));
            await prematureApprove.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "ELIGIBILITY_APPROVAL_BLOCKED_NEEDS_DATA");

            // Homeroom B1 records supplement request directly from Draft
            await mediator.Send(new ReturnEligibilityReviewByHomeroomCommand(
                v1RecordId,
                "Đề nghị Khoa CNTT hoàn tất xác nhận điểm bộ phận (BP) trước khi chốt danh sách dự thi."));
        }

        // Homeroom of B2-D48 CANNOT approve or return B1-D48's record (FR-ELG-006)
        await using (var wrongHomeroomScope = await CreateAuthenticatedScopeAsync(homeroomB2Auth))
        {
            var mediator = wrongHomeroomScope.ServiceProvider.GetRequiredService<IMediator>();
            var wrongApprove = async () => await mediator.Send(new ApproveEligibilityReviewByHomeroomCommand(v1RecordId));
            await wrongApprove.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // =========================================================================
        // 5. STAGE 2: Faculty Confirms BP -> Homeroom Refreshes, Adds Note (Non-Bypass) & Approves in 1 Step!
        // =========================================================================
        _gradeProvider.SetStudentBp(coAtpmB1Id, stu1Id, roundedBp: 8.5m, isFacultyConfirmed: true);
        _gradeProvider.SetStudentBp(coAtpmB1Id, stu2Id, roundedBp: 5.0m, isFacultyConfirmed: true); // Exact 20% absence + exact 5.0 BP -> Eligible!
        _gradeProvider.SetStudentBp(coAtpmB1Id, stu3Id, roundedBp: 7.5m, isFacultyConfirmed: true); // 22.22% absence -> Ineligible!
        _gradeProvider.SetStudentBp(coAtpmB1Id, stu4Id, roundedBp: 4.5m, isFacultyConfirmed: true); // BP 4.5 < 5.0 -> Ineligible!

        Guid v1SnapshotId;
        await using (var hrB1ApproveScope = await CreateAuthenticatedScopeAsync(homeroomB1Auth))
        {
            var mediator = hrB1ApproveScope.ServiceProvider.GetRequiredService<IMediator>();
            var refreshedId = await mediator.Send(new CreateOrRefreshEligibilityReviewCommand(coAtpmB1Id));
            refreshedId.Should().Be(v1RecordId);

            var detail = await mediator.Send(new GetEligibilityReviewDetailQuery(v1RecordId));
            detail.Status.Should().Be(EligibilityApprovalStatus.Returned);
            detail.NeedsDataCount.Should().Be(0);
            detail.EligibleCount.Should().Be(2);
            detail.IneligibleCount.Should().Be(2);

            var stu4Row = detail.Assessments.Single(a => a.StudentId == stu4Id);
            stu4Row.Classification.Should().Be(EligibilityClassification.Ineligible);

            // Add comparison note on stu4 and prove it NEVER bypasses Ineligible classification (FR-EX-016)
            await mediator.Send(new UpdateAssessmentReviewerNoteCommand(
                v1RecordId,
                stu4Row.Id,
                "Đã kiểm tra biên bản chấm điểm thực hành của Khoa CNTT, xác nhận BP = 4,5."));

            var afterNote = await mediator.Send(new GetEligibilityReviewDetailQuery(v1RecordId));
            var stu4AfterNote = afterNote.Assessments.Single(a => a.StudentId == stu4Id);
            stu4AfterNote.Classification.Should().Be(EligibilityClassification.Ineligible);
            stu4AfterNote.ReviewerComparisonNote.Should().Contain("BP = 4,5");

            // 1-step direct Homeroom final approval without intermediate Submit!
            v1SnapshotId = await mediator.Send(new ApproveEligibilityReviewByHomeroomCommand(
                v1RecordId,
                "Đã đối chiếu quân số Trung đội B1-D48, nhất trí phê duyệt chốt danh sách dự thi đợt 1 chuyển Phòng QLĐT xếp lịch thi."));
            v1SnapshotId.Should().NotBeEmpty();

            var snapDetail = await mediator.Send(new GetApprovalSnapshotDetailQuery(v1RecordId));
            snapDetail.Summary.SnapshotId.Should().Be(v1SnapshotId);
            snapDetail.Summary.IsIntegrityVerified.Should().BeTrue();
            snapDetail.Summary.EligibleCount.Should().Be(2);
            snapDetail.Summary.IneligibleCount.Should().Be(2);
            snapDetail.Summary.HomeroomAssignmentId.Should().NotBeEmpty();

            var snapStu2 = snapDetail.StudentItems.Single(i => i.StudentId == stu2Id);
            snapStu2.Classification.Should().Be(EligibilityClassification.Eligible);
            snapStu2.TotalPlannedPeriods.Should().Be(45);
            snapStu2.TotalAbsentPeriods.Should().Be(9);
            snapStu2.AttendanceRatePercentage.Should().Be(20.00m);
            snapStu2.ComponentGradeBp.Should().Be(5.0m);

            // Export Excel & PDF from frozen snapshot (FR-ELG-007)
            var excelReport = await mediator.Send(new ExportEligibilityApprovalRecordQuery(v1RecordId, EligibilityExportFormat.ExcelXlsx));
            excelReport.FileName.Should().EndWith(".xlsx");
            excelReport.FileBytes.Length.Should().BeGreaterThan(500);
            excelReport.FileBytes[0].Should().Be((byte)'P');
            excelReport.FileBytes[1].Should().Be((byte)'K');

            var pdfReport = await mediator.Send(new ExportEligibilityApprovalRecordQuery(v1RecordId, EligibilityExportFormat.Pdf));
            pdfReport.FileName.Should().EndWith(".pdf");
            Encoding.ASCII.GetString(pdfReport.FileBytes, 0, 8).Should().StartWith("%PDF-1.4");
        }

        // Also verify CUSTOM class CourseOffering 1-step Homeroom creation & approval works seamlessly from Draft -> Approved!
        _gradeProvider.SetStudentBp(coTacnCustomId, stu1Id, roundedBp: 7.5m, isFacultyConfirmed: true);
        _gradeProvider.SetStudentBp(coTacnCustomId, stuB2Id, roundedBp: 8.0m, isFacultyConfirmed: true);
        await using (var hrCustomScope = await CreateAuthenticatedScopeAsync(homeroomCustomAuth))
        {
            var mediator = hrCustomScope.ServiceProvider.GetRequiredService<IMediator>();
            var customRecordId = await mediator.Send(new CreateOrRefreshEligibilityReviewCommand(coTacnCustomId));
            var customSnapId = await mediator.Send(new ApproveEligibilityReviewByHomeroomCommand(customRecordId, "Nhất trí chốt danh sách lớp ghép ANH-N1"));
            customSnapId.Should().NotBeEmpty();
        }

        // =========================================================================
        // 6. STAGE 3: Immutability Proof – Direct DbContext Mutation Blocked & Post-Approval Source Changes Do NOT Alter v1!
        // =========================================================================
        await using (var tamperScope = _provider.CreateAsyncScope())
        {
            var aDb = tamperScope.ServiceProvider.GetRequiredService<AcademicDbContext>();
            var trackedSnapshot = await aDb.ApprovalSnapshots.FirstAsync(s => s.Id == v1SnapshotId);
            aDb.Entry(trackedSnapshot).State = EntityState.Modified;

            var saveTamper = async () => await aDb.SaveChangesAsync();
            await saveTamper.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "APPROVAL_SNAPSHOT_IMMUTABLE");
        }

        // Mutate live source data AFTER v1 was approved:
        // (a) Reopen journal 2 so stu2 goes from 9/45 (20.00% Eligible) -> 10/45 (22.22% Ineligible)
        // (b) Change stu1 status from Studying -> OnLeave (Ineligible)
        await using (var qldtReopenJournal = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtReopenJournal.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ReopenClassJournalCommand(journal2Id, "Đính chính số tiết vắng buổi 2 của học viên Dũng"));
        }
        await using (var gvEditReopened = await CreateAuthenticatedScopeAsync(gv1Auth))
        {
            var mediator = gvEditReopened.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new UpdateClassJournalCommand(
                ElectronicClassJournalId: journal2Id,
                ScheduledLessonId: atpmSlots[1],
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
                LessonContent: "Bài 2 ATPM (đính chính điểm danh)",
                ContentCompletionStatus: LessonContentCompletionStatus.Completed,
                ContentAdjustmentOrIncompleteReason: null,
                LearningAndDisciplineRemarks: null,
                GeneralNotes: null,
                PeriodVarianceExplanation: null,
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.ExcusedAbsence, 0, 5, 0, "Vắng trọn 5 tiết buổi 2"),
                    new StudentAttendanceInputDto(stu3Id, LessonAttendanceStatus.UnexcusedAbsence, 0, 0, 5, "Vắng không phép buổi 2"),
                    new StudentAttendanceInputDto(stu4Id, LessonAttendanceStatus.Present, 5, 0, 0)
                ]));
            await mediator.Send(new ConfirmClassJournalByLecturerCommand(journal2Id));
        }
        await using (var pqlhvChangeStatus = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = pqlhvChangeStatus.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ChangeStudentStatusCommand(
                stu1Id,
                StudentStatus.OnLeave,
                new DateOnly(2026, 10, 20),
                "Quyết định bảo lưu học tập số 88/QĐ-HV"));
        }

        // Prove v1 record, v1 snapshot, AND Slice 5 candidate provider STILL reflect frozen v1 untouched!
        await using (var verifyFrozenV1Scope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = verifyFrozenV1Scope.ServiceProvider.GetRequiredService<IMediator>();
            var candidateProvider = verifyFrozenV1Scope.ServiceProvider.GetRequiredService<IEligibilityApprovedCandidateProvider>();

            var v1DetailAfterSourceChange = await mediator.Send(new GetEligibilityReviewDetailQuery(v1RecordId));
            v1DetailAfterSourceChange.EligibleCount.Should().Be(2);
            v1DetailAfterSourceChange.Assessments.Single(a => a.StudentId == stu1Id).StudentStatusAtEvaluation.Should().Be(StudentStatus.Studying);
            v1DetailAfterSourceChange.Assessments.Single(a => a.StudentId == stu2Id).TotalAbsentPeriods.Should().Be(9);

            var v1SnapAfterSourceChange = await mediator.Send(new GetApprovalSnapshotDetailQuery(v1RecordId));
            v1SnapAfterSourceChange.Summary.IsIntegrityVerified.Should().BeTrue();
            v1SnapAfterSourceChange.Summary.EligibleCount.Should().Be(2);

            var v1Candidates = await candidateProvider.GetLatestApprovedCandidatesForCourseOfferingAsync(coAtpmB1Id);
            v1Candidates.Should().NotBeNull();
            v1Candidates!.VersionNumber.Should().Be(1);
            v1Candidates.EligibleCandidates.Select(c => c.StudentId).Should().BeEquivalentTo([stu1Id, stu2Id]);
        }

        // =========================================================================
        // 7. STAGE 4: Homeroom Controlled Re-evaluation v2 (1-Step) -> Supersedes v1 While Preserving v1 Snapshot & Updates QLĐT Provider
        // =========================================================================
        Guid v2RecordId;
        await using (var hrB1V2Scope = await CreateAuthenticatedScopeAsync(homeroomB1Auth))
        {
            var mediator = hrB1V2Scope.ServiceProvider.GetRequiredService<IMediator>();

            v2RecordId = await mediator.Send(new CreateReevaluationVersionCommand(
                v1RecordId,
                "Xét lại tư cách dự thi sau khi mở lại Sổ đầu bài buổi 2 và cập nhật quyết định bảo lưu của học viên Bùi Quốc An."));

            var v2Detail = await mediator.Send(new GetEligibilityReviewDetailQuery(v2RecordId));
            v2Detail.VersionNumber.Should().Be(2);
            v2Detail.PreviousApprovalRecordId.Should().Be(v1RecordId);
            v2Detail.EligibleCount.Should().Be(0);
            v2Detail.IneligibleCount.Should().Be(4);
            v2Detail.NeedsDataCount.Should().Be(0);

            v2Detail.Assessments.Single(a => a.StudentId == stu1Id).ReasonCodes
                .Should().Contain(EligibilityReasonCodes.StudentStatusNotStudying);
            v2Detail.Assessments.Single(a => a.StudentId == stu2Id).TotalAbsentPeriods.Should().Be(10);

            // 1-step direct Homeroom approval of v2 right from Draft!
            var v2SnapshotId = await mediator.Send(new ApproveEligibilityReviewByHomeroomCommand(
                v2RecordId,
                "Xác nhận phê duyệt chốt biên bản xét lại lần 2 của Trung đội B1-D48."));
            v2SnapshotId.Should().NotBeEmpty().And.NotBe(v1SnapshotId);

            // v1 is now Superseded, yet its historical snapshot remains 100% intact!
            var v1AfterSupersede = await mediator.Send(new GetEligibilityReviewDetailQuery(v1RecordId));
            v1AfterSupersede.Status.Should().Be(EligibilityApprovalStatus.Superseded);
            var v1HistoricalSnap = await mediator.Send(new GetApprovalSnapshotDetailQuery(v1RecordId));
            v1HistoricalSnap.Summary.IsIntegrityVerified.Should().BeTrue();
            v1HistoricalSnap.Summary.EligibleCount.Should().Be(2);
        }

        // QLĐT monitors all versions and Slice 5 candidate provider now automatically serves v2!
        await using (var qldtCheckV2Scope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var candidateProvider = qldtCheckV2Scope.ServiceProvider.GetRequiredService<IEligibilityApprovedCandidateProvider>();
            var latestCandidates = await candidateProvider.GetLatestApprovedCandidatesForCourseOfferingAsync(coAtpmB1Id);
            latestCandidates.Should().NotBeNull();
            latestCandidates!.VersionNumber.Should().Be(2);
            latestCandidates.EligibleCandidates.Should().BeEmpty();
        }

        // =========================================================================
        // 8. STAGE 5: RBAC Data Scope Isolation & Outbox/Audit Trail Verification
        // =========================================================================
        var tkCnttAuth = await LoginAsync("tk_cntt", "MatKhau@123");
        var bgdAuth = await LoginAsync("cb_bgd", "MatKhau@123");
        var stu1Auth = await LoginAsync("hv480001", "HocVien@123");

        // Faculty CNTT sees only CNTT offerings (HP-ATPM-B1 & HP-TACN-N1), blocked from ANM offering (HP-DTSO-B2)
        await using (var tkScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = tkScope.ServiceProvider.GetRequiredService<IMediator>();
            var tkPage = await mediator.Send(new GetEligibilityReviewsPagedQuery { PageIndex = 1, PageSize = 20, OnlyLatestVersion = true });
            tkPage.Items.Select(i => i.CourseOfferingId).Should().BeEquivalentTo([coAtpmB1Id, coTacnCustomId]);
        }

        // Homeroom B1 sees only B1-D48 reviews
        await using (var hrB1ReadScope = await CreateAuthenticatedScopeAsync(homeroomB1Auth))
        {
            var mediator = hrB1ReadScope.ServiceProvider.GetRequiredService<IMediator>();
            var hrPage = await mediator.Send(new GetEligibilityReviewsPagedQuery { PageIndex = 1, PageSize = 20, OnlyLatestVersion = true });
            hrPage.Items.Select(i => i.CourseOfferingId).Should().Equal([coAtpmB1Id]);
        }

        // BGD sees all 3 Course Offerings across the Academy
        await using (var bgdScope = await CreateAuthenticatedScopeAsync(bgdAuth))
        {
            var mediator = bgdScope.ServiceProvider.GetRequiredService<IMediator>();
            var bgdPage = await mediator.Send(new GetEligibilityReviewsPagedQuery { PageIndex = 1, PageSize = 20, OnlyLatestVersion = true });
            bgdPage.Items.Select(i => i.CourseOfferingId).Should().BeEquivalentTo([coAtpmB1Id, coDtsoB2Id, coTacnCustomId]);
        }

        // Lecturer & Student do NOT hold Academic.Eligibility.View -> rejected by authorization pipeline
        await using (var gvForbidden = await CreateAuthenticatedScopeAsync(gv1Auth))
        {
            var mediator = gvForbidden.ServiceProvider.GetRequiredService<IMediator>();
            var act = async () => await mediator.Send(new GetEligibilityReviewsPagedQuery { PageIndex = 1, PageSize = 10 });
            await act.Should().ThrowAsync<ForbiddenAccessException>();
        }
        await using (var stuForbidden = await CreateAuthenticatedScopeAsync(stu1Auth))
        {
            var mediator = stuForbidden.ServiceProvider.GetRequiredService<IMediator>();
            var act = async () => await mediator.Send(new GetEligibilityReviewsPagedQuery { PageIndex = 1, PageSize = 10 });
            await act.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // Verify AuditLogs and durable OutboxMessages were written
        await using (var verifyInfraScope = _provider.CreateAsyncScope())
        {
            var auditDb = verifyInfraScope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var notifDb = verifyInfraScope.ServiceProvider.GetRequiredService<NotificationDbContext>();

            var auditActions = await auditDb.AuditLogs.Select(a => a.Action).ToListAsync();
            auditActions.Should().Contain(
            [
                "ELIGIBILITY_REVIEW_CREATED",
                "ELIGIBILITY_REVIEW_REFRESHED",
                "ELIGIBILITY_REVIEW_RETURNED_BY_HOMEROOM",
                "ELIGIBILITY_REVIEW_APPROVED_BY_HOMEROOM",
                "ELIGIBILITY_REEVALUATION_VERSION_CREATED",
                "ELIGIBILITY_REPORT_EXPORTED"
            ]);

            var outboxTypes = await notifDb.OutboxMessages.Select(o => o.EventType).ToListAsync();
            outboxTypes.Should().Contain("EXAM_ELIGIBILITY_APPROVED_BY_HOMEROOM");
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
