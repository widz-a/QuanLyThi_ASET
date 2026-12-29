using System.Text;
using ClosedXML.Excel;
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
using QuanLyThi_ASET.Application.Features.Grade;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Grade;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Grade;
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.IntegrationTests;

public sealed class Slice4ComponentGradesIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = $"QuanLyThi_ASET_Slice4_{Guid.NewGuid():N}";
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
                ["Seed:EnableDevelopmentDemoAccounts"] = "false"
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
    public async Task Full_Slice4_ComponentGrades_HalfStepValidation_EqualMainSupportingAuthority_ExcelCodec_FacultyConfirm_LiveSlice3DEligibilityBridge_StudentSelfView_Selective3PartyCorrection_And_ImmutableHistory_Should_Work_EndToEnd()
    {
        // 0. Production starts clean with 0 GradeSheets, 0 GradeEntries, 0 GradeCorrectionRequests
        await using (var initScope = _provider.CreateAsyncScope())
        {
            var gDb = initScope.ServiceProvider.GetRequiredService<GradeDbContext>();
            (await gDb.GradeSheets.CountAsync()).Should().Be(0);
            (await gDb.GradeEntries.CountAsync()).Should().Be(0);
            (await gDb.GradeCorrectionRequests.CountAsync()).Should().Be(0);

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

        // 1. Setup Accounts (QLĐT, PQLHV, Homeroom B1, Main Lecturer, Supporting Lecturer, Unassigned Lecturer)
        Guid homeroomB1UserId;
        Guid gvMainUserId;
        Guid gvSubUserId;
        Guid gvUnassignedUserId;

        await using (var adminScope = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminScope.ServiceProvider.GetRequiredService<IMediator>();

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

            gvMainUserId = await mediator.Send(new CreateUserAccountCommand(
                "gv_main", "Thiếu tá Giảng viên Chính", "gvmain@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "GV-MAIN", "K-CNTT", "Khoa CNTT", "Giảng viên chính",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            gvSubUserId = await mediator.Send(new CreateUserAccountCommand(
                "gv_sub", "Đại úy Giảng viên Hỗ trợ", "gvsub@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "GV-SUB", "K-CNTT", "Khoa CNTT", "Giảng viên hỗ trợ",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            gvUnassignedUserId = await mediator.Send(new CreateUserAccountCommand(
                "gv_other", "Giảng viên không phân công", "gvother@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "GV-OTHER", "K-CNTT", "Khoa CNTT", "Giảng viên",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));
        }

        var qldtAuth = await LoginAsync("cb_qldt", "MatKhau@123");
        var pqlhvAuth = await LoginAsync("cb_pqlhv", "MatKhau@123");

        Guid facCnttId;
        Guid facAnmId;
        Guid lecMainId;
        Guid lecSubId;
        Guid semesterId;
        Guid subAtpmPracticeId;
        Guid subPhapLuatNoPracticeId;

        await using (var qldtSetup = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtSetup.ServiceProvider.GetRequiredService<IMediator>();
            facCnttId = await mediator.Send(new CreateFacultyCommand("K-CNTT", "Khoa Công nghệ thông tin", null));
            facAnmId = await mediator.Send(new CreateFacultyCommand("K-ANM", "Khoa An ninh mạng", null));

            lecMainId = await mediator.Send(new CreateLecturerCommand(
                "GV-MAIN", "Thiếu tá Đặng Quốc Bảo", Gender.Male, null, "gvmain@aset.edu.vn", null,
                facCnttId, "Giảng viên chính", "Thạc sĩ", "ATPM", gvMainUserId));

            lecSubId = await mediator.Send(new CreateLecturerCommand(
                "GV-SUB", "Đại úy Hoàng Minh Khoa", Gender.Male, null, "gvsub@aset.edu.vn", null,
                facCnttId, "Giảng viên", "Thạc sĩ", "ATPM", gvSubUserId));

            await mediator.Send(new CreateLecturerCommand(
                "GV-OTHER", "Đại úy Lê Văn Nam", Gender.Male, null, "gvother@aset.edu.vn", null,
                facCnttId, "Giảng viên", "Thạc sĩ", "Mạng máy tính", gvUnassignedUserId));

            var yearId = await mediator.Send(new CreateAcademicYearCommand(
                "2026-2027", "Năm học 2026 - 2027", new DateOnly(2026, 8, 15), new DateOnly(2027, 7, 31), IsCurrent: true));
            semesterId = await mediator.Send(new CreateSemesterCommand(
                yearId, "2026-2027-HK1", "Học kỳ 1 (2026-2027)", 1,
                new DateOnly(2026, 9, 1), new DateOnly(2027, 1, 15), IsCurrent: true));

            subAtpmPracticeId = await mediator.Send(new CreateSubjectCommand("ATPM-301", "An toàn phần mềm", facCnttId, true, null));
            subPhapLuatNoPracticeId = await mediator.Send(new CreateSubjectCommand("PLDC-101", "Pháp luật đại cương", facCnttId, false, null));
        }

        await using (var adminFacScope = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminFacScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new CreateUserAccountCommand(
                "tk_cntt", "Trưởng khoa CNTT", "tkcntt@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-TK-CNTT", "K-CNTT", "Khoa CNTT", "Trưởng khoa CNTT",
                [SystemRoles.Faculty],
                [new ScopeAssignmentSpec(DataScopeType.Faculty, facCnttId, "K-CNTT", "Khoa CNTT")]));

            await mediator.Send(new CreateUserAccountCommand(
                "tk_anm", "Trưởng khoa ANM", "tkanm@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-TK-ANM", "K-ANM", "Khoa ANM", "Trưởng khoa ANM",
                [SystemRoles.Faculty],
                [new ScopeAssignmentSpec(DataScopeType.Faculty, facAnmId, "K-ANM", "Khoa ANM")]));
        }

        // 2. Setup Platoon B1-D48, Homeroom Assignment, and 4 Students (with student account for stu1 & stu4)
        Guid platoonB1Id;
        Guid stu1Id; // 0 absent, BP = 8.5 -> Eligible
        Guid stu2Id; // 9/45 = exact 20.00% absent, BP = 5.0 -> Eligible
        Guid stu3Id; // 10/45 = 22.22% > 20% absent, BP = 7.5 -> Ineligible by attendance
        Guid stu4Id; // 0 absent, BP = 4.5 < 5.0 -> Ineligible by BP initially, then corrected to 6.0 via 3-party workflow!

        await using (var pqlhvSetup = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = pqlhvSetup.ServiceProvider.GetRequiredService<IMediator>();
            platoonB1Id = await mediator.Send(new CreateClassCommand("B1-D48", "Trung đội B1-D48", ClassType.Platoon, "D48", null));

            var hrStaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-CN-B1", "Đại úy Chủ nhiệm B1", Gender.Male, null, "cnb1@aset.edu.vn", null,
                "Phòng QLHV", "Chủ nhiệm B1", homeroomB1UserId));
            await mediator.Send(new AssignHomeroomTeacherCommand(platoonB1Id, hrStaffId, "Phân công Chủ nhiệm B1-D48"));

            var stu1UserId = await mediator.Send(new CreateUserAccountCommand(
                "hv480001", "Bùi Quốc An", null, null, "HocVien@123",
                AccountCategory.Student, "HV480001", "B1-D48", "Trung đội B1-D48", "Học viên",
                [SystemRoles.Student],
                [new ScopeAssignmentSpec(DataScopeType.Class, platoonB1Id, "B1-D48", "Trung đội B1-D48")]));

            var stu4UserId = await mediator.Send(new CreateUserAccountCommand(
                "hv480004", "Phạm Tuấn Hùng", null, null, "HocVien@123",
                AccountCategory.Student, "HV480004", "B1-D48", "Trung đội B1-D48", "Học viên",
                [SystemRoles.Student],
                [new ScopeAssignmentSpec(DataScopeType.Class, platoonB1Id, "B1-D48", "Trung đội B1-D48")]));

            stu1Id = await mediator.Send(new CreateStudentCommand(
                "HV480001", "Bùi Quốc An", new DateOnly(2006, 3, 10), Gender.Male, "Hà Nội", null, null, platoonB1Id, stu1UserId));
            stu2Id = await mediator.Send(new CreateStudentCommand(
                "HV480002", "Nguyễn Hoàng Dũng", new DateOnly(2006, 4, 15), Gender.Male, "Hải Phòng", null, null, platoonB1Id, null));
            stu3Id = await mediator.Send(new CreateStudentCommand(
                "HV480003", "Lê Minh Quân", new DateOnly(2006, 6, 20), Gender.Male, "Nam Định", null, null, platoonB1Id, null));
            stu4Id = await mediator.Send(new CreateStudentCommand(
                "HV480004", "Phạm Tuấn Hùng", new DateOnly(2006, 8, 25), Gender.Male, "Nghệ An", null, null, platoonB1Id, stu4UserId));
        }

        // 3. Open 2 Course Offerings (HP-ATPM-B1 with HasPractice=true & Main+Supporting Lecturers; HP-PLDC-B1 with HasPractice=false)
        //    and record confirmed Class Journals for HP-ATPM-B1 so Slice 3D attendance source is ready!
        Guid coAtpmId;
        Guid coPldcId;
        IReadOnlyList<Guid> atpmSlots;

        await using (var qldtPlan = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtPlan.ServiceProvider.GetRequiredService<IMediator>();
            coAtpmId = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-ATPM-B1", semesterId, subAtpmPracticeId, platoonB1Id, lecMainId, [lecSubId]));

            coPldcId = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-PLDC-B1", semesterId, subPhapLuatNoPracticeId, platoonB1Id, lecMainId, []));

            await mediator.Send(new UpsertTeachingSchedulePlanCommand(coAtpmId, TargetPlannedPeriods: 45, Notes: "Kế hoạch 45 tiết ATPM"));
            atpmSlots = await mediator.Send(new CreateScheduledLessonCommand(
                coAtpmId, new DateOnly(2026, 10, 5), 1, 5, lecMainId, [lecSubId], "P.201", "Chuyên đề ATPM", RepeatWeeksCount: 2));
        }

        var gvMainAuth = await LoginAsync("gv_main", "MatKhau@123");
        var gvSubAuth = await LoginAsync("gv_sub", "MatKhau@123");
        var gvOtherAuth = await LoginAsync("gv_other", "MatKhau@123");
        var tkCnttAuth = await LoginAsync("tk_cntt", "MatKhau@123");
        var tkAnmAuth = await LoginAsync("tk_anm", "MatKhau@123");
        var homeroomB1Auth = await LoginAsync("cb_cn_b1", "MatKhau@123");
        var stu1Auth = await LoginAsync("hv480001", "HocVien@123");
        var stu4Auth = await LoginAsync("hv480004", "HocVien@123");

        await using (var gvJournalScope = await CreateAuthenticatedScopeAsync(gvMainAuth))
        {
            var mediator = gvJournalScope.ServiceProvider.GetRequiredService<IMediator>();

            await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmId,
                ScheduledLessonId: atpmSlots[0],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 5),
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lecMainId,
                SupportingLecturerIds: [lecSubId],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.201",
                LessonContent: "Bài 1 ATPM",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.ExcusedAbsence, 0, 5, 0, "Quân y"),
                    new StudentAttendanceInputDto(stu3Id, LessonAttendanceStatus.UnexcusedAbsence, 0, 0, 5, "Vắng KP"),
                    new StudentAttendanceInputDto(stu4Id, LessonAttendanceStatus.Present, 5, 0, 0)
                ],
                ConfirmImmediately: true));

            await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: coAtpmId,
                ScheduledLessonId: atpmSlots[1],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: new DateOnly(2026, 10, 12),
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lecMainId,
                SupportingLecturerIds: [lecSubId],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: "P.201",
                LessonContent: "Bài 2 ATPM",
                AttendanceInputs:
                [
                    new StudentAttendanceInputDto(stu1Id, LessonAttendanceStatus.Present, 5, 0, 0),
                    new StudentAttendanceInputDto(stu2Id, LessonAttendanceStatus.ExcusedAbsence, 1, 4, 0, "Quân y 4 tiết"),
                    new StudentAttendanceInputDto(stu3Id, LessonAttendanceStatus.UnexcusedAbsence, 0, 0, 5, "Vắng KP buổi 2"),
                    new StudentAttendanceInputDto(stu4Id, LessonAttendanceStatus.Present, 5, 0, 0)
                ],
                ConfirmImmediately: true));
        }

        // 4. Unassigned Lecturer in the same Faculty (gv_other) MUST BE BLOCKED from opening HP-ATPM-B1 sheet!
        await using (var otherScope = await CreateAuthenticatedScopeAsync(gvOtherAuth))
        {
            var mediator = otherScope.ServiceProvider.GetRequiredService<IMediator>();
            var assigned = await mediator.Send(new GetLecturerAssignedOfferingsForGradesQuery(semesterId));
            assigned.Should().BeEmpty();

            var forbiddenOpen = () => mediator.Send(new EnsureOrOpenComponentGradeSheetCommand(coAtpmId));
            await forbiddenOpen.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 5. Supporting Lecturer (gv_sub, DEC-ADR-019 #3 - 2B) opens HP-ATPM-B1 GradeSheet and enters initial scores,
        //    while Main Lecturer (gv_main) downloads Excel template, tests 0.5-step Excel validation, and imports Excel!
        Guid atpmSheetId;
        Guid stu1EntryId;
        Guid stu2EntryId;
        Guid stu3EntryId;
        Guid stu4EntryId;

        await using (var subScope = await CreateAuthenticatedScopeAsync(gvSubAuth))
        {
            var mediator = subScope.ServiceProvider.GetRequiredService<IMediator>();
            var assigned = await mediator.Send(new GetLecturerAssignedOfferingsForGradesQuery(semesterId));
            assigned.Should().ContainSingle(x => x.CourseOfferingId == coAtpmId && x.MyAssignmentRole == LecturerAssignmentRole.Supporting);

            atpmSheetId = await mediator.Send(new EnsureOrOpenComponentGradeSheetCommand(coAtpmId));
            var detail = await mediator.Send(new GetComponentGradeSheetDetailQuery(atpmSheetId));
            detail.Entries.Should().HaveCount(4);

            stu1EntryId = detail.Entries.Single(e => e.StudentId == stu1Id).Id;
            stu2EntryId = detail.Entries.Single(e => e.StudentId == stu2Id).Id;
            stu3EntryId = detail.Entries.Single(e => e.StudentId == stu3Id).Id;
            stu4EntryId = detail.Entries.Single(e => e.StudentId == stu4Id).Id;

            // Non-0.5 step score (7.3) via UI command MUST fail validation (DEC-ADR-019 #2 - 1B)
            var badStepAct = () => mediator.Send(new SaveComponentGradeEntriesCommand(
                atpmSheetId,
                [new ComponentGradeRowInputDto(stu1EntryId, 7.3m, 8.0m, 8.5m)],
                "Nhập sai bậc 0.5"));
            await badStepAct.Should().ThrowAsync<ValidationAppException>();

            // Supporting lecturer saves partial scores for stu1 & stu2 (leaving stu3 & stu4 blank -> NULL, never 0!)
            await mediator.Send(new SaveComponentGradeEntriesCommand(
                atpmSheetId,
                [
                    new ComponentGradeRowInputDto(stu1EntryId, 8.0m, 8.5m, 9.0m, "Tốt"), // (8+8.5+18)/4 = 8.625 -> 8.5
                    new ComponentGradeRowInputDto(stu2EntryId, 5.0m, 5.0m, 5.0m, null)   // 5.0 -> exact boundary Eligible
                ],
                "GV hỗ trợ nhập điểm đợt 1"));

            // Attempting to SubmitToFaculty while stu3 & stu4 are still blank MUST fail with GRADE_SHEET_INCOMPLETE_SCORES
            var incompleteSubmitAct = () => mediator.Send(new SubmitComponentGradeSheetToFacultyCommand(atpmSheetId));
            (await incompleteSubmitAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("GRADE_SHEET_INCOMPLETE_SCORES");
        }

        // 6. Main Lecturer downloads Excel template, tests invalid 0.5-step cell rejection, then imports valid Excel (completing stu3 & stu4)
        await using (var mainScope = await CreateAuthenticatedScopeAsync(gvMainAuth))
        {
            var mediator = mainScope.ServiceProvider.GetRequiredService<IMediator>();
            var templateFile = await mediator.Send(new DownloadComponentGradeExcelTemplateQuery(atpmSheetId));
            templateFile.FileBytes[0].Should().Be((byte)'P');
            templateFile.FileBytes[1].Should().Be((byte)'K');

            // 6a. Put 7.35 (non-0.5 step) into Excel row -> Import MUST reject without committing partial changes!
            byte[] invalidExcelBytes;
            using (var wbBad = new XLWorkbook(new MemoryStream(templateFile.FileBytes)))
            {
                var ws = wbBad.Worksheet(1);
                ws.Cell(10, 5).Value = 7.35m; // stu3 KTTX invalid
                ws.Cell(10, 6).Value = 7.5m;
                ws.Cell(10, 7).Value = 7.5m;
                using var msBad = new MemoryStream();
                wbBad.SaveAs(msBad);
                invalidExcelBytes = msBad.ToArray();
            }

            var badImportAct = () => mediator.Send(new ImportComponentGradesFromExcelCommand(
                atpmSheetId, "NhapDiemLoi.xlsx", invalidExcelBytes));
            var badImportEx = (await badImportAct.Should().ThrowAsync<DomainException>()).Which;
            badImportEx.ErrorCode.Should().Be("GRADE_EXCEL_VALIDATION_FAILED");
            badImportEx.Message.Should().Contain("0,5");

            // 6b. Fill valid 0.5-step scores for stu3 (HV480003: BP = 7.5) and stu4 (HV480004: KTTX=4.0, TH=4.5, GHP=4.5 -> BP = 4.5 < 5.0!)
            byte[] validExcelBytes;
            using (var wbOk = new XLWorkbook(new MemoryStream(templateFile.FileBytes)))
            {
                var ws = wbOk.Worksheet(1);
                for (int r = 8; r <= 11; r++)
                {
                    var code = ws.Cell(r, 2).GetString().Trim();
                    if (string.Equals(code, "HV480003", StringComparison.OrdinalIgnoreCase))
                    {
                        ws.Cell(r, 5).Value = 7.5m;
                        ws.Cell(r, 6).Value = 7.5m;
                        ws.Cell(r, 7).Value = 7.5m;
                    }
                    else if (string.Equals(code, "HV480004", StringComparison.OrdinalIgnoreCase))
                    {
                        ws.Cell(r, 5).Value = 4.0m;
                        ws.Cell(r, 6).Value = 4.5m;
                        ws.Cell(r, 7).Value = 4.5m;
                        ws.Cell(r, 8).Value = "Cần cố gắng hơn";
                    }
                }

                using var msOk = new MemoryStream();
                wbOk.SaveAs(msOk);
                validExcelBytes = msOk.ToArray();
            }

            var importRes = await mediator.Send(new ImportComponentGradesFromExcelCommand(
                atpmSheetId, "NhapDiemATPM.xlsx", validExcelBytes, "Nhập bổ sung từ tệp Excel"));
            importRes.TotalRowsProcessed.Should().Be(4);
            importRes.UpdatedStudentsCount.Should().Be(2);

            // Also verify Non-Practice Course Offering (HP-PLDC-B1, HasPractice=false) rejects PracticeScore and computes (KTTX + 2*GHP)/3
            var pldcSheetId = await mediator.Send(new EnsureOrOpenComponentGradeSheetCommand(coPldcId));
            var pldcDetail = await mediator.Send(new GetComponentGradeSheetDetailQuery(pldcSheetId));
            var pldcStu1EntryId = pldcDetail.Entries.First(e => e.StudentId == stu1Id).Id;

            var forbiddenPracticeAct = () => mediator.Send(new SaveComponentGradeEntriesCommand(
                pldcSheetId,
                [new ComponentGradeRowInputDto(pldcStu1EntryId, 7.0m, 8.0m, 7.5m)]));
            (await forbiddenPracticeAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("GRADE_PRACTICE_NOT_APPLICABLE");

            await mediator.Send(new SaveComponentGradeEntriesCommand(
                pldcSheetId,
                [new ComponentGradeRowInputDto(pldcStu1EntryId, 7.0m, null, 7.5m)])); // (7 + 15)/3 = 7.333 -> 7.5
            var pldcAfter = await mediator.Send(new GetComponentGradeSheetDetailQuery(pldcSheetId));
            pldcAfter.Entries.First(e => e.StudentId == stu1Id).RoundedBp.Should().Be(7.5m);

            // Submit HP-ATPM-B1 to Faculty
            await mediator.Send(new SubmitComponentGradeSheetToFacultyCommand(atpmSheetId, "Đã hoàn thành nhập điểm ATPM"));
        }

        // 7. BEFORE Faculty Confirmation (status = SubmittedToFaculty):
        //    - Student self-view (3A - DEC-ADR-019 #4) MUST return EMPTY and block class-wide queries!
        //    - Slice 3D Homeroom Exam Eligibility MUST classify students as NeedsData (MISSING_CONFIRMED_BP)!
        await using (var stuBeforeConfirmScope = await CreateAuthenticatedScopeAsync(stu1Auth))
        {
            var mediator = stuBeforeConfirmScope.ServiceProvider.GetRequiredService<IMediator>();
            var myGrades = await mediator.Send(new GetMyStudentComponentGradesQuery(semesterId));
            myGrades.Should().BeEmpty();

            var forbiddenList = () => mediator.Send(new GetComponentGradeSheetsPagedQuery { SemesterIdFilter = semesterId });
            await forbiddenList.Should().ThrowAsync<ForbiddenAccessException>();

            var forbiddenDetail = () => mediator.Send(new GetComponentGradeSheetDetailQuery(atpmSheetId));
            await forbiddenDetail.Should().ThrowAsync<ForbiddenAccessException>();
        }

        Guid eligReviewV1Id;
        await using (var hrBeforeConfirmScope = await CreateAuthenticatedScopeAsync(homeroomB1Auth))
        {
            var mediator = hrBeforeConfirmScope.ServiceProvider.GetRequiredService<IMediator>();
            eligReviewV1Id = await mediator.Send(new CreateOrRefreshEligibilityReviewCommand(coAtpmId));
            var eligDetail = await mediator.Send(new GetEligibilityReviewDetailQuery(eligReviewV1Id));

            // Because Faculty has NOT confirmed the GradeSheet yet, GradeModuleComponentGradeReadProvider reports IsFacultyConfirmed = false:
            // stu1, stu2, stu4 (not violating attendance) are NeedsData (3), while stu3 (22.22% > 20% absent) is already Ineligible (1)!
            eligDetail.NeedsDataCount.Should().Be(3);
            eligDetail.IneligibleCount.Should().Be(1);

            var prematureApproveAct = () => mediator.Send(new ApproveEligibilityReviewByHomeroomCommand(eligReviewV1Id, "Duyệt sớm khi chưa xác nhận điểm BP"));
            (await prematureApproveAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("ELIGIBILITY_APPROVAL_BLOCKED_NEEDS_DATA");
        }

        // 8. Wrong Faculty (tk_anm) blocked from confirming CNTT sheet;
        //    CNTT Faculty (tk_cntt) returns sheet -> Supporting Lecturer resubmits -> CNTT Faculty confirms!
        await using (var wrongFacScope = await CreateAuthenticatedScopeAsync(tkAnmAuth))
        {
            var mediator = wrongFacScope.ServiceProvider.GetRequiredService<IMediator>();
            var wrongConfirm = () => mediator.Send(new ConfirmComponentGradeSheetByFacultyCommand(atpmSheetId, "Xác nhận nhầm khoa"));
            await wrongConfirm.Should().ThrowAsync<ForbiddenAccessException>();
        }

        await using (var cnttReturnScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = cnttReturnScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ReturnComponentGradeSheetByFacultyCommand(
                atpmSheetId, "Đề nghị giảng viên rà soát lại ghi chú học viên HV480004 trước khi chốt"));
        }

        await using (var subResubmitScope = await CreateAuthenticatedScopeAsync(gvSubAuth))
        {
            var mediator = subResubmitScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new SubmitComponentGradeSheetToFacultyCommand(atpmSheetId, "Đã rà soát đầy đủ và trình lại Khoa"));
        }

        await using (var cnttConfirmScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = cnttConfirmScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ConfirmComponentGradeSheetByFacultyCommand(atpmSheetId, "Khoa CNTT xác nhận chính thức lần 1"));

            var confirmedDetail = await mediator.Send(new GetComponentGradeSheetDetailQuery(atpmSheetId));
            confirmedDetail.ComponentStatus.Should().Be(ComponentGradeSheetStatus.FacultyConfirmed);
            confirmedDetail.ConfirmationVersion.Should().Be(1);
            confirmedDetail.EligibleBpCount.Should().Be(3);
            confirmedDetail.IneligibleBpCount.Should().Be(1);
        }

        // 9. IMMEDIATELY AFTER FacultyConfirmed:
        //    - Student hv480001 sees ONLY their own confirmed component grades (BP = 8.5, Eligible = true)!
        //    - Slice 3D Homeroom Teacher refreshes & approves Exam Eligibility in 1 step using LIVE confirmed BP from [Grade]!
        await using (var stuAfterConfirmScope = await CreateAuthenticatedScopeAsync(stu1Auth))
        {
            var mediator = stuAfterConfirmScope.ServiceProvider.GetRequiredService<IMediator>();
            var myGrades = await mediator.Send(new GetMyStudentComponentGradesQuery(semesterId));
            myGrades.Should().ContainSingle();
            myGrades[0].CourseOfferingId.Should().Be(coAtpmId);
            myGrades[0].RoundedBp.Should().Be(8.5m);
            myGrades[0].IsBpEligible.Should().BeTrue();
        }

        await using (var hrApproveV1Scope = await CreateAuthenticatedScopeAsync(homeroomB1Auth))
        {
            var mediator = hrApproveV1Scope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new CreateOrRefreshEligibilityReviewCommand(coAtpmId));
            await mediator.Send(new ApproveEligibilityReviewByHomeroomCommand(
                eligReviewV1Id, "Chủ nhiệm B1-D48 phê duyệt tư cách dự thi căn cứ điểm BP Khoa CNTT vừa xác nhận"));

            var approvedEligV1 = await mediator.Send(new GetEligibilityReviewDetailQuery(eligReviewV1Id));
            approvedEligV1.Status.Should().Be(EligibilityApprovalStatus.Approved);
            approvedEligV1.NeedsDataCount.Should().Be(0);
            approvedEligV1.EligibleCount.Should().Be(2);   // stu1 (0% absent, BP 8.5) & stu2 (20.00% absent, BP 5.0)
            approvedEligV1.IneligibleCount.Should().Be(2); // stu3 (22.22% absent > 20%) & stu4 (BP 4.5 < 5.0)
            approvedEligV1.Assessments.Single(a => a.StudentId == stu4Id).ComponentGradeBp.Should().Be(4.5m);
            approvedEligV1.Assessments.Single(a => a.StudentId == stu4Id).Classification.Should().Be(EligibilityClassification.Ineligible);
        }

        // 10. CONTROLLED 3-PARTY SELECTIVE CORRECTION WORKFLOW (FR-GR-005, DEC-ADR-020 #1):
        //     Main Lecturer creates correction request ONLY for stu4 (4.5 -> 6.0) -> Faculty approves -> QLĐT selectively unlocks ONLY stu4!
        Guid corrReqId;
        await using (var mainReqScope = await CreateAuthenticatedScopeAsync(gvMainAuth))
        {
            var mediator = mainReqScope.ServiceProvider.GetRequiredService<IMediator>();
            corrReqId = await mediator.Send(new CreateGradeCorrectionRequestCommand(
                GradeSheetId: atpmSheetId,
                RequestReason: "Cập nhật điểm phúc tra bài giữa học phần tại bộ môn cho học viên HV480004",
                Items:
                [
                    new GradeCorrectionRequestItemInputDto(stu4EntryId, 6.0m, 6.0m, 6.0m, "Điểm sau chấm kiểm tra lại")
                ]));
        }

        // QLĐT trying to reopen BEFORE Faculty approves must fail!
        await using (var qldtPrematureScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtPrematureScope.ServiceProvider.GetRequiredService<IMediator>();
            var prematureAct = () => mediator.Send(new ProcessGradeCorrectionRequestByQldtCommand(
                corrReqId, ApproveToReopen: true, DecisionNote: "Mở sớm trước Khoa"));
            (await prematureAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("CORRECTION_INVALID_QLDT_STATE");
        }

        // Faculty approves request -> PendingQldtReopen
        await using (var cnttApproveReqScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = cnttApproveReqScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ReviewGradeCorrectionRequestByFacultyCommand(
                corrReqId, Approved: true, ReviewNote: "Khoa CNTT đồng ý đề nghị Phòng QLĐT mở khóa riêng HV480004"));
        }

        // QLĐT approves selective reopen with mandatory reason -> PartiallyReopenedForCorrection
        await using (var qldtReopenScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtReopenScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ProcessGradeCorrectionRequestByQldtCommand(
                corrReqId, ApproveToReopen: true, DecisionNote: "Phòng QLĐT mở khóa dòng điểm học viên HV480004 theo phiếu Khoa CNTT đã duyệt"));
        }

        // Verify SELECTIVE ROW UNLOCK (DEC-ADR-020 #1):
        // - stu1 (not in request) STILL sees their confirmed BP = 8.5 in student self-view!
        // - stu4 (unlocked for correction) temporarily does NOT see unconfirmed score in student self-view until Faculty re-confirms!
        await using (var stu1DuringReopen = await CreateAuthenticatedScopeAsync(stu1Auth))
        {
            var mediator = stu1DuringReopen.ServiceProvider.GetRequiredService<IMediator>();
            var s1Grades = await mediator.Send(new GetMyStudentComponentGradesQuery(semesterId));
            s1Grades.Should().ContainSingle(g => g.RoundedBp == 8.5m);
        }

        await using (var stu4DuringReopen = await CreateAuthenticatedScopeAsync(stu4Auth))
        {
            var mediator = stu4DuringReopen.ServiceProvider.GetRequiredService<IMediator>();
            var s4Grades = await mediator.Send(new GetMyStudentComponentGradesQuery(semesterId));
            s4Grades.Should().BeEmpty();
        }

        // Supporting Lecturer attempts to modify stu1 (NOT in correction request) -> MUST FAIL with GRADE_ENTRY_LOCKED_NOT_IN_CORRECTION_REQUEST!
        // Then modifies ONLY stu4 to 6.0 / 6.0 / 6.0 (BP = 6.0) and resubmits to Faculty!
        await using (var subEditCorrScope = await CreateAuthenticatedScopeAsync(gvSubAuth))
        {
            var mediator = subEditCorrScope.ServiceProvider.GetRequiredService<IMediator>();

            var touchLockedRowAct = () => mediator.Send(new SaveComponentGradeEntriesCommand(
                atpmSheetId,
                [new ComponentGradeRowInputDto(stu1EntryId, 9.5m, 9.5m, 9.5m)],
                "Cố sửa học viên ngoài phiếu"));
            (await touchLockedRowAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("GRADE_ENTRY_LOCKED_NOT_IN_CORRECTION_REQUEST");

            await mediator.Send(new SaveComponentGradeEntriesCommand(
                atpmSheetId,
                [new ComponentGradeRowInputDto(stu4EntryId, 6.0m, 6.0m, 6.0m, "Đã cập nhật theo phiếu mở khóa")],
                "Cập nhật điểm sau chấm phúc tra bộ môn"));

            await mediator.Send(new SubmitComponentGradeSheetToFacultyCommand(atpmSheetId, "Trình Khoa xác nhận lại sau sửa điểm HV480004"));
        }

        // CNTT Faculty re-confirms -> ConfirmationVersion = 2, CorrectionRequest = Completed!
        await using (var cnttReconfirmScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = cnttReconfirmScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ConfirmComponentGradeSheetByFacultyCommand(atpmSheetId, "Khoa CNTT xác nhận lại lần 2"));

            var finalDetail = await mediator.Send(new GetComponentGradeSheetDetailQuery(atpmSheetId));
            finalDetail.ComponentStatus.Should().Be(ComponentGradeSheetStatus.FacultyConfirmed);
            finalDetail.ConfirmationVersion.Should().Be(2);
            finalDetail.EligibleBpCount.Should().Be(4);
            finalDetail.IneligibleBpCount.Should().Be(0);
            finalDetail.CorrectionRequests.Should().ContainSingle(r => r.Id == corrReqId && r.Status == GradeCorrectionRequestStatus.Completed);
            finalDetail.ChangeHistories.Should().Contain(h => h.StudentId == stu4Id && h.GradeCorrectionRequestId == corrReqId && h.NewScore == 6.0m);

            // Verify Excel (.xlsx) and PDF (%PDF-1.4) exports
            var xlsxExport = await mediator.Send(new ExportComponentGradeSheetQuery(atpmSheetId, ComponentGradeExportFormat.ExcelXlsx));
            xlsxExport.FileBytes[0].Should().Be((byte)'P');
            xlsxExport.FileBytes[1].Should().Be((byte)'K');

            var pdfExport = await mediator.Send(new ExportComponentGradeSheetQuery(atpmSheetId, ComponentGradeExportFormat.Pdf));
            Encoding.ASCII.GetString(pdfExport.FileBytes, 0, 8).Should().StartWith("%PDF-1.4");
        }

        // 11. Verify Slice 3D Frozen Snapshot v1 is UNTOUCHED (stu4 still 4.5 in v1!), while new Re-evaluation Version v2 picks up stu4's live BP = 6.0!
        await using (var hrReevalScope = await CreateAuthenticatedScopeAsync(homeroomB1Auth))
        {
            var mediator = hrReevalScope.ServiceProvider.GetRequiredService<IMediator>();

            var frozenSnapV1 = await mediator.Send(new GetApprovalSnapshotDetailQuery(eligReviewV1Id));
            frozenSnapV1.StudentItems.Single(s => s.StudentId == stu4Id).ComponentGradeBp.Should().Be(4.5m);

            var eligReviewV2Id = await mediator.Send(new CreateReevaluationVersionCommand(
                eligReviewV1Id, "Cập nhật điểm bộ phận sau khi Khoa CNTT xác nhận lại phiếu sửa điểm HV480004"));
            await mediator.Send(new ApproveEligibilityReviewByHomeroomCommand(eligReviewV2Id, "Chốt bổ sung tư cách dự thi phiên bản 2"));

            var approvedEligV2 = await mediator.Send(new GetEligibilityReviewDetailQuery(eligReviewV2Id));
            approvedEligV2.EligibleCount.Should().Be(3); // stu1, stu2, AND now stu4!
            approvedEligV2.Assessments.Single(a => a.StudentId == stu4Id).ComponentGradeBp.Should().Be(6.0m);
            approvedEligV2.Assessments.Single(a => a.StudentId == stu4Id).Classification.Should().Be(EligibilityClassification.Eligible);
        }

        // 12. Verify GradeChangeHistory Immutability at DbContext level, AuditLogs, and Outbox Notifications
        await using (var verifyInfraScope = _provider.CreateAsyncScope())
        {
            var gradeDb = verifyInfraScope.ServiceProvider.GetRequiredService<GradeDbContext>();
            var auditDb = verifyInfraScope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var notifDb = verifyInfraScope.ServiceProvider.GetRequiredService<NotificationDbContext>();

            var historyRow = await gradeDb.GradeChangeHistories.FirstAsync();
            gradeDb.Entry(historyRow).State = EntityState.Deleted;
            var deleteHistoryAct = () => gradeDb.SaveChangesAsync();
            (await deleteHistoryAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("GRADE_HISTORY_IMMUTABLE");
            gradeDb.ChangeTracker.Clear();

            var auditActions = await auditDb.AuditLogs.Select(a => a.Action).ToListAsync();
            auditActions.Should().Contain(
            [
                "COMPONENT_GRADE_SHEET_CREATED",
                "COMPONENT_GRADES_SAVED",
                "COMPONENT_GRADES_EXCEL_IMPORTED",
                "COMPONENT_GRADE_SHEET_SUBMITTED",
                "COMPONENT_GRADE_SHEET_RETURNED_BY_FACULTY",
                "COMPONENT_GRADE_SHEET_CONFIRMED_BY_FACULTY",
                "GRADE_CORRECTION_REQUEST_CREATED",
                "GRADE_CORRECTION_APPROVED_BY_FACULTY",
                "GRADE_SHEET_REOPENED_FOR_CORRECTION_BY_QLDT",
                "COMPONENT_GRADE_REPORT_EXPORTED"
            ]);

            var outboxTypes = await notifDb.OutboxMessages.Select(o => o.EventType).ToListAsync();
            outboxTypes.Should().Contain(
            [
                "COMPONENT_GRADE_SHEET_SUBMITTED_TO_FACULTY",
                "COMPONENT_GRADE_SHEET_RETURNED_BY_FACULTY",
                "COMPONENT_GRADE_SHEET_CONFIRMED_BY_FACULTY",
                "GRADE_CORRECTION_REQUESTED_BY_LECTURER",
                "GRADE_CORRECTION_APPROVED_BY_FACULTY",
                "GRADE_SHEET_SELECTIVELY_REOPENED_BY_QLDT"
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
