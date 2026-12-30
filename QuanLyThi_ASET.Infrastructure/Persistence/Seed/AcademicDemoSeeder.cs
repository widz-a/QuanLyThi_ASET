using System.Text.Json;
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
    public static readonly Guid DemoCourseOfferingPttkB7Id = Guid.Parse("33333333-3333-4333-8333-333333333302");
    public static readonly Guid DemoCourseOfferingNgoaiNguN1Id = Guid.Parse("33333333-3333-4333-8333-333333333303");
    public static readonly Guid DemoCourseOfferingNgoaiNguN2Id = Guid.Parse("33333333-3333-4333-8333-333333333304");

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
            await SeedDevelopmentClassJournalsAsync(academicDb, now, logger, cancellationToken);
            await SeedDevelopmentEligibilityReviewsAsync(academicDb, personnelDb, now, logger, cancellationToken);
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

        // 3. Subjects from the Development catalog workbook.
        var facultyIds = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase)
        {
            ["K1"] = PersonnelDemoSeeder.DemoFacultyLlctId,
            ["K2"] = PersonnelDemoSeeder.DemoFacultyK2Id,
            ["K3"] = PersonnelDemoSeeder.DemoFacultyK3Id,
            ["K4"] = IdentityCatalogAndDemoSeeder.DemoFacultyK4Id,
            ["K5"] = PersonnelDemoSeeder.DemoFacultyK5Id,
            ["K12"] = IdentityCatalogAndDemoSeeder.DemoFacultyK12Id
        };
        var subjectSpecs = new (string FacultyCode, int Sequence, string Name, bool HasPractice)[]
        {
            ("K1", 1, "Triết học Mác-Lênin", false),
            ("K1", 2, "Kinh tế chính trị", false),
            ("K1", 3, "Tư tưởng Hồ Chí Minh", false),
            ("K2", 1, "Lý luận chung nhà nước và pháp luật", false),
            ("K2", 2, "Luật Hình sự", false),
            ("K2", 3, "Luật Dân sự", false),
            ("K3", 1, "Nghiệp vụ cơ sở", false),
            ("K3", 2, "Lịch sử Công an nhân dân", false),
            ("K4", 1, "Ngoại ngữ 1", false),
            ("K5", 1, "Võ thuật Công an nhân dân", false),
            ("K5", 2, "Giáo dục quốc phòng", false),
            ("K12", 1, "Cấu trúc dữ liệu và giải thuật", true),
            ("K12", 2, "Phân tích và thiết kế hệ thống thông tin", true)
        };
        var subjects = subjectSpecs.Select(spec => Subject.Create(
            Subject.GenerateCode(spec.FacultyCode, spec.Sequence),
            spec.Name,
            facultyIds[spec.FacultyCode],
            spec.HasPractice,
            "Môn học mẫu theo danh mục Excel Development.",
            now,
            "dev-demo-seeder")).ToArray();
        var subjectsByName = subjects.ToDictionary(subject => subject.Name, StringComparer.OrdinalIgnoreCase);
        var subCtdl = subjectsByName["Cấu trúc dữ liệu và giải thuật"];
        var subPttk = subjectsByName["Phân tích và thiết kế hệ thống thông tin"];
        var subNgoaiNgu = subjectsByName["Ngoại ngữ 1"];
        academicDb.Subjects.AddRange(subjects);
        await academicDb.SaveChangesAsync(cancellationToken);

        // Load Lecturers from [Personnel]
        var lecturersByStaffCode = await (
            from l in personnelDb.Lecturers.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on l.StaffId equals s.Id
            select new { s.StaffCode, LecturerId = l.Id })
            .ToDictionaryAsync(x => x.StaffCode, x => x.LecturerId, StringComparer.OrdinalIgnoreCase, cancellationToken);

        if (!lecturersByStaffCode.TryGetValue("GV-CNTT-01", out var lecGv01Id)
            || !lecturersByStaffCode.TryGetValue("GV-CNTT-02", out var lecGv02Id)
            || !lecturersByStaffCode.TryGetValue("CB-KHOA-K4-01", out var lecKhoaK4Id))
        {
            return;
        }

        // 4. Seed 3 Course Offerings (2 PLATOON + 1 CUSTOM)
        await SeedSingleOfferingWithSnapshotAsync(
            academicDb,
            personnelDb,
            explicitId: IdentityCatalogAndDemoSeeder.DemoCourseOfferingId,
            code: "HP-CTDL-261-B8",
            semesterId: sem2627Hk1.Id,
            subjectId: subCtdl.Id,
            classId: IdentityCatalogAndDemoSeeder.DemoPlatoonB8D14Id,
            hasPractice: true,
            targetStatus: CourseOfferingStatus.Teaching,
            mainLecturerId: lecGv01Id,
            supportingLecturerIds: [lecGv02Id],
            now: now,
            cancellationToken: cancellationToken);

        await SeedSingleOfferingWithSnapshotAsync(
            academicDb,
            personnelDb,
            explicitId: DemoCourseOfferingPttkB7Id,
            code: "HP-PTTKHT-261-B7",
            semesterId: sem2627Hk1.Id,
            subjectId: subPttk.Id,
            classId: IdentityCatalogAndDemoSeeder.DemoPlatoonB7D14Id,
            hasPractice: true,
            targetStatus: CourseOfferingStatus.Open,
            mainLecturerId: lecGv02Id,
            supportingLecturerIds: [],
            now: now,
            cancellationToken: cancellationToken);

        await SeedSingleOfferingWithSnapshotAsync(
            academicDb,
            personnelDb,
            explicitId: DemoCourseOfferingNgoaiNguN1Id,
            code: "HP-NN1-261-N1",
            semesterId: sem2627Hk1.Id,
            subjectId: subNgoaiNgu.Id,
            classId: PersonnelDemoSeeder.DemoCustomClassNgoaiNguN1Id,
            hasPractice: false,
            targetStatus: CourseOfferingStatus.Teaching,
            mainLecturerId: lecKhoaK4Id,
            supportingLecturerIds: [],
            now: now,
            cancellationToken: cancellationToken);

        await SeedSingleOfferingWithSnapshotAsync(
            academicDb,
            personnelDb,
            explicitId: DemoCourseOfferingNgoaiNguN2Id,
            code: "HP-NN1-261-N2",
            semesterId: sem2627Hk1.Id,
            subjectId: subNgoaiNgu.Id,
            classId: PersonnelDemoSeeder.DemoCustomClassNgoaiNguN2Id,
            hasPractice: false,
            targetStatus: CourseOfferingStatus.Teaching,
            mainLecturerId: lecKhoaK4Id,
            supportingLecturerIds: [],
            now: now,
            cancellationToken: cancellationToken);

        await academicDb.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded Development-only [Academic] demo data (2 AcademicYears, 3 Semesters, {SubjectCount} catalog Subjects, 4 CourseOfferings with Snapshot Rosters).", subjects.Length);

        await SeedDevelopmentTeachingSchedulesAsync(academicDb, now, logger, cancellationToken);
        await SeedDevelopmentClassJournalsAsync(academicDb, now, logger, cancellationToken);
        await SeedDevelopmentEligibilityReviewsAsync(academicDb, personnelDb, now, logger, cancellationToken);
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

        if (!offerings.TryGetValue(IdentityCatalogAndDemoSeeder.DemoCourseOfferingId, out var coCtdlB8)
            || !offerings.TryGetValue(DemoCourseOfferingPttkB7Id, out var coPttkB7)
            || !offerings.TryGetValue(DemoCourseOfferingNgoaiNguN1Id, out var coNgoaiNguN1)
            || !offerings.TryGetValue(DemoCourseOfferingNgoaiNguN2Id, out var coNgoaiNguN2))
        {
            return;
        }

        var offeringLecturers = await academicDb.CourseOfferingLecturers
            .AsNoTracking()
            .Where(l => l.IsActive)
            .ToListAsync(cancellationToken);
        var lecsByOffering = offeringLecturers.ToLookup(l => l.CourseOfferingId);

        // 1. Schedule for HP-CTDL-261-B8 (PLATOON B8-D14, Target = 45 tiết, Mondays periods 1-4 at P.201 + 1 Cancelled & Make-Up on Friday)
        var ctdlMain = lecsByOffering[coCtdlB8.Id].First(x => x.Role == LecturerAssignmentRole.Main).LecturerId;
        var ctdlSups = lecsByOffering[coCtdlB8.Id].Where(x => x.Role == LecturerAssignmentRole.Supporting).Select(x => x.LecturerId).ToList();

        var schCtdl = TeachingSchedule.Create(
            coCtdlB8.Id,
            coCtdlB8.SemesterId,
            coCtdlB8.ClassId,
            targetPlannedPeriods: 45,
            notes: "Kế hoạch giảng dạy học kỳ 1 (2026-2027) cho Trung đội B8-D14",
            now,
            "dev-demo-seeder");
        schCtdl.Publish(now, "dev-demo-seeder");
        academicDb.TeachingSchedules.Add(schCtdl);

        var ctdlDates = new (DateOnly Date, string Content, bool CancelAndMakeUp)[]
        {
            (new DateOnly(2026, 12, 7), "Bài 1: Cấu trúc dữ liệu tuyến tính và cách tổ chức dữ liệu", false),
            (new DateOnly(2026, 12, 14), "Bài 2: Phân tích độ phức tạp và thuật toán sắp xếp", true),
            (new DateOnly(2026, 12, 21), "Bài 3: Cây, đồ thị và các thuật toán duyệt", false),
            (new DateOnly(2026, 12, 28), "Bài 4: Thực hành thiết kế và cài đặt giải thuật", false)
        };

        foreach (var item in ctdlDates)
        {
            var lesson = ScheduledLesson.Create(
                schCtdl.Id,
                coCtdlB8.Id,
                coCtdlB8.ClassId,
                item.Date,
                startPeriod: 1,
                endPeriod: 4,
                ScheduledLessonKind.Regular,
                ScheduledLessonStatus.Scheduled,
                ctdlMain,
                "P.201 - Giảng đường A1",
                item.Content,
                isAuthorizedAssignmentOverride: false,
                assignmentOverrideReason: null,
                referenceScheduledLessonId: null,
                changeOrMakeUpReason: null,
                now,
                "dev-demo-seeder");

            academicDb.ScheduledLessons.Add(lesson);
            AddLessonLecturers(academicDb, lesson.Id, ctdlMain, ctdlSups);

            if (item.CancelAndMakeUp)
            {
                lesson.MarkRescheduledOut(now, "dev-demo-seeder", "Chuyển sang sáng Thứ Sáu 18/12/2026 do lớp tham gia huấn luyện điều lệnh Học viện");

                var makeUp = ScheduledLesson.Create(
                    schCtdl.Id,
                    coCtdlB8.Id,
                    coCtdlB8.ClassId,
                    new DateOnly(2026, 12, 18),
                    startPeriod: 1,
                    endPeriod: 4,
                    ScheduledLessonKind.MakeUp,
                    ScheduledLessonStatus.Scheduled,
                    ctdlMain,
                    "P.203 - Phòng máy thực hành ATTT",
                    "Bài 2 (Học bù): Phân tích độ phức tạp và thuật toán sắp xếp",
                    isAuthorizedAssignmentOverride: false,
                    assignmentOverrideReason: null,
                    referenceScheduledLessonId: lesson.Id,
                    changeOrMakeUpReason: "Bù buổi ngày 14/12/2026 do lịch huấn luyện điều lệnh",
                    now,
                    "dev-demo-seeder");

                academicDb.ScheduledLessons.Add(makeUp);
                AddLessonLecturers(academicDb, makeUp.Id, ctdlMain, ctdlSups);

                academicDb.ScheduleChangeHistories.Add(ScheduleChangeHistory.Record(
                    schCtdl.Id,
                    coCtdlB8.Id,
                    makeUp.Id,
                    lesson.Id,
                    ScheduleChangeType.MakeUpScheduled,
                    """{"LessonDate":"14/12/2026","StartPeriod":1,"EndPeriod":4,"Room":"P.201 - Giảng đường A1"}""",
                    """{"LessonDate":"18/12/2026","StartPeriod":1,"EndPeriod":4,"Room":"P.203 - Phòng máy thực hành ATTT"}""",
                    "Bù buổi ngày 14/12/2026 do lịch huấn luyện điều lệnh",
                    coCtdlB8.ClassId,
                    "B8-D14",
                    4,
                    "[]",
                    now,
                    "dev-demo-seeder",
                    null));
            }
        }

        // 2. Schedule for HP-PTTKHT-261-B7 (PLATOON B7-D14, Target = 45 tiết, Tuesdays periods 1-4 at P.302)
        var pttkMain = lecsByOffering[coPttkB7.Id].First(x => x.Role == LecturerAssignmentRole.Main).LecturerId;
        var schPttk = TeachingSchedule.Create(
            coPttkB7.Id,
            coPttkB7.SemesterId,
            coPttkB7.ClassId,
            targetPlannedPeriods: 45,
            notes: "Kế hoạch giảng dạy Phân tích và thiết kế hệ thống thông tin cho Trung đội B7-D14",
            now,
            "dev-demo-seeder");
        schPttk.Publish(now, "dev-demo-seeder");
        academicDb.TeachingSchedules.Add(schPttk);

        foreach (var (date, content) in new[]
        {
            (new DateOnly(2026, 12, 15), "Chuyên đề 1: Thu thập yêu cầu và mô hình hóa quy trình hệ thống"),
            (new DateOnly(2026, 12, 22), "Chuyên đề 2: Thiết kế kiến trúc, dữ liệu và giao diện hệ thống")
        })
        {
            var lesson = ScheduledLesson.Create(
                schPttk.Id,
                coPttkB7.Id,
                coPttkB7.ClassId,
                date,
                startPeriod: 1,
                endPeriod: 4,
                ScheduledLessonKind.Regular,
                ScheduledLessonStatus.Scheduled,
                pttkMain,
                "P.302 - Phòng máy thực hành",
                content,
                false,
                null,
                null,
                null,
                now,
                "dev-demo-seeder");

            academicDb.ScheduledLessons.Add(lesson);
            AddLessonLecturers(academicDb, lesson.Id, pttkMain, []);
        }

        // 3. Schedule for HP-NN1-261-N1 (CUSTOM NN1-N1-D14, Target = 30 tiết, Wednesdays periods 1-3 at P.105 - zero conflict with B8/B7!)
        var ngoaiNguMain = lecsByOffering[coNgoaiNguN1.Id].First(x => x.Role == LecturerAssignmentRole.Main).LecturerId;
        var schNgoaiNguN1 = TeachingSchedule.Create(
            coNgoaiNguN1.Id,
            coNgoaiNguN1.SemesterId,
            coNgoaiNguN1.ClassId,
            targetPlannedPeriods: 30,
            notes: "Lịch giảng dạy lớp CUSTOM Ngoại ngữ 1 Nhóm 1",
            now,
            "dev-demo-seeder");
        schNgoaiNguN1.Publish(now, "dev-demo-seeder");
        academicDb.TeachingSchedules.Add(schNgoaiNguN1);

        foreach (var (date, content) in new[]
        {
            (new DateOnly(2026, 12, 16), "Bài 1: Nghe và phát âm cơ bản"),
            (new DateOnly(2026, 12, 23), "Bài 2: Từ vựng và hội thoại thông dụng")
        })
        {
            var lesson = ScheduledLesson.Create(
                schNgoaiNguN1.Id,
                coNgoaiNguN1.Id,
                coNgoaiNguN1.ClassId,
                date,
                startPeriod: 1,
                endPeriod: 3,
                ScheduledLessonKind.Regular,
                ScheduledLessonStatus.Scheduled,
                ngoaiNguMain,
                "P.105 - Phòng học",
                content,
                false,
                null,
                null,
                null,
                now,
                "dev-demo-seeder");

            academicDb.ScheduledLessons.Add(lesson);
            AddLessonLecturers(academicDb, lesson.Id, ngoaiNguMain, []);
        }

        var schNgoaiNguN2 = TeachingSchedule.Create(
            coNgoaiNguN2.Id,
            coNgoaiNguN2.SemesterId,
            coNgoaiNguN2.ClassId,
            targetPlannedPeriods: 30,
            notes: "Lịch giảng dạy lớp CUSTOM Ngoại ngữ 1 Nhóm 2",
            now,
            "dev-demo-seeder");
        schNgoaiNguN2.Publish(now, "dev-demo-seeder");
        academicDb.TeachingSchedules.Add(schNgoaiNguN2);

        foreach (var (date, content) in new[]
        {
            (new DateOnly(2026, 12, 17), "Bài 1: Nghe hiểu và phát âm"),
            (new DateOnly(2026, 12, 24), "Bài 2: Từ vựng theo chủ đề và giao tiếp")
        })
        {
            var lesson = ScheduledLesson.Create(
                schNgoaiNguN2.Id,
                coNgoaiNguN2.Id,
                coNgoaiNguN2.ClassId,
                date,
                startPeriod: 1,
                endPeriod: 3,
                ScheduledLessonKind.Regular,
                ScheduledLessonStatus.Scheduled,
                ngoaiNguMain,
                "P.106 - Phòng học",
                content,
                false,
                null,
                null,
                null,
                now,
                "dev-demo-seeder");

            academicDb.ScheduledLessons.Add(lesson);
            AddLessonLecturers(academicDb, lesson.Id, ngoaiNguMain, []);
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

    private static async Task SeedDevelopmentClassJournalsAsync(
        AcademicDbContext academicDb,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await academicDb.ElectronicClassJournals.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var ctdlOfferingId = IdentityCatalogAndDemoSeeder.DemoCourseOfferingId;
        var ngoaiNguN1OfferingId = DemoCourseOfferingNgoaiNguN1Id;

        var scheduledLessons = await academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(l => (l.CourseOfferingId == ctdlOfferingId || l.CourseOfferingId == ngoaiNguN1OfferingId)
                        && l.Status == ScheduledLessonStatus.Scheduled)
            .OrderBy(l => l.LessonDate)
            .ToListAsync(cancellationToken);

        var rosterStudents = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => (s.CourseOfferingId == ctdlOfferingId || s.CourseOfferingId == ngoaiNguN1OfferingId)
                        && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        var ctdlSlots = scheduledLessons.Where(l => l.CourseOfferingId == ctdlOfferingId).ToList();
        var ngoaiNguN1Slots = scheduledLessons.Where(l => l.CourseOfferingId == ngoaiNguN1OfferingId).ToList();
        var ctdlRoster = rosterStudents.Where(s => s.CourseOfferingId == ctdlOfferingId).ToList();
        var ngoaiNguN1Roster = rosterStudents.Where(s => s.CourseOfferingId == ngoaiNguN1OfferingId).ToList();

        if (ctdlSlots.Count < 3 || ctdlRoster.Count == 0 || ngoaiNguN1Slots.Count < 1 || ngoaiNguN1Roster.Count == 0)
        {
            return;
        }

        // 1. HP-CTDL-261-B8 Session 1 (07/12/2026): LecturerConfirmed + ClassManagerVerified (v1) with 1 Excused absence
        var slot1 = ctdlSlots[0];
        var actual1 = ActualLesson.Create(
            slot1.CourseOfferingId,
            slot1.ClassId,
            slot1,
            ActualLessonOriginType.ScheduledSlot,
            slot1.LessonDate,
            slot1.StartPeriod,
            slot1.EndPeriod,
            slot1.MainLecturerId,
            isSubstituteTeaching: false,
            replacedLecturerId: null,
            substituteOrAdHocReason: null,
            actualRoomOrLocationName: slot1.RoomOrLocationName,
            periodVarianceExplanation: null,
            variancePolicy: ClassJournalPeriodVariancePolicy.Default,
            now: now,
            actor: "giangvien_01");

        var journal1Id = Guid.NewGuid();
        var att1 = ctdlRoster.Select((st, idx) =>
        {
            bool isExcused = idx == ctdlRoster.Count - 1;
            return AttendanceRecord.Create(
                journal1Id,
                actual1.Id,
                slot1.CourseOfferingId,
                st.StudentId,
                st.RosterOrderNumber,
                st.SnapshotStudentCode,
                st.SnapshotStudentFullName,
                st.SnapshotClassCode,
                actual1.ActualPeriodCount,
                isExcused ? LessonAttendanceStatus.ExcusedAbsence : LessonAttendanceStatus.Present,
                attendedPeriods: isExcused ? 0 : actual1.ActualPeriodCount,
                excusedAbsentPeriods: isExcused ? actual1.ActualPeriodCount : 0,
                unexcusedAbsentPeriods: 0,
                absenceReasonOrNote: isExcused ? "Khám sức khỏe định kỳ có giấy xác nhận Quân y" : null,
                now: now,
                actor: "giangvien_01");
        }).ToList();

        var journal1 = ElectronicClassJournal.CreateDraft(
            actual1.Id,
            slot1.CourseOfferingId,
            slot1.ClassId,
            lessonContent: slot1.PlannedContent,
            contentCompletionStatus: LessonContentCompletionStatus.Completed,
            contentAdjustmentOrIncompleteReason: null,
            learningAndDisciplineRemarks: "Quân số nghiêm túc, thảo luận sôi nổi về cấu trúc dữ liệu tuyến tính.",
            generalNotes: null,
            attendanceRecords: att1,
            expectedActiveRosterCount: ctdlRoster.Count,
            now: now,
            actor: "giangvien_01",
            explicitId: journal1Id);

        var (snap1Lec, ev1Lec) = journal1.ConfirmByLecturer(
            slot1.MainLecturerId,
            actual1.TaughtByLecturerId,
            null,
            "giangvien_01",
            $$$"""{"CourseOffering":"HP-CTDL-261-B8","Date":"{{{slot1.LessonDate:dd/MM/yyyy}}}","Version":1,"Stage":"LecturerConfirmed"}""",
            now);

        var (snap1Mgr, ev1Mgr) = journal1.VerifyByClassManager(
            null,
            "chunhiem_b1",
            "Đã đối chiếu quân số trung đội B8-D14 khớp giấy phép Quân y.",
            $$$"""{"CourseOffering":"HP-CTDL-261-B8","Date":"{{{slot1.LessonDate:dd/MM/yyyy}}}","Version":1,"Stage":"ClassManagerVerified"}""",
            now);

        academicDb.ActualLessons.Add(actual1);
        academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(actual1.Id, slot1.MainLecturerId, LecturerAssignmentRole.Main));
        academicDb.ElectronicClassJournals.Add(journal1);
        academicDb.AttendanceRecords.AddRange(att1);
        academicDb.ClassJournalVersionSnapshots.AddRange(snap1Lec, snap1Mgr);
        academicDb.ClassJournalConfirmationEvents.AddRange(ev1Lec, ev1Mgr);

        // 2. HP-CTDL-261-B8 Session 2 (Make-up 18/12/2026): LecturerConfirmed (awaiting ClassManagerVerified) with 1 partial Unexcused absence
        var slot2 = ctdlSlots[1];
        var actual2 = ActualLesson.Create(
            slot2.CourseOfferingId,
            slot2.ClassId,
            slot2,
            ActualLessonOriginType.ScheduledSlot,
            slot2.LessonDate,
            slot2.StartPeriod,
            slot2.EndPeriod,
            slot2.MainLecturerId,
            isSubstituteTeaching: false,
            replacedLecturerId: null,
            substituteOrAdHocReason: null,
            actualRoomOrLocationName: slot2.RoomOrLocationName,
            periodVarianceExplanation: null,
            variancePolicy: ClassJournalPeriodVariancePolicy.Default,
            now: now,
            actor: "giangvien_01");

        var journal2Id = Guid.NewGuid();
        var att2 = ctdlRoster.Select((st, idx) =>
        {
            bool partialUnexcused = idx == 1 && actual2.ActualPeriodCount >= 2;
            return AttendanceRecord.Create(
                journal2Id,
                actual2.Id,
                slot2.CourseOfferingId,
                st.StudentId,
                st.RosterOrderNumber,
                st.SnapshotStudentCode,
                st.SnapshotStudentFullName,
                st.SnapshotClassCode,
                actual2.ActualPeriodCount,
                partialUnexcused ? LessonAttendanceStatus.UnexcusedAbsence : LessonAttendanceStatus.Present,
                attendedPeriods: partialUnexcused ? actual2.ActualPeriodCount - 2 : actual2.ActualPeriodCount,
                excusedAbsentPeriods: 0,
                unexcusedAbsentPeriods: partialUnexcused ? 2 : 0,
                absenceReasonOrNote: partialUnexcused ? "Vắng không phép 2 tiết cuối buổi học bù" : null,
                now: now,
                actor: "giangvien_01");
        }).ToList();

        var journal2 = ElectronicClassJournal.CreateDraft(
            actual2.Id,
            slot2.CourseOfferingId,
            slot2.ClassId,
            lessonContent: slot2.PlannedContent,
            contentCompletionStatus: LessonContentCompletionStatus.Completed,
            contentAdjustmentOrIncompleteReason: null,
            learningAndDisciplineRemarks: "Đã hoàn thành bài tập phân tích độ phức tạp và thuật toán sắp xếp trong buổi học bù.",
            generalNotes: null,
            attendanceRecords: att2,
            expectedActiveRosterCount: ctdlRoster.Count,
            now: now,
            actor: "giangvien_01",
            explicitId: journal2Id);

        var (snap2Lec, ev2Lec) = journal2.ConfirmByLecturer(
            slot2.MainLecturerId,
            actual2.TaughtByLecturerId,
            null,
            "giangvien_01",
            $$$"""{"CourseOffering":"HP-CTDL-261-B8","Date":"{{{slot2.LessonDate:dd/MM/yyyy}}}","Version":1,"Stage":"LecturerConfirmed"}""",
            now);

        academicDb.ActualLessons.Add(actual2);
        academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(actual2.Id, slot2.MainLecturerId, LecturerAssignmentRole.Main));
        academicDb.ElectronicClassJournals.Add(journal2);
        academicDb.AttendanceRecords.AddRange(att2);
        academicDb.ClassJournalVersionSnapshots.Add(snap2Lec);
        academicDb.ClassJournalConfirmationEvents.Add(ev2Lec);

        // 3. HP-CTDL-261-B8 Session 3 (21/12/2026): Draft with room discrepancy (taught at P.205 instead of P.201) to showcase FR-LOG-008 & FR-LOG-009 alerts
        var slot3 = ctdlSlots[2];
        var actual3 = ActualLesson.Create(
            slot3.CourseOfferingId,
            slot3.ClassId,
            slot3,
            ActualLessonOriginType.ScheduledSlot,
            slot3.LessonDate,
            slot3.StartPeriod,
            slot3.EndPeriod,
            slot3.MainLecturerId,
            isSubstituteTeaching: false,
            replacedLecturerId: null,
            substituteOrAdHocReason: null,
            actualRoomOrLocationName: "P.205 - Phòng máy Lab Bảo mật",
            periodVarianceExplanation: null,
            variancePolicy: ClassJournalPeriodVariancePolicy.Default,
            now: now,
            actor: "giangvien_01");

        var journal3Id = Guid.NewGuid();
        var att3 = ctdlRoster.Select(st => AttendanceRecord.Create(
            journal3Id,
            actual3.Id,
            slot3.CourseOfferingId,
            st.StudentId,
            st.RosterOrderNumber,
            st.SnapshotStudentCode,
            st.SnapshotStudentFullName,
            st.SnapshotClassCode,
            actual3.ActualPeriodCount,
            LessonAttendanceStatus.Present,
            attendedPeriods: actual3.ActualPeriodCount,
            excusedAbsentPeriods: 0,
            unexcusedAbsentPeriods: 0,
            absenceReasonOrNote: null,
            now: now,
            actor: "giangvien_01")).ToList();

        var journal3 = ElectronicClassJournal.CreateDraft(
            actual3.Id,
            slot3.CourseOfferingId,
            slot3.ClassId,
            lessonContent: slot3.PlannedContent,
            contentCompletionStatus: LessonContentCompletionStatus.PartiallyCompleted,
            contentAdjustmentOrIncompleteReason: "Chuyển phần demo kiểm thử phiên đăng nhập sang đầu buổi 4 do cấu hình máy trạm Lab.",
            learningAndDisciplineRemarks: "100% học viên có mặt đầy đủ.",
            generalNotes: "Chuyển tạm sang phòng máy P.205 để thực hành.",
            attendanceRecords: att3,
            expectedActiveRosterCount: ctdlRoster.Count,
            now: now,
            actor: "giangvien_01",
            explicitId: journal3Id);

        academicDb.ActualLessons.Add(actual3);
        academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(actual3.Id, slot3.MainLecturerId, LecturerAssignmentRole.Main));
        academicDb.ElectronicClassJournals.Add(journal3);
        academicDb.AttendanceRecords.AddRange(att3);

        // 4. HP-NN1-261-N1 (CUSTOM Class NN1-N1-D14, 16/12/2026): LecturerConfirmed (v1)
        var ngoaiNguN1Slot1 = ngoaiNguN1Slots[0];
        var ngoaiNguN1Actual1 = ActualLesson.Create(
            ngoaiNguN1Slot1.CourseOfferingId,
            ngoaiNguN1Slot1.ClassId,
            ngoaiNguN1Slot1,
            ActualLessonOriginType.ScheduledSlot,
            ngoaiNguN1Slot1.LessonDate,
            ngoaiNguN1Slot1.StartPeriod,
            ngoaiNguN1Slot1.EndPeriod,
            ngoaiNguN1Slot1.MainLecturerId,
            isSubstituteTeaching: false,
            replacedLecturerId: null,
            substituteOrAdHocReason: null,
            actualRoomOrLocationName: ngoaiNguN1Slot1.RoomOrLocationName,
            periodVarianceExplanation: null,
            variancePolicy: ClassJournalPeriodVariancePolicy.Default,
            now: now,
            actor: "khoa_cntt");

        var ngoaiNguN1Journal1Id = Guid.NewGuid();
        var ngoaiNguN1Att1 = ngoaiNguN1Roster.Select(st => AttendanceRecord.Create(
            ngoaiNguN1Journal1Id,
            ngoaiNguN1Actual1.Id,
            ngoaiNguN1Slot1.CourseOfferingId,
            st.StudentId,
            st.RosterOrderNumber,
            st.SnapshotStudentCode,
            st.SnapshotStudentFullName,
            st.SnapshotClassCode,
            ngoaiNguN1Actual1.ActualPeriodCount,
            LessonAttendanceStatus.Present,
            attendedPeriods: ngoaiNguN1Actual1.ActualPeriodCount,
            excusedAbsentPeriods: 0,
            unexcusedAbsentPeriods: 0,
            absenceReasonOrNote: null,
            now: now,
            actor: "khoa_cntt")).ToList();

        var ngoaiNguN1Journal1 = ElectronicClassJournal.CreateDraft(
            ngoaiNguN1Actual1.Id,
            ngoaiNguN1Slot1.CourseOfferingId,
            ngoaiNguN1Slot1.ClassId,
            lessonContent: ngoaiNguN1Slot1.PlannedContent,
            contentCompletionStatus: LessonContentCompletionStatus.Completed,
            contentAdjustmentOrIncompleteReason: null,
            learningAndDisciplineRemarks: "Lớp ghép Ngoại ngữ 1 học tập tích cực.",
            generalNotes: null,
            attendanceRecords: ngoaiNguN1Att1,
            expectedActiveRosterCount: ngoaiNguN1Roster.Count,
            now: now,
            actor: "khoa_cntt",
            explicitId: ngoaiNguN1Journal1Id);

        var (ngoaiNguN1Snap1, ngoaiNguN1Ev1) = ngoaiNguN1Journal1.ConfirmByLecturer(
            ngoaiNguN1Slot1.MainLecturerId,
            ngoaiNguN1Actual1.TaughtByLecturerId,
            null,
            "khoa_cntt",
            $$$"""{"CourseOffering":"HP-NN1-261-N1","Date":"{{{ngoaiNguN1Slot1.LessonDate:dd/MM/yyyy}}}","Version":1,"Stage":"LecturerConfirmed"}""",
            now);

        academicDb.ActualLessons.Add(ngoaiNguN1Actual1);
        academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(ngoaiNguN1Actual1.Id, ngoaiNguN1Slot1.MainLecturerId, LecturerAssignmentRole.Main));
        academicDb.ElectronicClassJournals.Add(ngoaiNguN1Journal1);
        academicDb.AttendanceRecords.AddRange(ngoaiNguN1Att1);
        academicDb.ClassJournalVersionSnapshots.Add(ngoaiNguN1Snap1);
        academicDb.ClassJournalConfirmationEvents.Add(ngoaiNguN1Ev1);

        await academicDb.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded Development-only Slice 3B Electronic Class Journals across PLATOON and CUSTOM Course Offerings.");
    }

    private static async Task SeedDevelopmentEligibilityReviewsAsync(
        AcademicDbContext academicDb,
        PersonnelDbContext personnelDb,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (await academicDb.ExamEligibilityApprovalRecords.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var homeroomB8 = await (
            from h in personnelDb.HomeroomAssignments.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on h.StaffId equals s.Id
            where h.ClassId == IdentityCatalogAndDemoSeeder.DemoPlatoonB8D14Id
                  && h.EndAt == null
                  && s.UserId != null
            select new
            {
                AssignmentId = h.Id,
                StaffId = s.Id,
                UserId = s.UserId!.Value,
                s.StaffCode,
                s.FullName
            })
            .FirstOrDefaultAsync(cancellationToken);

        var homeroomB7Staff = await (
            from h in personnelDb.HomeroomAssignments.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on h.StaffId equals s.Id
            where h.ClassId == IdentityCatalogAndDemoSeeder.DemoPlatoonB7D14Id
                  && h.EndAt == null
            select new
            {
                StaffId = s.Id,
                s.UserId,
                s.FullName
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (homeroomB8 is null)
        {
            return;
        }

        var targetIds = new[] { IdentityCatalogAndDemoSeeder.DemoCourseOfferingId, DemoCourseOfferingPttkB7Id };
        var offerings = await (
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            join sem in academicDb.Semesters.AsNoTracking() on co.SemesterId equals sem.Id
            join yr in academicDb.AcademicYears.AsNoTracking() on sem.AcademicYearId equals yr.Id
            where targetIds.Contains(co.Id)
            select new
            {
                Offering = co,
                Subject = sub,
                Semester = sem,
                Year = yr
            })
            .ToDictionaryAsync(x => x.Offering.Id, cancellationToken);

        if (!offerings.TryGetValue(IdentityCatalogAndDemoSeeder.DemoCourseOfferingId, out var ctdlMeta)
            || !offerings.TryGetValue(DemoCourseOfferingPttkB7Id, out var dtsoMeta))
        {
            return;
        }

        var classesMap = await personnelDb.Classes
            .AsNoTracking()
            .Where(c => c.Id == ctdlMeta.Offering.ClassId || c.Id == dtsoMeta.Offering.ClassId)
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var facultiesMap = await personnelDb.Faculties
            .AsNoTracking()
            .Where(f => f.Id == ctdlMeta.Subject.FacultyId || f.Id == dtsoMeta.Subject.FacultyId)
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        var policy = ExamEligibilityPolicyOptions.Default;

        // 1. Approved v1 + Frozen ApprovalSnapshot for HP-CTDL-261-B8 (evaluated as of 20/12/2026 after Sessions 1 & 2 confirmed)
        var ctdlEvalTime = new DateTimeOffset(2026, 12, 20, 16, 0, 0, TimeSpan.FromHours(7));
        var ctdlEvalDate = DateOnly.FromDateTime(ctdlEvalTime.DateTime);
        var ctdlRoster = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => s.CourseOfferingId == ctdlMeta.Offering.Id && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        if (ctdlRoster.Count > 0
            && classesMap.TryGetValue(ctdlMeta.Offering.ClassId, out var b1Class)
            && facultiesMap.TryGetValue(ctdlMeta.Subject.FacultyId, out var cnttFaculty))
        {
            var ctdlStudentIds = ctdlRoster.Select(r => r.StudentId).ToList();
            var ctdlStatuses = await personnelDb.Students
                .AsNoTracking()
                .Where(st => ctdlStudentIds.Contains(st.Id))
                .ToDictionaryAsync(st => st.Id, st => st.Status, cancellationToken);

            var ctdlSchedule = await academicDb.TeachingSchedules
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.CourseOfferingId == ctdlMeta.Offering.Id, cancellationToken);
            var ctdlLessons = await academicDb.ScheduledLessons
                .AsNoTracking()
                .Where(l => l.CourseOfferingId == ctdlMeta.Offering.Id)
                .ToListAsync(cancellationToken);

            int ctdlPlannedPeriods = AttendanceEligibilityEvaluator.ResolvePlannedPeriodsFromSchedule(ctdlSchedule, ctdlLessons);

            var ctdlSessions = await (
                from j in academicDb.ElectronicClassJournals.AsNoTracking()
                join a in academicDb.ActualLessons.AsNoTracking() on j.ActualLessonId equals a.Id
                where j.CourseOfferingId == ctdlMeta.Offering.Id && a.ActualDate <= ctdlEvalDate
                select new
                {
                    JournalId = j.Id,
                    a.ActualPeriodCount,
                    IsConfirmed = j.Status == ClassJournalStatus.LecturerConfirmed || j.Status == ClassJournalStatus.ClassManagerVerified
                })
                .ToListAsync(cancellationToken);

            var ctdlJournalIds = ctdlSessions.Select(x => x.JournalId).ToList();
            var ctdlAttRecords = await academicDb.AttendanceRecords
                .AsNoTracking()
                .Where(r => ctdlJournalIds.Contains(r.ElectronicClassJournalId))
                .ToListAsync(cancellationToken);
            var attByStudent = ctdlAttRecords.ToLookup(r => r.StudentId);
            var sessionsById = ctdlSessions.ToDictionary(x => x.JournalId);

            var record1 = ExamEligibilityApprovalRecord.CreateInitialDraft(
                ctdlMeta.Offering.Code,
                ctdlMeta.Offering.Id,
                ctdlMeta.Year.Id,
                ctdlMeta.Semester.Id,
                ctdlMeta.Subject.Id,
                ctdlMeta.Subject.FacultyId,
                ctdlMeta.Offering.ClassId,
                policy,
                homeroomB8.UserId,
                homeroomB8.FullName,
                "chunhiem_b1",
                ctdlEvalTime);

            decimal[] demoBp = [8.5m, 7.0m, 6.5m, 4.5m];
            var assessments1 = new List<ExamEligibilityAssessment>(ctdlRoster.Count);

            for (int idx = 0; idx < ctdlRoster.Count; idx++)
            {
                var st = ctdlRoster[idx];
                var entries = attByStudent[st.StudentId]
                    .Where(r => sessionsById.ContainsKey(r.ElectronicClassJournalId))
                    .Select(r =>
                    {
                        var sess = sessionsById[r.ElectronicClassJournalId];
                        return new TeachingSessionStudentAttendanceEntry(
                            SessionId: r.ElectronicClassJournalId,
                            CourseOfferingId: ctdlMeta.Offering.Id,
                            StudentId: st.StudentId,
                            SessionActualPeriods: sess.ActualPeriodCount,
                            AttendedPeriods: r.AttendedPeriods,
                            ExcusedAbsentPeriods: r.ExcusedAbsentPeriods,
                            UnexcusedAbsentPeriods: r.UnexcusedAbsentPeriods,
                            IsSessionConfirmed: sess.IsConfirmed);
                    })
                    .ToList();

                var attSnap = AttendanceEligibilityEvaluator.EvaluateFromSessions(
                    ctdlMeta.Offering.Id,
                    st.StudentId,
                    ctdlPlannedPeriods,
                    entries,
                    ctdlEvalTime,
                    policy.EffectiveAttendancePolicy);

                var bpScore = demoBp[idx % demoBp.Length];
                var evalInput = new StudentEligibilityEvaluationInput(
                    CourseOfferingId: ctdlMeta.Offering.Id,
                    StudentId: st.StudentId,
                    RosterOrderNumber: st.RosterOrderNumber,
                    SnapshotStudentCode: st.SnapshotStudentCode,
                    SnapshotStudentFullName: st.SnapshotStudentFullName,
                    SnapshotClassId: st.SnapshotClassId,
                    SnapshotClassCode: st.SnapshotClassCode,
                    CurrentStudentStatus: ctdlStatuses.GetValueOrDefault(st.StudentId, StudentStatus.Studying),
                    AttendanceSnapshot: attSnap,
                    MissingPastScheduleJournalCount: 0,
                    ComponentGradeBp: bpScore,
                    IsComponentGradeConfirmed: true);

                var evalResult = ExamEligibilityEvaluator.EvaluateStudent(evalInput, policy);
                assessments1.Add(ExamEligibilityAssessment.CreateFromEvaluation(
                    record1.Id,
                    evalInput,
                    evalResult,
                    bpScore < policy.MinRequiredBp
                        ? "Đã đối chiếu bảng điểm bộ phận của Khoa K12: học viên chưa đạt điểm BP tối thiểu 5,0."
                        : null));
            }

            record1.ApplyEvaluationSummary(assessments1, policy, ctdlEvalTime, "chunhiem_b1");
            var hist1Created = ExamEligibilityWorkflowHistory.Record(
                record1.Id,
                record1.CourseOfferingId,
                record1.VersionNumber,
                EligibilityWorkflowActionType.Created,
                null,
                EligibilityApprovalStatus.Draft,
                homeroomB8.UserId,
                "chunhiem_b1",
                homeroomB8.FullName,
                "Chủ nhiệm lớp tổng hợp biên bản xét tư cách dự thi đợt 1 từ dữ liệu chuyên cần và điểm bộ phận.",
                ctdlEvalTime);

            academicDb.ExamEligibilityApprovalRecords.Add(record1);
            academicDb.ExamEligibilityAssessments.AddRange(assessments1);
            academicDb.ExamEligibilityWorkflowHistories.Add(hist1Created);

            if (record1.NeedsDataCount == 0)
            {
                var hist1Approved = record1.ApproveByHomeroom(
                    homeroomB8.UserId,
                    homeroomB8.StaffId,
                    "chunhiem_b1",
                    homeroomB8.FullName,
                    homeroomB8.AssignmentId,
                    "Đã đối chiếu quân số, phép Quân y và điểm bộ phận Trung đội B8-D14. Nhất trí phê duyệt chốt danh sách dự thi chuyển Phòng QLĐT xếp lịch thi.",
                    ctdlEvalTime.AddMinutes(15));

                var adminCtx1 = new ApprovalSnapshotAdministrativeContext(
                    InstitutionName: "HỌC VIỆN KỸ THUẬT VÀ CÔNG NGHỆ AN NINH",
                    AcademicYearCode: ctdlMeta.Year.Code,
                    AcademicYearName: ctdlMeta.Year.Name,
                    SemesterCode: ctdlMeta.Semester.Code,
                    SemesterName: ctdlMeta.Semester.Name,
                    FacultyCode: cnttFaculty.Code,
                    FacultyName: cnttFaculty.Name,
                    SubjectCode: ctdlMeta.Subject.Code,
                    SubjectName: ctdlMeta.Subject.Name,
                    CourseOfferingCode: ctdlMeta.Offering.Code,
                    ClassCode: b1Class.Code,
                    ClassName: b1Class.Name,
                    ClassType: b1Class.Type);

                var snapshotPayloadJson = JsonSerializer.Serialize(new
                {
                    DocumentCode = record1.Code,
                    ApprovalRecordId = record1.Id,
                    record1.CourseOfferingId,
                    record1.VersionNumber,
                    Header = adminCtx1,
                    Counts = new
                    {
                        record1.TotalStudentsCount,
                        record1.EligibleCount,
                        record1.IneligibleCount,
                        record1.NeedsDataCount
                    },
                    ApprovedBy = homeroomB8.FullName,
                    HomeroomAssignmentId = homeroomB8.AssignmentId,
                    record1.ApprovedAt,
                    Students = assessments1.Select(a => new
                    {
                        a.RosterOrderNumber,
                        a.StudentId,
                        StudentCode = a.SnapshotStudentCode,
                        StudentFullName = a.SnapshotStudentFullName,
                        Classification = a.Classification.ToString(),
                        a.TotalPlannedPeriods,
                        a.TotalAbsentPeriods,
                        a.AttendanceRate,
                        a.ComponentGradeBp,
                        a.IsComponentGradeConfirmed,
                        a.AssessedAt
                    }).ToList()
                });

                var (snapshot1, snapshotItems1) = ApprovalSnapshot.FreezeApprovedRecord(
                    record1,
                    adminCtx1,
                    assessments1,
                    "[]",
                    snapshotPayloadJson);

                academicDb.ExamEligibilityWorkflowHistories.Add(hist1Approved);
                academicDb.ApprovalSnapshots.Add(snapshot1);
                academicDb.ApprovalSnapshotStudentItems.AddRange(snapshotItems1);
            }
        }

        // 2. Draft v1 for HP-PTTKHT-261-B7 showcasing NeedsData (awaiting confirmed BP & class journals)
        var dtsoRoster = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => s.CourseOfferingId == dtsoMeta.Offering.Id && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        if (dtsoRoster.Count > 0)
        {
            var dtsoStudentIds = dtsoRoster.Select(r => r.StudentId).ToList();
            var dtsoStatuses = await personnelDb.Students
                .AsNoTracking()
                .Where(st => dtsoStudentIds.Contains(st.Id))
                .ToDictionaryAsync(st => st.Id, st => st.Status, cancellationToken);

            var dtsoSchedule = await academicDb.TeachingSchedules
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.CourseOfferingId == dtsoMeta.Offering.Id, cancellationToken);
            var dtsoLessons = await academicDb.ScheduledLessons
                .AsNoTracking()
                .Where(l => l.CourseOfferingId == dtsoMeta.Offering.Id)
                .ToListAsync(cancellationToken);

            int dtsoPlannedPeriods = AttendanceEligibilityEvaluator.ResolvePlannedPeriodsFromSchedule(dtsoSchedule, dtsoLessons);
            int missingDtsoJournals = dtsoLessons.Count(l =>
                l.Status == ScheduledLessonStatus.Scheduled && l.LessonDate < DateOnly.FromDateTime(now.DateTime));

            var b7PreparerUserId = homeroomB7Staff?.UserId ?? homeroomB8.UserId;
            var b7PreparerName = homeroomB7Staff?.FullName ?? "Chủ nhiệm Trung đội B7-D14";

            var record2 = ExamEligibilityApprovalRecord.CreateInitialDraft(
                dtsoMeta.Offering.Code,
                dtsoMeta.Offering.Id,
                dtsoMeta.Year.Id,
                dtsoMeta.Semester.Id,
                dtsoMeta.Subject.Id,
                dtsoMeta.Subject.FacultyId,
                dtsoMeta.Offering.ClassId,
                policy,
                b7PreparerUserId,
                b7PreparerName,
                "chunhiem_b2",
                now);

            var assessments2 = dtsoRoster.Select(st =>
            {
                var attSnap = AttendanceEligibilityEvaluator.EvaluateFromSessions(
                    dtsoMeta.Offering.Id,
                    st.StudentId,
                    dtsoPlannedPeriods,
                    [],
                    now,
                    policy.EffectiveAttendancePolicy);

                var evalInput = new StudentEligibilityEvaluationInput(
                    CourseOfferingId: dtsoMeta.Offering.Id,
                    StudentId: st.StudentId,
                    RosterOrderNumber: st.RosterOrderNumber,
                    SnapshotStudentCode: st.SnapshotStudentCode,
                    SnapshotStudentFullName: st.SnapshotStudentFullName,
                    SnapshotClassId: st.SnapshotClassId,
                    SnapshotClassCode: st.SnapshotClassCode,
                    CurrentStudentStatus: dtsoStatuses.GetValueOrDefault(st.StudentId, StudentStatus.Studying),
                    AttendanceSnapshot: attSnap,
                    MissingPastScheduleJournalCount: missingDtsoJournals,
                    ComponentGradeBp: null,
                    IsComponentGradeConfirmed: false);

                var evalResult = ExamEligibilityEvaluator.EvaluateStudent(evalInput, policy);
                return ExamEligibilityAssessment.CreateFromEvaluation(record2.Id, evalInput, evalResult);
            }).ToList();

            record2.ApplyEvaluationSummary(assessments2, policy, now, "chunhiem_b2");
            var hist2Created = ExamEligibilityWorkflowHistory.Record(
                record2.Id,
                record2.CourseOfferingId,
                record2.VersionNumber,
                EligibilityWorkflowActionType.Created,
                null,
                EligibilityApprovalStatus.Draft,
                b7PreparerUserId,
                "chunhiem_b2",
                b7PreparerName,
                "Chủ nhiệm lớp lập biên bản nháp chờ Khoa xác nhận điểm bộ phận và hoàn tất Sổ đầu bài.",
                now);

            academicDb.ExamEligibilityApprovalRecords.Add(record2);
            academicDb.ExamEligibilityAssessments.AddRange(assessments2);
            academicDb.ExamEligibilityWorkflowHistories.Add(hist2Created);
        }

        await academicDb.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded Development-only Slice 3D Exam Eligibility Approval Records & immutable ApprovalSnapshot.");
    }
}
