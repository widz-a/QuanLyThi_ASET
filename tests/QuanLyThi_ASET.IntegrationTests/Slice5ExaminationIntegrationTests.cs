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
using QuanLyThi_ASET.Application.Features.Examination;
using QuanLyThi_ASET.Application.Features.Grade;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Examination;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Examination;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Notification;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.IntegrationTests;

public sealed class Slice5ExaminationIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = $"QuanLyThi_ASET_Slice5_{Guid.NewGuid():N}";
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
    public async Task Full_Slice5_Examination_HomeroomSnapshotGate_ThreeDigitSbd_SequentialNoMixRoomAllocation_4DConflicts_DateLockRace_InvigilatorSessionRoomScopeSync_PublishCourseTransition_InPlaceRemoval_RetakeOrdering_Exports_And_ImmutableHistory_Should_Work_EndToEnd()
    {
        // =========================================================================
        // 0. Production starts clean with 0 ExamRooms, 0 Exams, 0 ExamCandidates
        // =========================================================================
        await using (var initScope = _provider.CreateAsyncScope())
        {
            var exDb = initScope.ServiceProvider.GetRequiredService<ExaminationDbContext>();
            (await exDb.ExamRooms.CountAsync()).Should().Be(0);
            (await exDb.Exams.CountAsync()).Should().Be(0);
            (await exDb.ExamCandidates.CountAsync()).Should().Be(0);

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

        // =========================================================================
        // 1. Setup Accounts, Faculties, Lecturers, Staff Invigilators, Classes & Students
        // =========================================================================
        Guid homeroomUserId;
        Guid gvCnttUserId;
        Guid gvAnmUserId;
        Guid invig1UserId;
        Guid invig2UserId;

        await using (var adminScope = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminScope.ServiceProvider.GetRequiredService<IMediator>();

            await mediator.Send(new CreateUserAccountCommand(
                "cb_qldt", "Cán bộ Phòng QLĐT", "qldt@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-QLDT", "QLDT", "Phòng QLĐT", "Chuyên viên QLĐT",
                [SystemRoles.AcademicAffairs],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "ALL", "Toàn Học viện")]));

            await mediator.Send(new CreateUserAccountCommand(
                "cb_pqlhv", "Cán bộ Phòng QLHV", "pqlhv@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-PQLHV", "PQLHV", "Phòng QLHV", "Chuyên viên QLHV",
                [SystemRoles.StudentAffairs],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "ALL", "Toàn Học viện")]));

            homeroomUserId = await mediator.Send(new CreateUserAccountCommand(
                "cb_chunhiem", "Đại úy Chủ nhiệm Lớp", "chunhiem@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-CN-01", "PQLHV", "Phòng QLHV", "Chủ nhiệm lớp",
                [SystemRoles.Invigilator],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            gvCnttUserId = await mediator.Send(new CreateUserAccountCommand(
                "gv_cntt", "Thiếu tá Đặng Quốc Bảo", "gvcntt@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "GV-CNTT-01", "K-CNTT", "Khoa CNTT", "Giảng viên chính",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            gvAnmUserId = await mediator.Send(new CreateUserAccountCommand(
                "gv_anm", "Đại úy Trần Hữu Phúc", "gvanm@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "GV-ANM-01", "K-ANM", "Khoa ANM", "Giảng viên",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            // Staff accounts initially WITHOUT COI_THI role or SessionRoom scopes (to verify DEC-ADR-022 auto-sync!)
            invig1UserId = await mediator.Send(new CreateUserAccountCommand(
                "cb_coithi_1", "Thượng úy Nguyễn Văn Giám Thị 1", "gt1@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-GT-01", "K-CB", "Khoa Cơ bản", "Cán bộ",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));

            invig2UserId = await mediator.Send(new CreateUserAccountCommand(
                "cb_coithi_2", "Thượng úy Lê Thị Giám Thị 2", "gt2@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-GT-02", "K-CB", "Khoa Cơ bản", "Cán bộ",
                [SystemRoles.Lecturer],
                [new ScopeAssignmentSpec(DataScopeType.Institution, null, "STAFF", "Nhân sự")]));
        }

        var qldtAuth = await LoginAsync("cb_qldt", "MatKhau@123");
        var pqlhvAuth = await LoginAsync("cb_pqlhv", "MatKhau@123");

        Guid facCnttId;
        Guid facAnmId;
        Guid lecCnttId;
        Guid lecAnmId;
        Guid semesterId;
        Guid subAtpmId;
        Guid subTacnOralId;
        Guid subTrietEssayId;
        Guid subUnapprovedId;

        await using (var qldtCatalogScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtCatalogScope.ServiceProvider.GetRequiredService<IMediator>();
            facCnttId = await mediator.Send(new CreateFacultyCommand("K-CNTT", "Khoa Công nghệ thông tin", null));
            facAnmId = await mediator.Send(new CreateFacultyCommand("K-ANM", "Khoa An ninh mạng", null));

            lecCnttId = await mediator.Send(new CreateLecturerCommand(
                "GV-CNTT-01", "Thiếu tá Đặng Quốc Bảo", Gender.Male, null, "gvcntt@aset.edu.vn", null,
                facCnttId, "Giảng viên chính", "Thạc sĩ", "ATPM", gvCnttUserId));

            lecAnmId = await mediator.Send(new CreateLecturerCommand(
                "GV-ANM-01", "Đại úy Trần Hữu Phúc", Gender.Male, null, "gvanm@aset.edu.vn", null,
                facAnmId, "Giảng viên", "Thạc sĩ", "ANM", gvAnmUserId));

            var yearId = await mediator.Send(new CreateAcademicYearCommand(
                "2026-2027", "Năm học 2026 - 2027", new DateOnly(2026, 8, 15), new DateOnly(2027, 7, 31), IsCurrent: true));
            semesterId = await mediator.Send(new CreateSemesterCommand(
                yearId, "2026-2027-HK1", "Học kỳ 1 (2026-2027)", 1,
                new DateOnly(2026, 9, 1), new DateOnly(2027, 1, 25), IsCurrent: true));

            subAtpmId = await mediator.Send(new CreateSubjectCommand("ATPM-301", "An toàn phần mềm", facCnttId, false, null));
            subTacnOralId = await mediator.Send(new CreateSubjectCommand("TACN-201", "Tiếng Anh chuyên ngành CNTT", facCnttId, false, null));
            subTrietEssayId = await mediator.Send(new CreateSubjectCommand("TRH-101", "Chuyên đề Tiểu luận CNTT", facCnttId, false, null));
            subUnapprovedId = await mediator.Send(new CreateSubjectCommand("MMT-202", "Mạng máy tính nâng cao", facCnttId, false, null));
        }

        await using (var adminFacScope = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminFacScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new CreateUserAccountCommand(
                "tk_cntt", "Trưởng khoa CNTT", "tkcntt@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-TK-CNTT", "K-CNTT", "Khoa CNTT", "Trưởng khoa CNTT",
                [SystemRoles.Faculty],
                [new ScopeAssignmentSpec(DataScopeType.Faculty, facCnttId, "K-CNTT", "Khoa CNTT")]));
        }

        Guid platoonB1Id;
        Guid platoonB2Id;
        Guid customAnhId;
        Guid stu1AnId;
        Guid stu2DungId;
        Guid stu3HungId;
        Guid stu4QuanId;
        Guid stu5B2BinhId;
        Guid invig1StaffId;
        Guid invig2StaffId;
        Guid invig3UnlinkedStaffId;
        Guid invig4UnlinkedStaffId;

        await using (var pqlhvSetup = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = pqlhvSetup.ServiceProvider.GetRequiredService<IMediator>();

            platoonB1Id = await mediator.Send(new CreateClassCommand("B1-D48", "Trung đội B1-D48", ClassType.Platoon, "D48", null));
            platoonB2Id = await mediator.Send(new CreateClassCommand("B2-D48", "Trung đội B2-D48", ClassType.Platoon, "D48", null));
            customAnhId = await mediator.Send(new CreateClassCommand("ANH-N1", "Lớp Tiếng Anh Nhóm 1", ClassType.Custom, "D48", null));

            var hrStaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-CN-01", "Đại úy Chủ nhiệm Lớp", Gender.Male, null, "chunhiem@aset.edu.vn", null,
                "Phòng QLHV", "Chủ nhiệm lớp", homeroomUserId));

            await mediator.Send(new AssignHomeroomTeacherCommand(platoonB1Id, hrStaffId, "Phân công Chủ nhiệm B1-D48"));
            await mediator.Send(new AssignHomeroomTeacherCommand(platoonB2Id, hrStaffId, "Phân công Chủ nhiệm B2-D48"));
            await mediator.Send(new AssignHomeroomTeacherCommand(customAnhId, hrStaffId, "Phân công Chủ nhiệm ANH-N1"));

            invig1StaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-GT-01", "Thượng úy Nguyễn Văn Giám Thị 1", Gender.Male, null, "gt1@aset.edu.vn", null,
                "Khoa Cơ bản", "Cán bộ coi thi", invig1UserId));

            invig2StaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-GT-02", "Thượng úy Lê Thị Giám Thị 2", Gender.Female, null, "gt2@aset.edu.vn", null,
                "Khoa Cơ bản", "Cán bộ coi thi", invig2UserId));

            // Staff 3 & 4 start WITHOUT linked user accounts (invig3 will get an account AFTER assignment to test DEC-ADR-022 #4!)
            invig3UnlinkedStaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-GT-03", "Trung úy Phạm Văn Giám Thị 3", Gender.Male, null, "gt3@aset.edu.vn", null,
                "Khoa Cơ bản", "Cán bộ coi thi", null));

            invig4UnlinkedStaffId = await mediator.Send(new CreateStaffProfileCommand(
                "CB-GT-04", "Trung úy Vũ Thị Giám Thị 4", Gender.Female, null, "gt4@aset.edu.vn", null,
                "Khoa Cơ bản", "Cán bộ coi thi", null));

            // Create Student 1 & Student 2 accounts (note: Student 1 has DataScopeType.Class on platoonB1Id to verify strict self-only view per commit a4458fe!)
            var stu1UserId = await mediator.Send(new CreateUserAccountCommand(
                "hv480001", "Bùi Quốc An", null, null, "HocVien@123",
                AccountCategory.Student, "HV480001", "B1-D48", "Trung đội B1-D48", "Học viên",
                [SystemRoles.Student],
                [new ScopeAssignmentSpec(DataScopeType.Class, platoonB1Id, "B1-D48", "Trung đội B1-D48")]));

            var stu2UserId = await mediator.Send(new CreateUserAccountCommand(
                "hv480002", "Nguyễn Hoàng Dũng", null, null, "HocVien@123",
                AccountCategory.Student, "HV480002", "B1-D48", "Trung đội B1-D48", "Học viên",
                [SystemRoles.Student],
                [new ScopeAssignmentSpec(DataScopeType.Class, platoonB1Id, "B1-D48", "Trung đội B1-D48")]));

            stu1AnId = await mediator.Send(new CreateStudentCommand(
                "HV480001", "Bùi Quốc An", new DateOnly(2006, 3, 10), Gender.Male, "Hà Nội", null, null, platoonB1Id, stu1UserId));
            stu2DungId = await mediator.Send(new CreateStudentCommand(
                "HV480002", "Nguyễn Hoàng Dũng", new DateOnly(2006, 4, 15), Gender.Male, "Hải Phòng", null, null, platoonB1Id, stu2UserId));
            stu3HungId = await mediator.Send(new CreateStudentCommand(
                "HV480003", "Phạm Tuấn Hùng", new DateOnly(2006, 6, 20), Gender.Male, "Nam Định", null, null, platoonB1Id, null));
            stu4QuanId = await mediator.Send(new CreateStudentCommand(
                "HV480004", "Lê Minh Quân", new DateOnly(2006, 8, 25), Gender.Male, "Nghệ An", null, null, platoonB1Id, null));

            stu5B2BinhId = await mediator.Send(new CreateStudentCommand(
                "HV480005", "Trần Văn Bình", new DateOnly(2006, 5, 12), Gender.Male, "Thanh Hóa", null, null, platoonB2Id, null));

            // Enroll stu1AnId (from B1-D48) and stu5B2BinhId (from B2-D48) into CUSTOM class ANH-N1 (for cross-class student conflict test!)
            await mediator.Send(new AddStudentToCustomClassCommand(customAnhId, stu1AnId, "Xếp lớp Tiếng Anh N1"));
            await mediator.Send(new AddStudentToCustomClassCommand(customAnhId, stu5B2BinhId, "Xếp lớp Tiếng Anh N1"));
        }

        var gvCnttAuth = await LoginAsync("gv_cntt", "MatKhau@123");
        var tkCnttAuth = await LoginAsync("tk_cntt", "MatKhau@123");
        var homeroomAuth = await LoginAsync("cb_chunhiem", "MatKhau@123");
        var stu1Auth = await LoginAsync("hv480001", "HocVien@123");
        var stu2Auth = await LoginAsync("hv480002", "HocVien@123");

        // =========================================================================
        // 2. Open Course Offerings & Complete Full Upstream Chain (Slice 3A -> 3B -> 4 -> 3D Homeroom Approval)
        // =========================================================================
        Guid coAtpmB1Id;
        Guid coAtpmB2Id;
        Guid coTacnCustomOralId;
        Guid coTrietB1EssayId;
        Guid coUnapprovedB1Id;

        await using (var qldtOpenScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtOpenScope.ServiceProvider.GetRequiredService<IMediator>();

            coAtpmB1Id = await mediator.Send(new OpenCourseOfferingCommand("HP-ATPM-B1", semesterId, subAtpmId, platoonB1Id, lecCnttId, []));
            coAtpmB2Id = await mediator.Send(new OpenCourseOfferingCommand("HP-ATPM-B2", semesterId, subAtpmId, platoonB2Id, lecCnttId, []));
            coTacnCustomOralId = await mediator.Send(new OpenCourseOfferingCommand("HP-TACN-N1", semesterId, subTacnOralId, customAnhId, lecCnttId, []));
            coTrietB1EssayId = await mediator.Send(new OpenCourseOfferingCommand("HP-TRH-B1", semesterId, subTrietEssayId, platoonB1Id, lecCnttId, []));
            coUnapprovedB1Id = await mediator.Send(new OpenCourseOfferingCommand("HP-MMT-B1", semesterId, subUnapprovedId, platoonB1Id, lecCnttId, []));

            // Also schedule an uncancelled Slice 3A lesson on 2027-01-10 for B1-D48 in room P.101 to verify DEC-ADR-023 #2 non-blocking TimetableAdvisoryWarnings!
            await mediator.Send(new UpsertTeachingSchedulePlanCommand(coUnapprovedB1Id, TargetPlannedPeriods: 30, Notes: "Kế hoạch 30 tiết"));
            await mediator.Send(new CreateScheduledLessonCommand(
                coUnapprovedB1Id, new DateOnly(2027, 1, 10), 1, 4, lecCnttId, [], "P.101", "Buổi ôn tập trên TKB trùng ngày thi", RepeatWeeksCount: 1));
        }

        await PrepareAndHomeroomApproveOfferingAsync(
            coAtpmB1Id,
            [stu1AnId, stu2DungId, stu3HungId, stu4QuanId],
            new DateOnly(2026, 10, 5),
            "P.301",
            lecCnttId,
            qldtAuth,
            gvCnttAuth,
            tkCnttAuth,
            homeroomAuth);

        await PrepareAndHomeroomApproveOfferingAsync(
            coAtpmB2Id,
            [stu5B2BinhId],
            new DateOnly(2026, 10, 6),
            "P.302",
            lecCnttId,
            qldtAuth,
            gvCnttAuth,
            tkCnttAuth,
            homeroomAuth);

        await PrepareAndHomeroomApproveOfferingAsync(
            coTacnCustomOralId,
            [stu1AnId, stu5B2BinhId],
            new DateOnly(2026, 10, 7),
            "P.303",
            lecCnttId,
            qldtAuth,
            gvCnttAuth,
            tkCnttAuth,
            homeroomAuth);

        await PrepareAndHomeroomApproveOfferingAsync(
            coTrietB1EssayId,
            [stu1AnId, stu2DungId, stu3HungId, stu4QuanId],
            new DateOnly(2026, 10, 8),
            "P.304",
            lecCnttId,
            qldtAuth,
            gvCnttAuth,
            tkCnttAuth,
            homeroomAuth);

        // =========================================================================
        // 3. Create Fixed Exam Rooms, Create EndOfCourse Exam, Enforce Homeroom Snapshot Gate & 1-Class-Per-SubjectExam Rule
        // =========================================================================
        Guid room101Cap2Id;
        Guid room102Cap2Id;
        Guid room201Cap10Id;
        Guid examId;
        Guid seAtpmB1Id;
        Guid seTacnOralId;
        Guid seTrietEssayId;

        await using (var qldtExamScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtExamScope.ServiceProvider.GetRequiredService<IMediator>();

            room101Cap2Id = await mediator.Send(new CreateExamRoomCommand("P.101", "Phòng thi 101", "Tầng 1 – Giảng đường H1", Capacity: 2, "Phòng 2 chỗ kiểm thử tách phòng"));
            room102Cap2Id = await mediator.Send(new CreateExamRoomCommand("P.102", "Phòng thi 102", "Tầng 1 – Giảng đường H1", Capacity: 2, "Phòng 2 chỗ kiểm thử tách phòng"));
            room201Cap10Id = await mediator.Send(new CreateExamRoomCommand("P.201", "Phòng thi 201", "Tầng 2 – Giảng đường H1", Capacity: 10, "Phòng 10 chỗ"));

            examId = await mediator.Send(new CreateExamCommand(
                Code: "KT-KTHP-HK1-2026",
                Name: "Kỳ thi kết thúc học phần Học kỳ 1 năm học 2026–2027",
                SemesterId: semesterId,
                ExamType: ExamType.EndOfCourse,
                StartDate: new DateOnly(2027, 1, 8),
                EndDate: new DateOnly(2027, 1, 20),
                Description: "Đợt thi chính thức HK1"));

            // Unapproved offering coUnapprovedB1Id MUST NOT appear in approved offerings & MUST be blocked with EXAM_MISSING_HOMEROOM_APPROVED_SNAPSHOT
            var approvedOptions = await mediator.Send(new GetApprovedOfferingsForExamQuery(semesterId, examId));
            approvedOptions.Select(o => o.CourseOfferingId).Should().Contain([coAtpmB1Id, coAtpmB2Id, coTacnCustomOralId, coTrietB1EssayId]);
            approvedOptions.Select(o => o.CourseOfferingId).Should().NotContain(coUnapprovedB1Id);

            var unapprovedAddAct = () => mediator.Send(new AddSubjectExamCommand(examId, coUnapprovedB1Id, ExamFormat.Written, 90));
            (await unapprovedAddAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("EXAM_MISSING_HOMEROOM_APPROVED_SNAPSHOT");

            // Add Written (B1-D48, 4 students), Oral (CUSTOM ANH-N1, 2 students), and Essay (B1-D48, 4 students, no physical room)
            seAtpmB1Id = await mediator.Send(new AddSubjectExamCommand(examId, coAtpmB1Id, ExamFormat.Written, 90, "Đề đóng"));
            seTacnOralId = await mediator.Send(new AddSubjectExamCommand(examId, coTacnCustomOralId, ExamFormat.Oral, 60, "Thi vấn đáp trực tiếp"));
            seTrietEssayId = await mediator.Send(new AddSubjectExamCommand(examId, coTrietB1EssayId, ExamFormat.Essay, 120, "Nộp tiểu luận"));

            // Adding the same CourseOffering twice to the same Exam MUST fail (FR-EX-006: never split 1 class into 2 sessions of the same subject)
            var duplicateOfferingAct = () => mediator.Send(new AddSubjectExamCommand(examId, coAtpmB1Id, ExamFormat.Written, 90));
            (await duplicateOfferingAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("SUBJECT_EXAM_ALREADY_EXISTS_IN_EXAM");
        }

        // =========================================================================
        // 4. Sequential Room Allocation, 3-Digit SBD ("001".."004"), Non-Blocking Slice 3A Timetable Advisory, & 4-D Hard Conflict Checks
        // =========================================================================
        Guid p101SessionRoomId;
        Guid p102SessionRoomId;

        await using (var qldtScheduleScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtScheduleScope.ServiceProvider.GetRequiredService<IMediator>();

            // 4a. Schedule HP-ATPM-B1 (4 candidates) on 2027-01-10 07:30-09:00 across P.101 (cap 2) and P.102 (cap 2):
            //     Notice 2027-01-10 has an uncancelled Slice 3A ScheduledLesson for B1-D48 in P.101 -> MUST succeed AND return TimetableAdvisoryWarnings (DEC-ADR-023 #2)!
            var atpmScheduleResult = await mediator.Send(new ScheduleSessionAndAllocateRoomsCommand(
                SubjectExamId: seAtpmB1Id,
                SessionDate: new DateOnly(2027, 1, 10),
                StartTime: new TimeOnly(7, 30),
                EndTime: new TimeOnly(9, 0),
                SelectedExamRoomIds: [room101Cap2Id, room102Cap2Id],
                SessionNotes: "Ca sáng 1"));

            atpmScheduleResult.HasBlockingConflicts.Should().BeFalse();
            atpmScheduleResult.TimetableAdvisoryWarnings.Should().NotBeEmpty("Slice 3A timetable overlap on exam date must emit non-blocking advisory warnings");

            var detailAfterAtpm = await mediator.Send(new GetExamDetailQuery(examId));
            var atpmDto = detailAfterAtpm.SubjectExams.Single(s => s.Id == seAtpmB1Id);
            atpmDto.Rooms.Should().HaveCount(2);

            var room1Dto = atpmDto.Rooms.Single(r => r.RoomOrderNumber == 1);
            var room2Dto = atpmDto.Rooms.Single(r => r.RoomOrderNumber == 2);
            p101SessionRoomId = room1Dto.Id;
            p102SessionRoomId = room2Dto.Id;

            room1Dto.RoomCode.Should().Be("P.101");
            room1Dto.AssignedCandidateCount.Should().Be(2);
            room1Dto.FirstSbd.Should().Be("001");
            room1Dto.LastSbd.Should().Be("002");

            room2Dto.RoomCode.Should().Be("P.102");
            room2Dto.AssignedCandidateCount.Should().Be(2);
            room2Dto.FirstSbd.Should().Be("003");
            room2Dto.LastSbd.Should().Be("004");

            // 4b. CONFLICT DIMENSION #2 (Cross-Class Student Overlap):
            //     Schedule CUSTOM class HP-TACN-N1 (which shares stu1AnId with B1-D48!) in a DIFFERENT room (P.201) at overlapping time 08:30-09:30 on 2027-01-10 -> MUST FAIL!
            var studentOverlapAct = () => mediator.Send(new ScheduleSessionAndAllocateRoomsCommand(
                SubjectExamId: seTacnOralId,
                SessionDate: new DateOnly(2027, 1, 10),
                StartTime: new TimeOnly(8, 30),
                EndTime: new TimeOnly(9, 30),
                SelectedExamRoomIds: [room201Cap10Id]));

            (await studentOverlapAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("EXAM_SCHEDULE_CONFLICT");

            // Schedule HP-TACN-N1 at non-overlapping afternoon slot 13:30-15:00 on 2027-01-10 in P.201 -> SUCCEEDS!
            await mediator.Send(new ScheduleSessionAndAllocateRoomsCommand(
                SubjectExamId: seTacnOralId,
                SessionDate: new DateOnly(2027, 1, 10),
                StartTime: new TimeOnly(13, 30),
                EndTime: new TimeOnly(15, 0),
                SelectedExamRoomIds: [room201Cap10Id]));

            // Schedule Essay subject exam (no physical rooms!) on 2027-01-11 08:00-10:00 -> SUCCEEDS!
            await mediator.Send(new ScheduleSessionAndAllocateRoomsCommand(
                SubjectExamId: seTrietEssayId,
                SessionDate: new DateOnly(2027, 1, 11),
                StartTime: new TimeOnly(8, 0),
                EndTime: new TimeOnly(10, 0),
                SelectedExamRoomIds: []));

            // 4c. CONFLICT DIMENSION #3 (Invigilator Overlap across two rooms in same session):
            //     Assigning invig1StaffId to BOTH P.101 and P.102 in HP-ATPM-B1 MUST FAIL with EXAM_SCHEDULE_CONFLICT!
            var invigOverlapAct = () => mediator.Send(new AssignSessionRoomStaffingCommand(
                SubjectExamId: seAtpmB1Id,
                RoomStaffings:
                [
                    new SessionRoomStaffingInputDto(p101SessionRoomId, invig1StaffId, invig2StaffId),
                    new SessionRoomStaffingInputDto(p102SessionRoomId, invig1StaffId, invig3UnlinkedStaffId)
                ]));

            (await invigOverlapAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("INVIGILATOR_DOUBLE_BOOKED_SAME_SESSION");

            // Assign distinct invigilators: P.101 gets (invig1, invig2), P.102 gets (invig3Unlinked, invig4Unlinked) -> SUCCEEDS!
            await mediator.Send(new AssignSessionRoomStaffingCommand(
                SubjectExamId: seAtpmB1Id,
                RoomStaffings:
                [
                    new SessionRoomStaffingInputDto(p101SessionRoomId, invig1StaffId, invig2StaffId),
                    new SessionRoomStaffingInputDto(p102SessionRoomId, invig3UnlinkedStaffId, invig4UnlinkedStaffId)
                ]));

            // 4d. ORAL EXAM FACULTY LECTURER RULE (FR-EX-013):
            //     1) Attempting PublishExamCommand before staffing the Oral exam room fails with EXAM_PUBLISH_MISSING_INVIGILATORS;
            //        assigning 2 invigilators WITHOUT any oral lecturer fails immediately with ORAL_EXAM_LECTURER_REQUIRED!
            var tacnRoomId = (await mediator.Send(new GetExamDetailQuery(examId)))
                .SubjectExams.Single(s => s.Id == seTacnOralId).Rooms.Single().Id;

            var publishUnstaffedAct = () => mediator.Send(new PublishExamCommand(examId));
            (await publishUnstaffedAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("EXAM_PUBLISH_MISSING_INVIGILATORS");

            var missingOralAct = () => mediator.Send(new AssignSessionRoomStaffingCommand(
                SubjectExamId: seTacnOralId,
                RoomStaffings:
                [
                    new SessionRoomStaffingInputDto(tacnRoomId, invig1StaffId, invig2StaffId, RequiredOralLecturerIds: [])
                ]));

            (await missingOralAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("ORAL_EXAM_LECTURER_REQUIRED");

            //     2) Assigning a lecturer from WRONG faculty (lecAnmId from K-ANM instead of K-CNTT) MUST FAIL with ORAL_LECTURER_WRONG_FACULTY!
            var wrongFacultyOralAct = () => mediator.Send(new AssignSessionRoomStaffingCommand(
                SubjectExamId: seTacnOralId,
                RoomStaffings:
                [
                    new SessionRoomStaffingInputDto(tacnRoomId, invig1StaffId, invig2StaffId, RequiredOralLecturerIds: [lecAnmId])
                ]));

            (await wrongFacultyOralAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("ORAL_LECTURER_WRONG_FACULTY");

            //     3) Assigning lecCnttId (from teaching faculty K-CNTT) SUCCEEDS!
            await mediator.Send(new AssignSessionRoomStaffingCommand(
                SubjectExamId: seTacnOralId,
                RoomStaffings:
                [
                    new SessionRoomStaffingInputDto(tacnRoomId, invig1StaffId, invig2StaffId, RequiredOralLecturerIds: [lecCnttId])
                ]));
        }

        // =========================================================================
        // 5. CONCURRENT RACE CONDITION TEST (ExamScheduleDateLock via sp_getapplock):
        //    Two parallel QLĐT requests simultaneously try to book Room P.201 on 2027-01-14 08:00-09:30 ->
        //    Exactly ONE succeeds and ONE fails with EXAM_SCHEDULE_CONFLICT (zero double-booking!)
        // =========================================================================
        Guid raceExamId;
        Guid raceSeB1Id;
        Guid raceSeB2Id;
        await using (var raceSetupScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = raceSetupScope.ServiceProvider.GetRequiredService<IMediator>();
            raceExamId = await mediator.Send(new CreateExamCommand(
                "KT-RACE-TEST", "Kỳ thi kiểm thử xung đột đồng thời", semesterId, ExamType.Improvement,
                new DateOnly(2027, 1, 13), new DateOnly(2027, 1, 16)));

            raceSeB1Id = await mediator.Send(new AddSubjectExamCommand(raceExamId, coAtpmB1Id, ExamFormat.Written, 90));
            raceSeB2Id = await mediator.Send(new AddSubjectExamCommand(raceExamId, coAtpmB2Id, ExamFormat.Written, 90));
        }

        var barrier = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<Exception?> TryConcurrentScheduleAsync(Guid subjectExamId)
        {
            await using var scope = await CreateAuthenticatedScopeAsync(qldtAuth);
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            await barrier.Task;
            try
            {
                await mediator.Send(new ScheduleSessionAndAllocateRoomsCommand(
                    SubjectExamId: subjectExamId,
                    SessionDate: new DateOnly(2027, 1, 14),
                    StartTime: new TimeOnly(8, 0),
                    EndTime: new TimeOnly(9, 30),
                    SelectedExamRoomIds: [room201Cap10Id]));
                return null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        var t1 = Task.Run(() => TryConcurrentScheduleAsync(raceSeB1Id));
        var t2 = Task.Run(() => TryConcurrentScheduleAsync(raceSeB2Id));
        barrier.SetResult();
        var raceOutcomes = await Task.WhenAll(t1, t2);

        raceOutcomes.Count(e => e is null).Should().Be(1, "exactly one concurrent officer must win the date-locked room slot");
        raceOutcomes.OfType<DomainException>().Should().ContainSingle()
            .Which.ErrorCode.Should().Be("EXAM_SCHEDULE_CONFLICT");

        await using (var qldtCancelRaceScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtCancelRaceScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new CancelExamCommand(raceExamId, "Hoàn tất kiểm thử đồng thời"));
        }

        // =========================================================================
        // 6. DEC-ADR-022 COI_THI + DataScopeType.SessionRoom AUTO-SYNC (Existing Account AND Newly Provisioned Account!)
        //    + Pre-Publish Invisibility + Publish Auto-Transitioning CourseOffering.Status -> Examination (DEC-ADR-023 #3)
        // =========================================================================
        // Provision an account for invig3UnlinkedStaffId via ADMIN AFTER they were already assigned to P.102 ->
        // Even when created only with [SystemRoles.Lecturer] and empty scopes, IdentityAccountService MUST automatically grant
        // BOTH COI_THI role AND DataScopeType.SessionRoom(p102SessionRoomId) from their active InvigilatorAssignment (DEC-ADR-022 #4)!
        await using (var adminCreateInvig3Scope = await CreateAuthenticatedScopeAsync(adminAuth))
        {
            var mediator = adminCreateInvig3Scope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new CreateUserAccountCommand(
                "cb_coithi_3", "Trung úy Phạm Văn Giám Thị 3", "gt3@aset.edu.vn", null, "MatKhau@123",
                AccountCategory.Staff, "CB-GT-03", "K-CB", "Khoa Cơ bản", "Cán bộ coi thi",
                [SystemRoles.Lecturer],
                [],
                LinkedStaffId: invig3UnlinkedStaffId));
        }

        var invig1Auth = await LoginAsync("cb_coithi_1", "MatKhau@123");
        var invig3Auth = await LoginAsync("cb_coithi_3", "MatKhau@123");

        await using (var verifyScopesDb = _provider.CreateAsyncScope())
        {
            var idDb = verifyScopesDb.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var invig1Scopes = await idDb.UserDataScopes
                .Where(s => s.UserId == invig1UserId && s.IsActive && s.ScopeType == DataScopeType.SessionRoom)
                .Select(s => s.TargetEntityId)
                .ToListAsync();
            invig1Scopes.Should().Contain(p101SessionRoomId);
            invig1Scopes.Should().NotContain(p102SessionRoomId);

            var invig3Scopes = await idDb.UserDataScopes
                .Where(s => s.UserId == invig3Auth.UserId!.Value && s.IsActive && s.ScopeType == DataScopeType.SessionRoom)
                .Select(s => s.TargetEntityId)
                .ToListAsync();
            invig3Scopes.Should().ContainSingle().Which.Should().Be(p102SessionRoomId);
        }

        // BEFORE PublishExamCommand: Student & Invigilator MUST NOT see Draft exam schedule!
        await using (var prePubStuScope = await CreateAuthenticatedScopeAsync(stu1Auth))
        {
            var mediator = prePubStuScope.ServiceProvider.GetRequiredService<IMediator>();
            (await mediator.Send(new GetMyStudentExamScheduleQuery(semesterId))).Should().BeEmpty();
        }
        await using (var prePubInvigScope = await CreateAuthenticatedScopeAsync(invig3Auth))
        {
            var mediator = prePubInvigScope.ServiceProvider.GetRequiredService<IMediator>();
            (await mediator.Send(new GetMyAssignedExamDutiesQuery(semesterId))).Should().BeEmpty();
        }

        // OFFICIAL PUBLISH!
        await using (var qldtPublishScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtPublishScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new PublishExamCommand(examId, "Công bố chính thức lịch thi HK1"));
        }

        // Verify DEC-ADR-023 #3: CourseOfferings in EndOfCourse exam transitioned to CourseOfferingStatus.Examination!
        await using (var verifyCoStatusScope = _provider.CreateAsyncScope())
        {
            var aDb = verifyCoStatusScope.ServiceProvider.GetRequiredService<AcademicDbContext>();
            var coAtpm = await aDb.CourseOfferings.SingleAsync(c => c.Id == coAtpmB1Id);
            coAtpm.Status.Should().Be(CourseOfferingStatus.Examination);
        }

        // AFTER PublishExamCommand:
        // - Student 1 (hv480001) sees ONLY their own 3 subject exams (with SBD "001" in P.101 for ATPM) and is BLOCKED from GetExamDetailQuery!
        await using (var postPubStuScope = await CreateAuthenticatedScopeAsync(stu1Auth))
        {
            var mediator = postPubStuScope.ServiceProvider.GetRequiredService<IMediator>();
            var mySchedules = await mediator.Send(new GetMyStudentExamScheduleQuery(semesterId));
            mySchedules.Should().HaveCount(3);
            var myAtpm = mySchedules.Single(s => s.CourseOfferingCode == "HP-ATPM-B1");
            myAtpm.CandidateNumberSbd.Should().Be("001");
            myAtpm.RoomDisplay.Should().Contain("P.101");

            var forbiddenDetailAct = () => mediator.Send(new GetExamDetailQuery(examId));
            await forbiddenDetailAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // - Invigilator 3 (cb_coithi_3, COI_THI only on P.102) sees ONLY room P.102 and ONLY candidates 003 & 004 (never P.101 or Oral exam!)
        await using (var postPubInvig3Scope = await CreateAuthenticatedScopeAsync(invig3Auth))
        {
            var mediator = postPubInvig3Scope.ServiceProvider.GetRequiredService<IMediator>();
            var duties = await mediator.Send(new GetMyAssignedExamDutiesQuery(semesterId));
            duties.Should().ContainSingle();
            duties[0].RoomCode.Should().Be("P.102");

            var scopedDetail = await mediator.Send(new GetExamDetailQuery(examId));
            scopedDetail.SubjectExams.Should().ContainSingle().Which.Id.Should().Be(seAtpmB1Id);
            scopedDetail.SubjectExams[0].Rooms.Should().ContainSingle().Which.RoomCode.Should().Be("P.102");
            scopedDetail.SubjectExams[0].Candidates.Select(c => c.CandidateNumberSbd).Should().Equal("003", "004");
        }

        // =========================================================================
        // 7. POST-PUBLISH RESCHEDULE (Reason + Before/After History) AND IN-PLACE INELIGIBILITY REMOVAL
        //    BOTH AT EXAM START (StartExamInProgressCommand) AND AFTER EXAM START (InProgress)!
        // =========================================================================
        await using (var postPubAdjustScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = postPubAdjustScope.ServiceProvider.GetRequiredService<IMediator>();

            // Post-publish reschedule WITHOUT reason MUST fail with EXAM_POST_PUBLISH_REASON_REQUIRED
            var noReasonRescheduleAct = () => mediator.Send(new ScheduleSessionAndAllocateRoomsCommand(
                SubjectExamId: seAtpmB1Id,
                SessionDate: new DateOnly(2027, 1, 10),
                StartTime: new TimeOnly(7, 45),
                EndTime: new TimeOnly(9, 15),
                SelectedExamRoomIds: [room101Cap2Id, room102Cap2Id],
                PostPublishReason: null));

            (await noReasonRescheduleAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("EXAM_POST_PUBLISH_REASON_REQUIRED");

            // Post-publish reschedule WITH reason SUCCEEDS and logs PostPublishScheduleAdjusted with Before/After JSON
            await mediator.Send(new ScheduleSessionAndAllocateRoomsCommand(
                SubjectExamId: seAtpmB1Id,
                SessionDate: new DateOnly(2027, 1, 10),
                StartTime: new TimeOnly(7, 45),
                EndTime: new TimeOnly(9, 15),
                SelectedExamRoomIds: [room101Cap2Id, room102Cap2Id],
                PostPublishReason: "Điều chỉnh lùi 15 phút do thời tiết sương mù buổi sáng"));
        }

        // 7a. PQLHV places stu1AnId (SBD "001" in P.101) OnLeave while Exam is Published ->
        //     StartExamInProgressCommand automatically withdraws stu1AnId IN-PLACE without shifting stu2DungId ("002" in P.101)!
        await using (var pqlhvLeave1Scope = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = pqlhvLeave1Scope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ChangeStudentStatusCommand(
                stu1AnId, StudentStatus.OnLeave, new DateOnly(2027, 1, 9), "Bảo lưu đột xuất trước ngày thi"));
        }

        await using (var qldtStartExamScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtStartExamScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new StartExamInProgressCommand(examId));

            var detailInProgress = await mediator.Send(new GetExamDetailQuery(examId));
            detailInProgress.Status.Should().Be(ExamStatus.InProgress);

            var atpm = detailInProgress.SubjectExams.Single(s => s.Id == seAtpmB1Id);
            atpm.ActiveCandidateCount.Should().Be(3);
            atpm.RemovedCandidateCount.Should().Be(1);

            var p101 = atpm.Rooms.Single(r => r.RoomCode == "P.101");
            p101.AssignedCandidateCount.Should().Be(1);
            p101.FirstSbd.Should().Be("002");
            p101.LastSbd.Should().Be("002");

            var removedStu1 = atpm.Candidates.Single(c => c.StudentId == stu1AnId);
            removedStu1.EligibilityStatus.Should().Be(ExamCandidateStatus.RemovedIneligible);
            removedStu1.PreviousRoomCode.Should().Be("P.101");
            removedStu1.CandidateNumberSbd.Should().Be("001");

            var intactStu2 = atpm.Candidates.Single(c => c.StudentId == stu2DungId);
            intactStu2.EligibilityStatus.Should().Be(ExamCandidateStatus.EligibleActive);
            intactStu2.AssignedRoomCode.Should().Be("P.101");
            intactStu2.CandidateNumberSbd.Should().Be("002");
        }

        // 7b. AFTER EXAM START (Exam.Status == InProgress):
        //     PQLHV places stu3HungId (SBD "003" in P.102) OnLeave -> ReconcileExamCandidatesEligibilityCommand withdraws stu3HungId IN-PLACE
        //     while stu4QuanId keeps P.102 and SBD "004" intact (DEC-ADR-020 #3)!
        await using (var pqlhvSuspend3Scope = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = pqlhvSuspend3Scope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new ChangeStudentStatusCommand(
                stu3HungId, StudentStatus.OnLeave, new DateOnly(2027, 1, 10), "Bảo lưu phát sinh trong đợt thi"));
        }

        await using (var qldtReconcileInProgressScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtReconcileInProgressScope.ServiceProvider.GetRequiredService<IMediator>();
            var recResult = await mediator.Send(new ReconcileExamCandidatesEligibilityCommand(examId, "Đối soát phát sinh trong đợt thi"));
            recResult.RemovedCandidatesCount.Should().BeGreaterThanOrEqualTo(1);

            var detailAfterRec = await mediator.Send(new GetExamDetailQuery(examId));
            var atpm = detailAfterRec.SubjectExams.Single(s => s.Id == seAtpmB1Id);
            atpm.ActiveCandidateCount.Should().Be(2);
            atpm.RemovedCandidateCount.Should().Be(2);

            var p102 = atpm.Rooms.Single(r => r.RoomCode == "P.102");
            p102.AssignedCandidateCount.Should().Be(1);
            p102.FirstSbd.Should().Be("004");
            p102.LastSbd.Should().Be("004");

            var intactStu4 = atpm.Candidates.Single(c => c.StudentId == stu4QuanId);
            intactStu4.EligibilityStatus.Should().Be(ExamCandidateStatus.EligibleActive);
            intactStu4.AssignedRoomCode.Should().Be("P.102");
            intactStu4.CandidateNumberSbd.Should().Be("004");
        }

        // Verify Student 2 still sees their intact SBD "002" & P.101, while Student 1 sees RemovedIneligible with reason
        await using (var stu2VerifyScope = await CreateAuthenticatedScopeAsync(stu2Auth))
        {
            var mediator = stu2VerifyScope.ServiceProvider.GetRequiredService<IMediator>();
            var stu2Schedules = await mediator.Send(new GetMyStudentExamScheduleQuery(semesterId));
            var stu2Atpm = stu2Schedules.Single(s => s.CourseOfferingCode == "HP-ATPM-B1");
            stu2Atpm.EligibilityStatus.Should().Be(ExamCandidateStatus.EligibleActive);
            stu2Atpm.CandidateNumberSbd.Should().Be("002");
            stu2Atpm.RoomDisplay.Should().Contain("P.101");
        }

        // =========================================================================
        // 8. RETAKE EXAM VIETNAMESE-NAME SBD ORDERING (FR-EX-011), EXCEL & PDF EXPORTS,
        //    IMMUTABLE ExamScheduleChangeHistory, AuditLogs & OutboxMessages
        // =========================================================================
        await using (var qldtRetakeAndExportScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtRetakeAndExportScope.ServiceProvider.GetRequiredService<IMediator>();

            // Restore stu1 & stu3 back to Studying so all 4 B1-D48 students (An, Dũng, Hùng, Quân) enter Retake exam for Vietnamese name order proof!
            await using (var pqlhvRestoreScope = await CreateAuthenticatedScopeAsync(pqlhvAuth))
            {
                var pMed = pqlhvRestoreScope.ServiceProvider.GetRequiredService<IMediator>();
                await pMed.Send(new ChangeStudentStatusCommand(stu1AnId, StudentStatus.Studying, new DateOnly(2027, 1, 21), "Trở lại học tập"));
                await pMed.Send(new ChangeStudentStatusCommand(stu3HungId, StudentStatus.Studying, new DateOnly(2027, 1, 21), "Hết thời hạn đình chỉ"));
            }

            var retakeExamId = await mediator.Send(new CreateExamCommand(
                "KT-THILAI-HK1-2026", "Kỳ thi lại kết thúc học phần HK1", semesterId, ExamType.Retake,
                new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 5)));

            // Pass stu4 (Quân), stu3 (Hùng), stu2 (Dũng), stu1 (An) -> Retake MUST sort by Vietnamese GivenName: An (001), Dũng (002), Hùng (003), Quân (004)!
            var retakeSeId = await mediator.Send(new AddSubjectExamCommand(
                ExamId: retakeExamId,
                CourseOfferingId: coAtpmB1Id,
                ExamFormat: ExamFormat.Written,
                DurationMinutes: 90,
                Notes: "Thi lại",
                ExplicitRetakeOrSupplementaryStudentIds: [stu4QuanId, stu3HungId, stu2DungId, stu1AnId]));

            var retakeDetail = await mediator.Send(new GetExamDetailQuery(retakeExamId));
            var retakeCandidates = retakeDetail.SubjectExams.Single(s => s.Id == retakeSeId).Candidates
                .OrderBy(c => c.CandidateOrderNumber)
                .ToList();

            retakeCandidates.Select(c => (c.StudentId, c.CandidateNumberSbd)).Should().Equal(
                (stu1AnId, "001"),
                (stu2DungId, "002"),
                (stu3HungId, "003"),
                (stu4QuanId, "004"));

            // Excel (.xlsx) & PDF (%PDF-1.4) export verification
            var excelExport = await mediator.Send(new ExportExamScheduleOrRoomRosterQuery(examId, null, null, ExamExportFormat.ExcelXlsx));
            excelExport.FileName.Should().EndWith(".xlsx");
            excelExport.FileBytes[0].Should().Be((byte)'P');
            excelExport.FileBytes[1].Should().Be((byte)'K');

            var pdfExport = await mediator.Send(new ExportExamScheduleOrRoomRosterQuery(examId, seAtpmB1Id, null, ExamExportFormat.Pdf));
            pdfExport.FileName.Should().EndWith(".pdf");
            Encoding.ASCII.GetString(pdfExport.FileBytes, 0, 8).Should().Be("%PDF-1.4");
        }

        // Verify ExamScheduleChangeHistory immutability (EXAM_HISTORY_IMMUTABLE), AuditLogs & OutboxMessages
        await using (var finalVerifyScope = _provider.CreateAsyncScope())
        {
            var exDb = finalVerifyScope.ServiceProvider.GetRequiredService<ExaminationDbContext>();
            var auditDb = finalVerifyScope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var notifDb = finalVerifyScope.ServiceProvider.GetRequiredService<NotificationDbContext>();

            var historyRow = await exDb.ExamScheduleChangeHistories.FirstAsync();
            exDb.ExamScheduleChangeHistories.Remove(historyRow);
            var tamperAct = () => exDb.SaveChangesAsync();
            (await tamperAct.Should().ThrowAsync<DomainException>())
                .Which.ErrorCode.Should().Be("EXAM_HISTORY_IMMUTABLE");

            var auditActions = await auditDb.AuditLogs.Select(a => a.Action).ToListAsync();
            auditActions.Should().Contain(
            [
                "EXAM_ROOM_CREATED",
                "EXAM_CREATED",
                "SUBJECT_EXAM_ADDED_WITH_SBD",
                "EXAM_SESSION_AND_ROOMS_ALLOCATED",
                "EXAM_ROOM_STAFFING_ASSIGNED",
                "EXAM_PUBLISHED",
                "EXAM_SCHEDULE_ADJUSTED_POST_PUBLISH",
                "EXAM_STARTED_IN_PROGRESS",
                "EXAM_CANDIDATE_REMOVED_INELIGIBLE",
                "EXAM_SCHEDULE_REPORT_EXPORTED"
            ]);

            var outboxTypes = await notifDb.OutboxMessages.Select(o => o.EventType).ToListAsync();
            outboxTypes.Should().Contain(
            [
                "EXAM_SCHEDULE_PUBLISHED",
                "EXAM_SCHEDULE_ADJUSTED_AFTER_PUBLISH",
                "EXAM_CANDIDATE_REMOVED_INELIGIBLE"
            ]);
        }
    }

    private async Task PrepareAndHomeroomApproveOfferingAsync(
        Guid courseOfferingId,
        IReadOnlyList<Guid> studentIds,
        DateOnly lessonDate,
        string roomName,
        Guid lecturerId,
        AuthenticationOutcomeDto qldtAuth,
        AuthenticationOutcomeDto lecturerAuth,
        AuthenticationOutcomeDto facultyAuth,
        AuthenticationOutcomeDto homeroomAuth)
    {
        IReadOnlyList<Guid> slots;
        await using (var qldtScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new UpsertTeachingSchedulePlanCommand(courseOfferingId, TargetPlannedPeriods: 30, Notes: "Kế hoạch 30 tiết"));
            slots = await mediator.Send(new CreateScheduledLessonCommand(
                courseOfferingId, lessonDate, 1, 5, lecturerId, [], roomName, "Bài giảng chính khóa", RepeatWeeksCount: 1));
        }

        await using (var gvScope = await CreateAuthenticatedScopeAsync(lecturerAuth))
        {
            var mediator = gvScope.ServiceProvider.GetRequiredService<IMediator>();
            var attendances = studentIds
                .Select(id => new StudentAttendanceInputDto(id, LessonAttendanceStatus.Present, 5, 0, 0))
                .ToList();

            await mediator.Send(new CreateClassJournalCommand(
                CourseOfferingId: courseOfferingId,
                ScheduledLessonId: slots[0],
                OriginType: ActualLessonOriginType.ScheduledSlot,
                ActualDate: lessonDate,
                ActualStartPeriod: 1,
                ActualEndPeriod: 5,
                TaughtByLecturerId: lecturerId,
                SupportingLecturerIds: [],
                IsSubstituteTeaching: false,
                ReplacedLecturerId: null,
                SubstituteOrAdHocReason: null,
                ActualRoomOrLocationName: roomName,
                LessonContent: "Giảng dạy đầy đủ",
                AttendanceInputs: attendances,
                ConfirmImmediately: true));

            var sheetId = await mediator.Send(new EnsureOrOpenComponentGradeSheetCommand(courseOfferingId));
            var detail = await mediator.Send(new GetComponentGradeSheetDetailQuery(sheetId));
            var scoreRows = detail.Entries
                .Select(e => new ComponentGradeRowInputDto(e.Id, 8.0m, null, 8.0m, null))
                .ToList();

            await mediator.Send(new SaveComponentGradeEntriesCommand(sheetId, scoreRows, "Nhập điểm thành phần"));
            await mediator.Send(new SubmitComponentGradeSheetToFacultyCommand(sheetId, "Trình Khoa xác nhận"));

            await using var facScope = await CreateAuthenticatedScopeAsync(facultyAuth);
            var facMediator = facScope.ServiceProvider.GetRequiredService<IMediator>();
            await facMediator.Send(new ConfirmComponentGradeSheetByFacultyCommand(sheetId, "Khoa xác nhận BP đủ điều kiện"));
        }

        await using (var hrScope = await CreateAuthenticatedScopeAsync(homeroomAuth))
        {
            var mediator = hrScope.ServiceProvider.GetRequiredService<IMediator>();
            var reviewId = await mediator.Send(new CreateOrRefreshEligibilityReviewCommand(courseOfferingId));
            await mediator.Send(new ApproveEligibilityReviewByHomeroomCommand(reviewId, "Chủ nhiệm lớp phê duyệt chốt danh sách dự thi"));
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
