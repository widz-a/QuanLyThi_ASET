using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Seed;

/// <summary>
/// Development-ONLY seeder for Slice 3 ([Academic] schema: AcademicYears, Semesters, Subjects,
/// CourseOfferings across PLATOON and CUSTOM classes, Lecturer Assignments, and Snapshot Rosters).
/// Never runs in Production.
/// </summary>
public static class AcademicDemoSeeder
{
    public static readonly Guid DemoCourseOfferingDtsoB2Id = Guid.Parse("33333333-3333-4333-8333-333333333302");
    public static readonly Guid DemoCourseOfferingEng1Id = Guid.Parse("33333333-3333-4333-8333-333333333303");

    public static async Task SeedDevelopmentAcademicAsync(
        AcademicDbContext academicDb,
        PersonnelDbContext personnelDb,
        IHostEnvironment environment,
        IConfiguration configuration,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        if (!environment.IsDevelopment()
            || environment.IsProduction()
            || !configuration.GetValue("Seed:EnableDevelopmentDemoAccounts", false))
        {
            return;
        }

        if (await academicDb.AcademicYears.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            await SeedDevelopmentTeachingSchedulesAsync(academicDb, now, logger, cancellationToken);
            return;
        }

        // Ensure [Personnel] demo data exists before seeding [Academic]
        if (!await personnelDb.Faculties.AnyAsync(cancellationToken))
        {
            return;
        }

        // 1. Academic Years
        var year2526 = AcademicYear.Create(
            "2025-2026",
            "Năm học 2025 - 2026",
            new DateOnly(2025, 8, 15),
            new DateOnly(2026, 7, 31),
            isCurrent: false,
            now,
            "dev-demo-seeder");

        var year2627 = AcademicYear.Create(
            "2026-2027",
            "Năm học 2026 - 2027",
            new DateOnly(2026, 8, 15),
            new DateOnly(2027, 7, 31),
            isCurrent: true,
            now,
            "dev-demo-seeder");

        academicDb.AcademicYears.AddRange(year2526, year2627);

        // 2. Semesters
        var sem2526Hk2 = Semester.Create(
            year2526.Id,
            "2025-2026-HK2",
            "Học kỳ 2 (2025 - 2026)",
            2,
            new DateOnly(2026, 1, 15),
            new DateOnly(2026, 6, 30),
            isCurrent: false,
            now,
            "dev-demo-seeder");

        var sem2627Hk1 = Semester.Create(
            year2627.Id,
            "2026-2027-HK1",
            "Học kỳ 1 (2026 - 2027)",
            1,
            new DateOnly(2026, 8, 20),
            new DateOnly(2027, 1, 15),
            isCurrent: true,
            now,
            "dev-demo-seeder");

        var sem2627Hk2 = Semester.Create(
            year2627.Id,
            "2026-2027-HK2",
            "Học kỳ 2 (2026 - 2027)",
            2,
            new DateOnly(2027, 1, 20),
            new DateOnly(2027, 6, 30),
            isCurrent: false,
            now,
            "dev-demo-seeder");

        academicDb.Semesters.AddRange(sem2526Hk2, sem2627Hk1, sem2627Hk2);

        // 3. Subjects
        var subAtpm = Subject.Create(
            "ATPM-301",
            "Kỹ thuật phát triển phần mềm an toàn",
            IdentityCatalogAndDemoSeeder.DemoFacultyCnttId,
            defaultHasPractice: true,
            "Học phần chuyên ngành có điểm Thực hành (TH)",
            now,
            "dev-demo-seeder");

        var subMmud = Subject.Create(
            "MMUD-302",
            "Mật mã học ứng dụng trong CAND",
            IdentityCatalogAndDemoSeeder.DemoFacultyCnttId,
            defaultHasPractice: false,
            "Học phần lý thuyết chuyên sâu không có điểm Thực hành",
            now,
            "dev-demo-seeder");

        var subDtso = Subject.Create(
            "DTSO-301",
            "Điều tra số và Phân tích mã độc",
            IdentityCatalogAndDemoSeeder.DemoFacultyAnNinhMangId,
            defaultHasPractice: true,
            "Học phần thực hành điều tra số trên máy tính và thiết bị di động",
            now,
            "dev-demo-seeder");

        var subTacn = Subject.Create(
            "TACN-201",
            "Tiếng Anh chuyên ngành Kỹ thuật An ninh",
            PersonnelDemoSeeder.DemoFacultyLlctId,
            defaultHasPractice: false,
            "Học phần ngoại ngữ mở theo lớp CUSTOM ghép trình độ",
            now,
            "dev-demo-seeder");

        academicDb.Subjects.AddRange(subAtpm, subMmud, subDtso, subTacn);
        await academicDb.SaveChangesAsync(cancellationToken);

        // Load Lecturers from [Personnel]
        var lecturersByStaffCode = await (
            from l in personnelDb.Lecturers.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
            select new { s.StaffCode, LecturerId = l.Id })
            .ToDictionaryAsync(x => x.StaffCode, x => x.LecturerId, StringComparer.OrdinalIgnoreCase, cancellationToken);

        if (!lecturersByStaffCode.TryGetValue("GV-CNTT-01", out var lecGv01Id)
            || !lecturersByStaffCode.TryGetValue("GV-CNTT-02", out var lecGv02Id)
            || !lecturersByStaffCode.TryGetValue("CB-KHOA-01", out var lecKhoaCnttId)
            || !lecturersByStaffCode.TryGetValue("GV-ANM-01", out var lecGvAnmId))
        {
            return;
        }

        // 4. Seed 3 Course Offerings (2 PLATOON + 1 CUSTOM)
        await SeedSingleOfferingWithSnapshotAsync(
            academicDb,
            personnelDb,
            explicitId: IdentityCatalogAndDemoSeeder.DemoCourseOfferingId,
            code: "HP-ATPM-261-B1",
            semesterId: sem2627Hk1.Id,
            subjectId: subAtpm.Id,
            classId: IdentityCatalogAndDemoSeeder.DemoPlatoonB1D48Id,
            hasPractice: true,
            targetStatus: CourseOfferingStatus.Teaching,
            mainLecturerId: lecGv01Id,
            supportingLecturerIds: [lecGv02Id],
            now: now,
            cancellationToken: cancellationToken);

        await SeedSingleOfferingWithSnapshotAsync(
            academicDb,
            personnelDb,
            explicitId: DemoCourseOfferingDtsoB2Id,
            code: "HP-DTSO-261-B2",
            semesterId: sem2627Hk1.Id,
            subjectId: subDtso.Id,
            classId: IdentityCatalogAndDemoSeeder.DemoPlatoonB2D48Id,
            hasPractice: true,
            targetStatus: CourseOfferingStatus.Open,
            mainLecturerId: lecGvAnmId,
            supportingLecturerIds: [],
            now: now,
            cancellationToken: cancellationToken);

        await SeedSingleOfferingWithSnapshotAsync(
            academicDb,
            personnelDb,
            explicitId: DemoCourseOfferingEng1Id,
            code: "HP-TACN-261-N1",
            semesterId: sem2627Hk1.Id,
            subjectId: subTacn.Id,
            classId: PersonnelDemoSeeder.DemoCustomClassEng1Id,
            hasPractice: false,
            targetStatus: CourseOfferingStatus.Teaching,
            mainLecturerId: lecKhoaCnttId,
            supportingLecturerIds: [],
            now: now,
            cancellationToken: cancellationToken);

        await academicDb.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded Development-only [Academic] demo data (2 AcademicYears, 3 Semesters, 4 Subjects, 3 CourseOfferings with Snapshot Rosters).");

        await SeedDevelopmentTeachingSchedulesAsync(academicDb, now, logger, cancellationToken);
    }

    private static async Task SeedSingleOfferingWithSnapshotAsync(
        AcademicDbContext academicDb,
        PersonnelDbContext personnelDb,
        Guid explicitId,
        string code,
        Guid semesterId,
        Guid subjectId,
        Guid classId,
        bool hasPractice,
        CourseOfferingStatus targetStatus,
        Guid mainLecturerId,
        IReadOnlyList<Guid> supportingLecturerIds,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var schoolClass = await personnelDb.Classes.AsNoTracking().FirstAsync(c => c.Id == classId, cancellationToken);

        var offering = CourseOffering.Create(
            code,
            semesterId,
            subjectId,
            classId,
            hasPractice,
            openImmediately: true,
            notes: "Học phần mẫu khởi tạo cho môi trường Development",
            now,
            "dev-demo-seeder",
            explicitId);

        if (targetStatus == CourseOfferingStatus.Teaching)
        {
            offering.TransitionTo(CourseOfferingStatus.Teaching, activeMainLecturersCount: 1, now, "dev-demo-seeder");
        }

        academicDb.CourseOfferings.Add(offering);

        academicDb.CourseOfferingLecturers.Add(CourseOfferingLecturer.Assign(
            offering.Id,
            mainLecturerId,
            LecturerAssignmentRole.Main,
            now,
            "dev-demo-seeder"));

        foreach (var supId in supportingLecturerIds)
        {
            academicDb.CourseOfferingLecturers.Add(CourseOfferingLecturer.Assign(
                offering.Id,
                supId,
                LecturerAssignmentRole.Supporting,
                now,
                "dev-demo-seeder"));
        }

        var classStudents = await (
            from m in personnelDb.ClassMemberships.AsNoTracking()
            join st in personnelDb.Students.AsNoTracking() on m.StudentId equals st.Id
            where m.ClassId == classId && m.EndDate == null
            orderby st.GivenName, st.FamilyAndMiddleName, st.StudentCode
            select st)
            .ToListAsync(cancellationToken);

        int order = 1;
        foreach (var st in classStudents)
        {
            academicDb.CourseOfferingStudents.Add(CourseOfferingStudent.CreateSnapshotEntry(
                offering.Id,
                st.Id,
                st.StudentCode,
                st.FullName,
                st.GivenName,
                st.FamilyAndMiddleName,
                schoolClass.Id,
                schoolClass.Code,
                order++,
                now,
                "dev-demo-seeder",
                "Snapshot danh sách ban đầu"));
        }

        academicDb.CourseOfferingRosterHistories.Add(CourseOfferingRosterHistory.Record(
            offering.Id,
            null,
            RosterChangeActionType.SnapshotInitialized,
            $"Khởi tạo snapshot roster từ lớp '{schoolClass.Code}' ({classStudents.Count} học viên).",
            null,
            now,
            "dev-demo-seeder"));
    }

    private static async Task SeedDevelopmentTeachingSchedulesAsync(
        AcademicDbContext academicDb,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await academicDb.TeachingSchedules.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var offerings = await academicDb.CourseOfferings
            .AsNoTracking()
            .ToDictionaryAsync(o => o.Id, cancellationToken);

        if (!offerings.TryGetValue(IdentityCatalogAndDemoSeeder.DemoCourseOfferingId, out var coAtpmB1)
            || !offerings.TryGetValue(DemoCourseOfferingDtsoB2Id, out var coDtsoB2)
            || !offerings.TryGetValue(DemoCourseOfferingEng1Id, out var coTacnEng1))
        {
            return;
        }

        var offeringLecturers = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => l.IsActive)
            .ToListAsync(cancellationToken);
        var lecsByOffering = offeringLecturers.ToLookup(l => l.CourseOfferingId);

        // 1. Schedule for HP-ATPM-261-B1 (PLATOON B1-D48, Target = 45 tiết, Mondays periods 1-4 at P.201 + 1 Cancelled & Make-Up on Friday)
        var atpmMain = lecsByOffering[coAtpmB1.Id].First(x => x.Role == LecturerAssignmentRole.Main).LecturerId;
        var atpmSups = lecsByOffering[coAtpmB1.Id].Where(x => x.Role == LecturerAssignmentRole.Supporting).Select(x => x.LecturerId).ToList();

        var schAtpm = TeachingSchedule.Create(
            coAtpmB1.Id,
            coAtpmB1.SemesterId,
            coAtpmB1.ClassId,
            targetPlannedPeriods: 45,
            notes: "Kế hoạch giảng dạy học kỳ 1 (2026-2027) cho Trung đội B1-D48",
            now,
            "dev-demo-seeder");
        schAtpm.Publish(now, "dev-demo-seeder");
        academicDb.TeachingSchedules.Add(schAtpm);

        var atpmDates = new (DateOnly Date, string Content, bool CancelAndMakeUp)[]
        {
            (new DateOnly(2026, 12, 7), "Bài 1: Tổng quan bảo mật vòng đời phát triển phần mềm (SSDLC)", false),
            (new DateOnly(2026, 12, 14), "Bài 2: Phân tích bề mặt tấn công và Mô hình hóa mối đe dọa (STRIDE)", true),
            (new DateOnly(2026, 12, 21), "Bài 3: Phòng chống lỗi xác thực, phân quyền và quản lý phiên", false),
            (new DateOnly(2026, 12, 28), "Bài 4: Thực hành kiểm thử bảo mật tĩnh (SAST) và rà soát mã nguồn", false)
        };

        foreach (var item in atpmDates)
        {
            var lesson = ScheduledLesson.Create(
                schAtpm.Id,
                coAtpmB1.Id,
                coAtpmB1.ClassId,
                item.Date,
                startPeriod: 1,
                endPeriod: 4,
                ScheduledLessonKind.Regular,
                ScheduledLessonStatus.Scheduled,
                atpmMain,
                "P.201 - Giảng đường A1",
                item.Content,
                isAuthorizedAssignmentOverride: false,
                assignmentOverrideReason: null,
                referenceScheduledLessonId: null,
                changeOrMakeUpReason: null,
                now,
                "dev-demo-seeder");

            academicDb.ScheduledLessons.Add(lesson);
            AddLessonLecturers(academicDb, lesson.Id, atpmMain, atpmSups);

            if (item.CancelAndMakeUp)
            {
                lesson.MarkRescheduledOut(now, "dev-demo-seeder", "Chuyển sang sáng Thứ Sáu 18/12/2026 do lớp tham gia huấn luyện điều lệnh Học viện");

                var makeUp = ScheduledLesson.Create(
                    schAtpm.Id,
                    coAtpmB1.Id,
                    coAtpmB1.ClassId,
                    new DateOnly(2026, 12, 18),
                    startPeriod: 1,
                    endPeriod: 4,
                    ScheduledLessonKind.MakeUp,
                    ScheduledLessonStatus.Scheduled,
                    atpmMain,
                    "P.203 - Phòng máy thực hành ATTT",
                    "Bài 2 (Học bù): Phân tích bề mặt tấn công và Mô hình hóa mối đe dọa (STRIDE)",
                    isAuthorizedAssignmentOverride: false,
                    assignmentOverrideReason: null,
                    referenceScheduledLessonId: lesson.Id,
                    changeOrMakeUpReason: "Bù buổi ngày 14/12/2026 do lịch huấn luyện điều lệnh",
                    now,
                    "dev-demo-seeder");

                academicDb.ScheduledLessons.Add(makeUp);
                AddLessonLecturers(academicDb, makeUp.Id, atpmMain, atpmSups);

                academicDb.ScheduleChangeHistories.Add(ScheduleChangeHistory.Record(
                    schAtpm.Id,
                    coAtpmB1.Id,
                    makeUp.Id,
                    lesson.Id,
                    ScheduleChangeType.MakeUpScheduled,
                    """{"LessonDate":"14/12/2026","StartPeriod":1,"EndPeriod":4,"Room":"P.201 - Giảng đường A1"}""",
                    """{"LessonDate":"18/12/2026","StartPeriod":1,"EndPeriod":4,"Room":"P.203 - Phòng máy thực hành ATTT"}""",
                    "Bù buổi ngày 14/12/2026 do lịch huấn luyện điều lệnh",
                    coAtpmB1.ClassId,
                    "B1-D48",
                    4,
                    "[]",
                    now,
                    "dev-demo-seeder",
                    null));
            }
        }

        // 2. Schedule for HP-DTSO-261-B2 (PLATOON B2-D48, Target = 45 tiết, Tuesdays periods 1-4 at P.302)
        var dtsoMain = lecsByOffering[coDtsoB2.Id].First(x => x.Role == LecturerAssignmentRole.Main).LecturerId;
        var schDtso = TeachingSchedule.Create(
            coDtsoB2.Id,
            coDtsoB2.SemesterId,
            coDtsoB2.ClassId,
            targetPlannedPeriods: 45,
            notes: "Kế hoạch giảng dạy Điều tra số cho Trung đội B2-D48",
            now,
            "dev-demo-seeder");
        schDtso.Publish(now, "dev-demo-seeder");
        academicDb.TeachingSchedules.Add(schDtso);

        foreach (var (date, content) in new[]
        {
            (new DateOnly(2026, 12, 15), "Chuyên đề 1: Quy trình thu thập và bảo toàn chứng cứ điện tử"),
            (new DateOnly(2026, 12, 22), "Chuyên đề 2: Phân tích bộ nhớ khả biến (RAM Forensics)")
        })
        {
            var lesson = ScheduledLesson.Create(
                schDtso.Id,
                coDtsoB2.Id,
                coDtsoB2.ClassId,
                date,
                startPeriod: 1,
                endPeriod: 4,
                ScheduledLessonKind.Regular,
                ScheduledLessonStatus.Scheduled,
                dtsoMain,
                "P.302 - Phòng Lab Điều tra số",
                content,
                false,
                null,
                null,
                null,
                now,
                "dev-demo-seeder");

            academicDb.ScheduledLessons.Add(lesson);
            AddLessonLecturers(academicDb, lesson.Id, dtsoMain, []);
        }

        // 3. Schedule for HP-TACN-261-N1 (CUSTOM ANH-N1-D48, Target = 30 tiết, Wednesdays periods 1-3 at P.105 - zero conflict with B1/B2!)
        var tacnMain = lecsByOffering[coTacnEng1.Id].First(x => x.Role == LecturerAssignmentRole.Main).LecturerId;
        var schTacn = TeachingSchedule.Create(
            coTacnEng1.Id,
            coTacnEng1.SemesterId,
            coTacnEng1.ClassId,
            targetPlannedPeriods: 30,
            notes: "Lịch giảng dạy lớp CUSTOM Tiếng Anh chuyên ngành Nhóm 1",
            now,
            "dev-demo-seeder");
        schTacn.Publish(now, "dev-demo-seeder");
        academicDb.TeachingSchedules.Add(schTacn);

        foreach (var (date, content) in new[]
        {
            (new DateOnly(2026, 12, 16), "Unit 1: Cybersecurity Terminology & Technical Reading"),
            (new DateOnly(2026, 12, 23), "Unit 2: Incident Response Reports & Security Briefings")
        })
        {
            var lesson = ScheduledLesson.Create(
                schTacn.Id,
                coTacnEng1.Id,
                coTacnEng1.ClassId,
                date,
                startPeriod: 1,
                endPeriod: 3,
                ScheduledLessonKind.Regular,
                ScheduledLessonStatus.Scheduled,
                tacnMain,
                "P.105 - Phòng ngoại ngữ đa phương tiện",
                content,
                false,
                null,
                null,
                null,
                now,
                "dev-demo-seeder");

            academicDb.ScheduledLessons.Add(lesson);
            AddLessonLecturers(academicDb, lesson.Id, tacnMain, []);
        }

        await academicDb.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded Development-only Slice 3A Teaching Schedules & Scheduled Lessons across PLATOON and CUSTOM offerings.");
    }

    private static void AddLessonLecturers(
        AcademicDbContext academicDb,
        Guid lessonId,
        Guid mainLecturerId,
        IReadOnlyCollection<Guid> supportingLecturerIds)
    {
        academicDb.ScheduledLessonLecturers.Add(ScheduledLessonLecturer.Create(
            lessonId,
            mainLecturerId,
            LecturerAssignmentRole.Main));

        foreach (var supId in supportingLecturerIds)
        {
            academicDb.ScheduledLessonLecturers.Add(ScheduledLessonLecturer.Create(
                lessonId,
                supId,
                LecturerAssignmentRole.Supporting));
        }
    }
}
