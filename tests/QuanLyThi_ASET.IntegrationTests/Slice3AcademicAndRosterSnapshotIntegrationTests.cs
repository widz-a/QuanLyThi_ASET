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
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.IntegrationTests;

public sealed class Slice3AcademicAndRosterSnapshotIntegrationTests : IAsyncLifetime
{
    private readonly string _databaseName = $"QuanLyThi_ASET_Slice3_{Guid.NewGuid():N}";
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
    public async Task Full_Academic_Catalog_CourseOffering_LecturerSync_RosterSnapshotIsolation_Across_PlatoonTransfers_DataScopes_And_CompletionWithDebt_Should_Work_EndToEnd()
    {
        // 0. Production environment must start completely clean with 0 seeded [Academic] rows
        await using (var initScope = _provider.CreateAsyncScope())
        {
            var aDb = initScope.ServiceProvider.GetRequiredService<AcademicDbContext>();
            (await aDb.AcademicYears.CountAsync()).Should().Be(0);
            (await aDb.Semesters.CountAsync()).Should().Be(0);
            (await aDb.Subjects.CountAsync()).Should().Be(0);
            (await aDb.CourseOfferings.CountAsync()).Should().Be(0);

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

        // 1. Setup Accounts: QLDT, PQLHV, Homeroom B1, 3 Lecturers (GV1, GV2, GV3), Faculty Head CNTT, Student 1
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
        }

        // 2. QLDT sets up Faculties, Lecturers, AcademicYears, Semesters, and Subjects (manual + auto-generated code)
        var qldtAuth = await LoginAsync("cb_qldt", "MatKhau@123");
        Guid facCnttId;
        Guid facAnmId;
        Guid lec1Id;
        Guid lec2Id;
        Guid lec3Id;
        Guid semesterId;
        Guid subAtpmId;
        Guid subAutoCnttId;
        Guid subDtsoAnmId;
        Guid subTacnId;

        await using (var qldtScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtScope.ServiceProvider.GetRequiredService<IMediator>();

            facCnttId = await mediator.Send(new CreateFacultyCommand("K-CNTT", "Khoa Công nghệ thông tin", null));
            facAnmId = await mediator.Send(new CreateFacultyCommand("K-ANM", "Khoa An ninh mạng", null));

            lec1Id = await mediator.Send(new CreateLecturerCommand(
                "GV-01", "Đặng Quốc Bảo", Gender.Male, null, "gv01@aset.edu.vn", null,
                facCnttId, "Giảng viên chính", "Thạc sĩ", "An toàn phần mềm", gv1UserId));

            lec2Id = await mediator.Send(new CreateLecturerCommand(
                "GV-02", "Nguyễn Thị Thu Hà", Gender.Female, null, "gv02@aset.edu.vn", null,
                facCnttId, "Giảng viên", "Thạc sĩ", "Mật mã học", gv2UserId));

            lec3Id = await mediator.Send(new CreateLecturerCommand(
                "GV-03", "Trần Hải Đăng", Gender.Male, null, "gv03@aset.edu.vn", null,
                facAnmId, "Giảng viên chính", "Tiến sĩ", "Điều tra số", gv3UserId));

            var oldYearId = await mediator.Send(new CreateAcademicYearCommand(
                "2025-2026", "Năm học 2025 - 2026", new DateOnly(2025, 8, 15), new DateOnly(2026, 7, 31), IsCurrent: true));

            var curYearId = await mediator.Send(new CreateAcademicYearCommand(
                "2026-2027", "Năm học 2026 - 2027", new DateOnly(2026, 8, 15), new DateOnly(2027, 7, 31), IsCurrent: true));

            var years = await mediator.Send(new GetAcademicYearsQuery());
            years.Single(y => y.Id == oldYearId).IsCurrent.Should().BeFalse("setting a new current year must clear previous current flag");
            years.Single(y => y.Id == curYearId).IsCurrent.Should().BeTrue();

            // Semester outside AcademicYear date boundaries must be rejected
            var outOfBoundsSemAct = async () => await mediator.Send(new CreateSemesterCommand(
                curYearId, "2026-2027-OUT", "Học kỳ vượt biên", 1,
                new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31), IsCurrent: true));
            await outOfBoundsSemAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "SEMESTER_OUTSIDE_ACADEMIC_YEAR");

            semesterId = await mediator.Send(new CreateSemesterCommand(
                curYearId, "2026-2027-HK1", "Học kỳ 1 (2026-2027)", 1,
                new DateOnly(2026, 8, 20), new DateOnly(2027, 1, 15), IsCurrent: true));

            // Manual Subject Code + Blank Auto-Generated Subject Code (FR-DATA-009)
            subAtpmId = await mediator.Send(new CreateSubjectCommand(
                "ATPM-301", "Phát triển phần mềm an toàn", facCnttId, DefaultHasPractice: true, null));

            subAutoCnttId = await mediator.Send(new CreateSubjectCommand(
                null, "Mật mã học ứng dụng", facCnttId, DefaultHasPractice: false, null));

            subDtsoAnmId = await mediator.Send(new CreateSubjectCommand(
                "DTSO-301", "Điều tra số", facAnmId, DefaultHasPractice: true, null));

            subTacnId = await mediator.Send(new CreateSubjectCommand(
                "TACN-201", "Tiếng Anh chuyên ngành", facCnttId, DefaultHasPractice: false, null));

            var subjectsPage = await mediator.Send(new GetSubjectsPagedQuery { PageIndex = 1, PageSize = 20 });
            var autoSub = subjectsPage.Items.Single(s => s.Id == subAutoCnttId);
            autoSub.Code.Should().Be("CNTT-002");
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

        // 3. PQLHV creates PLATOON B1-D48, PLATOON B2-D48, CUSTOM ANH-N1, Homeroom B1, and 4 Students (S1, S2, S3[OnLeave] in B1; S4 in B2)
        var pqlhvAuth = await LoginAsync("cb_pqlhv", "MatKhau@123");
        Guid platoonB1Id;
        Guid platoonB2Id;
        Guid customEng1Id;
        Guid stu1Id;
        Guid stu2Id;
        Guid stu3OnLeaveId;
        Guid stu4B2Id;

        await using (var pqlhvScope = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = pqlhvScope.ServiceProvider.GetRequiredService<IMediator>();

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

            stu3OnLeaveId = await mediator.Send(new CreateStudentCommand(
                "HV480003", "Lê Minh Châu", new DateOnly(2006, 7, 10), Gender.Female, "Nam Định", null, null, platoonB1Id, null));

            await mediator.Send(new ChangeStudentStatusCommand(
                stu3OnLeaveId, StudentStatus.OnLeave, new DateOnly(2026, 8, 18), "Bảo lưu đầu học kỳ"));

            stu4B2Id = await mediator.Send(new CreateStudentCommand(
                "HV480004", "Phạm Tuấn Hùng", new DateOnly(2006, 8, 12), Gender.Male, "Nghệ An", null, null, platoonB2Id, null));

            // Enroll S1 (from B1) and S4 (from B2) into CUSTOM class ANH-N1
            await mediator.Send(new AddStudentToCustomClassCommand(customEng1Id, stu1Id, "Xếp lớp Tiếng Anh 1"));
            await mediator.Send(new AddStudentToCustomClassCommand(customEng1Id, stu4B2Id, "Xếp lớp Tiếng Anh 1"));
        }

        // 4. Verify non-QLDT roles (ADMIN, PQLHV, KHOA, GIANG_VIEN) are strictly blocked from OpenCourseOfferingCommand (FR-ACA-001, OD-002)
        var tkCnttAuth = await LoginAsync("tk_cntt", "MatKhau@123");
        var gv1Auth = await LoginAsync("gv_01", "MatKhau@123");
        var gv3Auth = await LoginAsync("gv_03", "MatKhau@123");

        foreach (var forbiddenAuth in new[] { adminAuth, pqlhvAuth, tkCnttAuth, gv1Auth })
        {
            await using var s = await CreateAuthenticatedScopeAsync(forbiddenAuth);
            var mediator = s.ServiceProvider.GetRequiredService<IMediator>();
            var openAct = async () => await mediator.Send(new OpenCourseOfferingCommand(
                null, semesterId, subAtpmId, platoonB1Id, lec1Id, []));
            await openAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // Also verify newly created Lecturer GV3 (0 assigned CourseOfferings) sees 0 Subjects and 0 CourseOfferings (zero catalog leak!)
        await using (var gv3EmptyCheck = await CreateAuthenticatedScopeAsync(gv3Auth))
        {
            var mediator = gv3EmptyCheck.ServiceProvider.GetRequiredService<IMediator>();
            (await mediator.Send(new GetCourseOfferingsPagedQuery { PageIndex = 1, PageSize = 20 })).TotalCount.Should().Be(0);
            (await mediator.Send(new GetSubjectsPagedQuery { PageIndex = 1, PageSize = 20 })).TotalCount.Should().Be(0);
        }

        // 5. QLDT previews B1-D48 roster and opens CO_B1_BeforeTransfer with Main Lecturer GV1 + Supporting Lecturer GV2
        Guid coB1BeforeTransferId;
        await using (var qldtOpenScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtOpenScope.ServiceProvider.GetRequiredService<IMediator>();

            var preview = await mediator.Send(new PreviewClassCurrentRosterQuery(platoonB1Id));
            preview.Should().HaveCount(3);
            preview.Single(p => p.StudentId == stu1Id).RecommendedInclude.Should().BeTrue();
            preview.Single(p => p.StudentId == stu2Id).RecommendedInclude.Should().BeTrue();
            preview.Single(p => p.StudentId == stu3OnLeaveId).RecommendedInclude.Should().BeFalse("OnLeave students are flagged out of default snapshot");

            coB1BeforeTransferId = await mediator.Send(new OpenCourseOfferingCommand(
                Code: "HP-ATPM-B1-BEFORE",
                SemesterId: semesterId,
                SubjectId: subAtpmId,
                ClassId: platoonB1Id,
                MainLecturerId: lec1Id,
                SupportingLecturerIds: [lec2Id],
                ConfirmedStudentIds: null,
                HasPracticeOverride: null,
                OpenImmediately: true,
                Notes: "Mở học phần ATPM cho B1 trước khi điều chuyển học viên"));

            var detail = await mediator.Send(new GetCourseOfferingDetailQuery(coB1BeforeTransferId));
            detail.Offering.Status.Should().Be(CourseOfferingStatus.Open);
            detail.Offering.HasPractice.Should().BeTrue();
            detail.ActiveLecturers.Should().HaveCount(2);
            // Snapshot captured only Studying students S1 ("An") and S2 ("Dũng") in deterministic Vietnamese GivenName order!
            detail.RosterEntries.Select(r => (r.RosterOrderNumber, r.StudentId))
                .Should().Equal((1, stu1Id), (2, stu2Id));
            detail.RosterHistories.Should().ContainSingle(h => h.ActionType == RosterChangeActionType.SnapshotInitialized);

            // Subject with CourseOfferings cannot be deleted
            var deleteUsedSubjectAct = async () => await mediator.Send(new DeleteSubjectCommand(subAtpmId, "Thử xóa môn đã mở HP"));
            await deleteUsedSubjectAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "SUBJECT_HAS_COURSE_OFFERINGS");

            // Update Lecturers: replace Supporting GV2 with Supporting GV3 -> syncs [Identity].[UserDataScopes] and keeps GV2 assignment history!
            await mediator.Send(new UpdateCourseOfferingLecturersCommand(
                coB1BeforeTransferId,
                MainLecturerId: lec1Id,
                SupportingLecturerIds: [lec3Id],
                Reason: "Thay đổi giảng viên hỗ trợ sang TS. Trần Hải Đăng"));
        }

        // Verify [Identity].[UserDataScopes] synced CourseOffering scope to GV1 & GV3 and revoked GV2, and SQL filtered unique index blocks 2 active Main lecturers!
        await using (var rawVerifyScope = _provider.CreateAsyncScope())
        {
            var iDb = rawVerifyScope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            var activeCourseScopes = await iDb.UserDataScopes
                .Where(s => s.ScopeType == DataScopeType.CourseOffering && s.TargetEntityId == coB1BeforeTransferId && s.IsActive)
                .Select(s => s.UserId)
                .ToListAsync();

            activeCourseScopes.Should().BeEquivalentTo([gv1UserId, gv3UserId]);

            var revokedGv2Scope = await iDb.UserDataScopes
                .AnyAsync(s => s.UserId == gv2UserId && s.ScopeType == DataScopeType.CourseOffering && s.TargetEntityId == coB1BeforeTransferId && !s.IsActive);
            revokedGv2Scope.Should().BeTrue();

            var aDb = rawVerifyScope.ServiceProvider.GetRequiredService<AcademicDbContext>();
            aDb.CourseOfferingLecturers.Add(CourseOfferingLecturer.Assign(
                coB1BeforeTransferId,
                lec2Id,
                LecturerAssignmentRole.Main,
                DateTimeOffset.UtcNow,
                "bypass-second-main"));

            var duplicateMainAct = async () => await aDb.SaveChangesAsync();
            await duplicateMainAct.Should().ThrowAsync<DbUpdateException>(
                "SQL Server filtered unique index UX_CourseOfferingLecturers_SingleMain must block a second active Main Lecturer");
        }

        // 6. CRITICAL SNAPSHOT ISOLATION PROOF (FR-ACA-006 & FR-ACA-007):
        // Transfer Student 1 (Bùi Quốc An) from PLATOON B1-D48 to PLATOON B2-D48!
        await using (var transferScope = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = transferScope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new TransferStudentPlatoonCommand(
                stu1Id,
                platoonB2Id,
                "Điều chuyển học viên Bùi Quốc An sang Trung đội B2-D48 giữa học kỳ"));
        }

        Guid coB1AfterTransferId;
        Guid coB2AfterTransferId;
        Guid coCustomEng1Id;

        await using (var postTransferScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = postTransferScope.ServiceProvider.GetRequiredService<IMediator>();

            // 6a. Existing CourseOffering CO_B1_BeforeTransfer MUST retain Student 1 untouched in its snapshot (FR-ACA-006)!
            var beforeDetail = await mediator.Send(new GetCourseOfferingDetailQuery(coB1BeforeTransferId));
            var stu1InOldOffering = beforeDetail.RosterEntries.Single(r => r.StudentId == stu1Id);
            stu1InOldOffering.EnrollmentStatus.Should().Be(RosterEnrollmentStatus.Active);
            stu1InOldOffering.SnapshotClassCode.Should().Be("B1-D48");
            stu1InOldOffering.CurrentPlatoonCode.Should().Be("B2-D48");
            stu1InOldOffering.HasTransferredPlatoonSinceSnapshot.Should().BeTrue();

            // 6b. Newly opened CourseOffering on B1-D48 MUST NOT contain Student 1 (only Student 2 remains Studying in B1) (FR-ACA-007)!
            coB1AfterTransferId = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-MMUD-B1-AFTER", semesterId, subAutoCnttId, platoonB1Id, lec2Id, []));

            var afterB1Detail = await mediator.Send(new GetCourseOfferingDetailQuery(coB1AfterTransferId));
            afterB1Detail.RosterEntries.Select(r => r.StudentId).Should().Equal(stu2Id);

            // 6c. Newly opened CourseOffering on B2-D48 MUST automatically include Student 1 alongside Student 4 (FR-ACA-007)!
            coB2AfterTransferId = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-DTSO-B2-AFTER", semesterId, subDtsoAnmId, platoonB2Id, lec3Id, []));

            var afterB2Detail = await mediator.Send(new GetCourseOfferingDetailQuery(coB2AfterTransferId));
            afterB2Detail.RosterEntries.Select(r => r.StudentId).Should().BeEquivalentTo([stu1Id, stu4B2Id]);

            // 6d. CourseOffering opened on CUSTOM class ANH-N1 captures cross-platoon members S1 and S4 (FR-ACA-002)
            coCustomEng1Id = await mediator.Send(new OpenCourseOfferingCommand(
                "HP-TACN-CUSTOM-N1", semesterId, subTacnId, customEng1Id, lec1Id, []));

            var customDetail = await mediator.Send(new GetCourseOfferingDetailQuery(coCustomEng1Id));
            customDetail.Offering.ClassType.Should().Be(ClassType.Custom);
            customDetail.RosterEntries.Select(r => r.StudentId).Should().BeEquivalentTo([stu1Id, stu4B2Id]);
        }

        // 7. Controlled Roster Edits (FR-ACA-005): Homeroom & Lecturer blocked; PQLHV removes, adds, and reinstates with full audit & history!
        var hrB1Auth = await LoginAsync("cb_cn_b1", "MatKhau@123");
        foreach (var noEditAuth in new[] { hrB1Auth, gv1Auth, tkCnttAuth })
        {
            await using var s = await CreateAuthenticatedScopeAsync(noEditAuth);
            var mediator = s.ServiceProvider.GetRequiredService<IMediator>();
            var addAct = async () => await mediator.Send(new AddStudentToCourseRosterCommand(coB1AfterTransferId, stu3OnLeaveId, "Thử sửa trái quyền"));
            await addAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        await using (var pqlhvRosterEditScope = await CreateAuthenticatedScopeAsync(pqlhvAuth))
        {
            var mediator = pqlhvRosterEditScope.ServiceProvider.GetRequiredService<IMediator>();

            // Student 3 returns to Studying and is manually added by PQLHV into CO_B1_AfterTransfer
            await mediator.Send(new ChangeStudentStatusCommand(stu3OnLeaveId, StudentStatus.Studying, new DateOnly(2026, 9, 10), "Quay lại học tập"));
            await mediator.Send(new AddStudentToCourseRosterCommand(coB1AfterTransferId, stu3OnLeaveId, "Bổ sung học viên hết thời gian bảo lưu"));

            // Remove Student 2, then Reinstate Student 2 -> zero deleted rows, all 4 RosterChangeActionType events logged!
            await mediator.Send(new RemoveStudentFromCourseRosterCommand(coB1AfterTransferId, stu2Id, "Rút tạm thời do đi công tác đặc biệt"));

            var midDetail = await mediator.Send(new GetCourseOfferingDetailQuery(coB1AfterTransferId));
            midDetail.RosterEntries.Single(r => r.StudentId == stu2Id).EnrollmentStatus.Should().Be(RosterEnrollmentStatus.Removed);
            midDetail.Offering.ActiveStudentsCount.Should().Be(1);

            await mediator.Send(new AddStudentToCourseRosterCommand(coB1AfterTransferId, stu2Id, "Hoàn thành công tác, khôi phục vào lớp học phần"));

            var finalRosterDetail = await mediator.Send(new GetCourseOfferingDetailQuery(coB1AfterTransferId));
            finalRosterDetail.RosterEntries.Should().HaveCount(2);
            finalRosterDetail.Offering.ActiveStudentsCount.Should().Be(2);
            finalRosterDetail.RosterHistories.Select(h => h.ActionType).Should().BeEquivalentTo([
                RosterChangeActionType.SnapshotInitialized,
                RosterChangeActionType.StudentAdded,
                RosterChangeActionType.StudentRemoved,
                RosterChangeActionType.StudentReinstated
            ]);
        }

        // 8. Data Scope Visibility across GIANG_VIEN, KHOA, CHU_NHIEM, and HOC_VIEN
        // 8a. GIANG_VIEN 1 (assigned to CO_B1_BeforeTransfer [S1, S2] and CO_Custom_Eng1 [S1, S4])
        var gv1FreshAuth = await LoginAsync("gv_01", "MatKhau@123");
        await using (var gv1Scope = await CreateAuthenticatedScopeAsync(gv1FreshAuth))
        {
            var mediator = gv1Scope.ServiceProvider.GetRequiredService<IMediator>();

            var gv1Offerings = await mediator.Send(new GetCourseOfferingsPagedQuery { PageIndex = 1, PageSize = 20 });
            gv1Offerings.Items.Select(o => o.Id).Should().BeEquivalentTo([coB1BeforeTransferId, coCustomEng1Id]);

            var peekUnassignedAct = async () => await mediator.Send(new GetCourseOfferingDetailQuery(coB2AfterTransferId));
            await peekUnassignedAct.Should().ThrowAsync<ForbiddenAccessException>();

            // Lecturer can also view Student profiles ONLY for students actively enrolled in their assigned CourseOfferings (S1, S2, S4 - NOT S3!)
            var gv1Students = await mediator.Send(new GetStudentsPagedQuery { PageIndex = 1, PageSize = 20 });
            gv1Students.Items.Select(s => s.Id).Should().BeEquivalentTo([stu1Id, stu2Id, stu4B2Id]);
        }

        // 8b. KHOA CNTT sees 3 CNTT offerings (ATPM, MMUD, TACN) and is blocked from ANM offering (DTSO)
        await using (var tkScope = await CreateAuthenticatedScopeAsync(tkCnttAuth))
        {
            var mediator = tkScope.ServiceProvider.GetRequiredService<IMediator>();
            var cnttOfferings = await mediator.Send(new GetCourseOfferingsPagedQuery { PageIndex = 1, PageSize = 20 });
            cnttOfferings.Items.Select(o => o.Id).Should().BeEquivalentTo([coB1BeforeTransferId, coB1AfterTransferId, coCustomEng1Id]);

            var peekAnmAct = async () => await mediator.Send(new GetCourseOfferingDetailQuery(coB2AfterTransferId));
            await peekAnmAct.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 8c. CHU_NHIEM B1-D48 sees ONLY offerings opened for B1-D48
        await using (var hrScope = await CreateAuthenticatedScopeAsync(hrB1Auth))
        {
            var mediator = hrScope.ServiceProvider.GetRequiredService<IMediator>();
            var hrOfferings = await mediator.Send(new GetCourseOfferingsPagedQuery { PageIndex = 1, PageSize = 20 });
            hrOfferings.Items.Select(o => o.Id).Should().BeEquivalentTo([coB1BeforeTransferId, coB1AfterTransferId]);

            var peekB2Act = async () => await mediator.Send(new GetCourseOfferingDetailQuery(coB2AfterTransferId));
            await peekB2Act.Should().ThrowAsync<ForbiddenAccessException>();
        }

        // 8d. HOC_VIEN S1 (transferred to B2!) sees CO_B1_BeforeTransfer, CO_B2_AfterTransfer, and CO_Custom_Eng1, NOT CO_B1_AfterTransfer, and ONLY own roster row!
        var stu1Auth = await LoginAsync("hv480001", "HocVien@123");
        await using (var stu1Scope = await CreateAuthenticatedScopeAsync(stu1Auth))
        {
            var mediator = stu1Scope.ServiceProvider.GetRequiredService<IMediator>();
            var stu1Offerings = await mediator.Send(new GetCourseOfferingsPagedQuery { PageIndex = 1, PageSize = 20 });
            stu1Offerings.Items.Select(o => o.Id).Should().BeEquivalentTo([coB1BeforeTransferId, coB2AfterTransferId, coCustomEng1Id]);

            var detailForStudent = await mediator.Send(new GetCourseOfferingDetailQuery(coB1BeforeTransferId));
            detailForStudent.RosterEntries.Select(r => r.StudentId).Should().ContainSingle().Which.Should().Be(stu1Id);
            detailForStudent.RosterHistories.Should().BeEmpty();
        }

        // 9. FR-ACA-009 & 08_OPEN_DECISIONS L28: Course Offering reaches Completed -> Closed even with IncompleteDebt student, then Closed is immutable!
        await using (var qldtLifecycleScope = await CreateAuthenticatedScopeAsync(qldtAuth))
        {
            var mediator = qldtLifecycleScope.ServiceProvider.GetRequiredService<IMediator>();

            await mediator.Send(new UpdateStudentCourseCompletionStatusCommand(
                coB1BeforeTransferId,
                stu2Id,
                StudentCourseCompletionStatus.IncompleteDebt,
                "Học viên vắng thi có phép, chờ thi bổ sung học kỳ sau"));

            await mediator.Send(new TransitionCourseOfferingStatusCommand(coB1BeforeTransferId, CourseOfferingStatus.Teaching, "Bắt đầu giảng dạy"));
            await mediator.Send(new TransitionCourseOfferingStatusCommand(coB1BeforeTransferId, CourseOfferingStatus.Examination, "Tổ chức thi kết thúc HP"));
            await mediator.Send(new TransitionCourseOfferingStatusCommand(coB1BeforeTransferId, CourseOfferingStatus.Finalizing, "Tổng hợp bảng điểm"));
            await mediator.Send(new TransitionCourseOfferingStatusCommand(coB1BeforeTransferId, CourseOfferingStatus.Completed, "Công bố bảng điểm chính thức"));
            await mediator.Send(new TransitionCourseOfferingStatusCommand(coB1BeforeTransferId, CourseOfferingStatus.Closed, "Đóng hồ sơ học phần cuối kỳ"));

            var closedDetail = await mediator.Send(new GetCourseOfferingDetailQuery(coB1BeforeTransferId));
            closedDetail.Offering.Status.Should().Be(CourseOfferingStatus.Closed);
            closedDetail.Offering.IncompleteDebtStudentsCount.Should().Be(1);

            var reopenAct = async () => await mediator.Send(new TransitionCourseOfferingStatusCommand(
                coB1BeforeTransferId, CourseOfferingStatus.Completed, "Thử mở lại học phần đã đóng"));
            await reopenAct.Should().ThrowAsync<DomainException>()
                .Where(e => e.ErrorCode == "COURSE_OFFERING_CLOSED_IMMUTABLE");
        }

        // Verify AuditLogs recorded Slice 3 operations
        await using (var auditCheckScope = _provider.CreateAsyncScope())
        {
            var auditDb = auditCheckScope.ServiceProvider.GetRequiredService<AuditDbContext>();
            var actions = await auditDb.AuditLogs.Select(a => a.Action).ToListAsync();
            actions.Should().Contain([
                "ACADEMIC_YEAR_CREATED",
                "SEMESTER_CREATED",
                "SUBJECT_CREATED",
                "COURSE_OFFERING_OPENED",
                "COURSE_OFFERING_LECTURERS_UPDATED",
                "COURSE_ROSTER_STUDENT_ADDED",
                "COURSE_ROSTER_STUDENT_REMOVED",
                "COURSE_STUDENT_COMPLETION_UPDATED",
                "COURSE_OFFERING_STATUS_TRANSITIONED"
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
