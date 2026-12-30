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

        var atpmOfferingId = IdentityCatalogAndDemoSeeder.DemoCourseOfferingId;
        var tacnOfferingId = DemoCourseOfferingEng1Id;

        var scheduledLessons = await academicDb.ScheduledLessons
            .AsNoTracking()
            .Where(l => (l.CourseOfferingId == atpmOfferingId || l.CourseOfferingId == tacnOfferingId)
                        && l.Status == ScheduledLessonStatus.Scheduled)
            .OrderBy(l => l.LessonDate)
            .ToListAsync(cancellationToken);

        var rosterStudents = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => (s.CourseOfferingId == atpmOfferingId || s.CourseOfferingId == tacnOfferingId)
                        && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        var atpmSlots = scheduledLessons.Where(l => l.CourseOfferingId == atpmOfferingId).ToList();
        var tacnSlots = scheduledLessons.Where(l => l.CourseOfferingId == tacnOfferingId).ToList();
        var atpmRoster = rosterStudents.Where(s => s.CourseOfferingId == atpmOfferingId).ToList();
        var tacnRoster = rosterStudents.Where(s => s.CourseOfferingId == tacnOfferingId).ToList();

        if (atpmSlots.Count < 3 || atpmRoster.Count == 0 || tacnSlots.Count < 1 || tacnRoster.Count == 0)
        {
            return;
        }

        // 1. HP-ATPM-261-B1 Session 1 (07/12/2026): LecturerConfirmed + ClassManagerVerified (v1) with 1 Excused absence
        var slot1 = atpmSlots[0];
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
        var att1 = atpmRoster.Select((st, idx) =>
        {
            bool isExcused = idx == atpmRoster.Count - 1;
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
            learningAndDisciplineRemarks: "Quân số nghiêm túc, thảo luận sôi nổi về quy trình SSDLC.",
            generalNotes: null,
            attendanceRecords: att1,
            expectedActiveRosterCount: atpmRoster.Count,
            now: now,
            actor: "giangvien_01",
            explicitId: journal1Id);

        var (snap1Lec, ev1Lec) = journal1.ConfirmByLecturer(
            slot1.MainLecturerId,
            actual1.TaughtByLecturerId,
            null,
            "giangvien_01",
            $$$"""{"CourseOffering":"HP-ATPM-261-B1","Date":"{{{slot1.LessonDate:dd/MM/yyyy}}}","Version":1,"Stage":"LecturerConfirmed"}""",
            now);

        var (snap1Mgr, ev1Mgr) = journal1.VerifyByClassManager(
            null,
            "chunhiem_b1",
            "Đã đối chiếu quân số trung đội B1-D48 khớp giấy phép Quân y.",
            $$$"""{"CourseOffering":"HP-ATPM-261-B1","Date":"{{{slot1.LessonDate:dd/MM/yyyy}}}","Version":1,"Stage":"ClassManagerVerified"}""",
            now);

        academicDb.ActualLessons.Add(actual1);
        academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(actual1.Id, slot1.MainLecturerId, LecturerAssignmentRole.Main));
        academicDb.ElectronicClassJournals.Add(journal1);
        academicDb.AttendanceRecords.AddRange(att1);
        academicDb.ClassJournalVersionSnapshots.AddRange(snap1Lec, snap1Mgr);
        academicDb.ClassJournalConfirmationEvents.AddRange(ev1Lec, ev1Mgr);

        // 2. HP-ATPM-261-B1 Session 2 (Make-up 18/12/2026): LecturerConfirmed (awaiting ClassManagerVerified) with 1 partial Unexcused absence
        var slot2 = atpmSlots[1];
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
        var att2 = atpmRoster.Select((st, idx) =>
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
            learningAndDisciplineRemarks: "Đã hoàn thành bài tập mô hình hóa STRIDE bù cho buổi huấn luyện điều lệnh.",
            generalNotes: null,
            attendanceRecords: att2,
            expectedActiveRosterCount: atpmRoster.Count,
            now: now,
            actor: "giangvien_01",
            explicitId: journal2Id);

        var (snap2Lec, ev2Lec) = journal2.ConfirmByLecturer(
            slot2.MainLecturerId,
            actual2.TaughtByLecturerId,
            null,
            "giangvien_01",
            $$$"""{"CourseOffering":"HP-ATPM-261-B1","Date":"{{{slot2.LessonDate:dd/MM/yyyy}}}","Version":1,"Stage":"LecturerConfirmed"}""",
            now);

        academicDb.ActualLessons.Add(actual2);
        academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(actual2.Id, slot2.MainLecturerId, LecturerAssignmentRole.Main));
        academicDb.ElectronicClassJournals.Add(journal2);
        academicDb.AttendanceRecords.AddRange(att2);
        academicDb.ClassJournalVersionSnapshots.Add(snap2Lec);
        academicDb.ClassJournalConfirmationEvents.Add(ev2Lec);

        // 3. HP-ATPM-261-B1 Session 3 (21/12/2026): Draft with room discrepancy (taught at P.205 instead of P.201) to showcase FR-LOG-008 & FR-LOG-009 alerts
        var slot3 = atpmSlots[2];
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
        var att3 = atpmRoster.Select(st => AttendanceRecord.Create(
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
            expectedActiveRosterCount: atpmRoster.Count,
            now: now,
            actor: "giangvien_01",
            explicitId: journal3Id);

        academicDb.ActualLessons.Add(actual3);
        academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(actual3.Id, slot3.MainLecturerId, LecturerAssignmentRole.Main));
        academicDb.ElectronicClassJournals.Add(journal3);
        academicDb.AttendanceRecords.AddRange(att3);

        // 4. HP-TACN-261-N1 (CUSTOM Class ANH-N1-D48, 16/12/2026): LecturerConfirmed (v1)
        var tacnSlot1 = tacnSlots[0];
        var tacnActual1 = ActualLesson.Create(
            tacnSlot1.CourseOfferingId,
            tacnSlot1.ClassId,
            tacnSlot1,
            ActualLessonOriginType.ScheduledSlot,
            tacnSlot1.LessonDate,
            tacnSlot1.StartPeriod,
            tacnSlot1.EndPeriod,
            tacnSlot1.MainLecturerId,
            isSubstituteTeaching: false,
            replacedLecturerId: null,
            substituteOrAdHocReason: null,
            actualRoomOrLocationName: tacnSlot1.RoomOrLocationName,
            periodVarianceExplanation: null,
            variancePolicy: ClassJournalPeriodVariancePolicy.Default,
            now: now,
            actor: "khoa_cntt");

        var tacnJournal1Id = Guid.NewGuid();
        var tacnAtt1 = tacnRoster.Select(st => AttendanceRecord.Create(
            tacnJournal1Id,
            tacnActual1.Id,
            tacnSlot1.CourseOfferingId,
            st.StudentId,
            st.RosterOrderNumber,
            st.SnapshotStudentCode,
            st.SnapshotStudentFullName,
            st.SnapshotClassCode,
            tacnActual1.ActualPeriodCount,
            LessonAttendanceStatus.Present,
            attendedPeriods: tacnActual1.ActualPeriodCount,
            excusedAbsentPeriods: 0,
            unexcusedAbsentPeriods: 0,
            absenceReasonOrNote: null,
            now: now,
            actor: "khoa_cntt")).ToList();

        var tacnJournal1 = ElectronicClassJournal.CreateDraft(
            tacnActual1.Id,
            tacnSlot1.CourseOfferingId,
            tacnSlot1.ClassId,
            lessonContent: tacnSlot1.PlannedContent,
            contentCompletionStatus: LessonContentCompletionStatus.Completed,
            contentAdjustmentOrIncompleteReason: null,
            learningAndDisciplineRemarks: "Lớp ghép ngoại ngữ học tập tích cực.",
            generalNotes: null,
            attendanceRecords: tacnAtt1,
            expectedActiveRosterCount: tacnRoster.Count,
            now: now,
            actor: "khoa_cntt",
            explicitId: tacnJournal1Id);

        var (tacnSnap1, tacnEv1) = tacnJournal1.ConfirmByLecturer(
            tacnSlot1.MainLecturerId,
            tacnActual1.TaughtByLecturerId,
            null,
            "khoa_cntt",
            $$$"""{"CourseOffering":"HP-TACN-261-N1","Date":"{{{tacnSlot1.LessonDate:dd/MM/yyyy}}}","Version":1,"Stage":"LecturerConfirmed"}""",
            now);

        academicDb.ActualLessons.Add(tacnActual1);
        academicDb.ActualLessonLecturers.Add(ActualLessonLecturer.Create(tacnActual1.Id, tacnSlot1.MainLecturerId, LecturerAssignmentRole.Main));
        academicDb.ElectronicClassJournals.Add(tacnJournal1);
        academicDb.AttendanceRecords.AddRange(tacnAtt1);
        academicDb.ClassJournalVersionSnapshots.Add(tacnSnap1);
        academicDb.ClassJournalConfirmationEvents.Add(tacnEv1);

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

        var homeroomB1 = await (
            from h in personnelDb.HomeroomAssignments.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on h.StaffId equals s.Id
            where h.ClassId == IdentityCatalogAndDemoSeeder.DemoPlatoonB1D48Id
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

        var homeroomB2Staff = await (
            from h in personnelDb.HomeroomAssignments.AsNoTracking()
            join s in personnelDb.Staff.AsNoTracking() on h.StaffId equals s.Id
            where h.ClassId == IdentityCatalogAndDemoSeeder.DemoPlatoonB2D48Id
                  && h.EndAt == null
            select new
            {
                StaffId = s.Id,
                s.UserId,
                s.FullName
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (homeroomB1 is null)
        {
            return;
        }

        var targetIds = new[] { IdentityCatalogAndDemoSeeder.DemoCourseOfferingId, DemoCourseOfferingDtsoB2Id };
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

        if (!offerings.TryGetValue(IdentityCatalogAndDemoSeeder.DemoCourseOfferingId, out var atpmMeta)
            || !offerings.TryGetValue(DemoCourseOfferingDtsoB2Id, out var dtsoMeta))
        {
            return;
        }

        var classesMap = await personnelDb.Classes
            .AsNoTracking()
            .Where(c => c.Id == atpmMeta.Offering.ClassId || c.Id == dtsoMeta.Offering.ClassId)
            .ToDictionaryAsync(c => c.Id, cancellationToken);

        var facultiesMap = await personnelDb.Faculties
            .AsNoTracking()
            .Where(f => f.Id == atpmMeta.Subject.FacultyId || f.Id == dtsoMeta.Subject.FacultyId)
            .ToDictionaryAsync(f => f.Id, cancellationToken);

        var policy = ExamEligibilityPolicyOptions.Default;

        // 1. Approved v1 + Frozen ApprovalSnapshot for HP-ATPM-261-B1 (evaluated as of 20/12/2026 after Sessions 1 & 2 confirmed)
        var atpmEvalTime = new DateTimeOffset(2026, 12, 20, 16, 0, 0, TimeSpan.FromHours(7));
        var atpmEvalDate = DateOnly.FromDateTime(atpmEvalTime.DateTime);
        var atpmRoster = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => s.CourseOfferingId == atpmMeta.Offering.Id && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        if (atpmRoster.Count > 0
            && classesMap.TryGetValue(atpmMeta.Offering.ClassId, out var b1Class)
            && facultiesMap.TryGetValue(atpmMeta.Subject.FacultyId, out var cnttFaculty))
        {
            var atpmStudentIds = atpmRoster.Select(r => r.StudentId).ToList();
            var atpmStatuses = await personnelDb.Students
                .AsNoTracking()
                .Where(st => atpmStudentIds.Contains(st.Id))
                .ToDictionaryAsync(st => st.Id, st => st.Status, cancellationToken);

            var atpmSchedule = await academicDb.TeachingSchedules
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.CourseOfferingId == atpmMeta.Offering.Id, cancellationToken);
            var atpmLessons = await academicDb.ScheduledLessons
                .AsNoTracking()
                .Where(l => l.CourseOfferingId == atpmMeta.Offering.Id)
                .ToListAsync(cancellationToken);

            int atpmPlannedPeriods = AttendanceEligibilityEvaluator.ResolvePlannedPeriodsFromSchedule(atpmSchedule, atpmLessons);

            var atpmSessions = await (
                from j in academicDb.ElectronicClassJournals.AsNoTracking()
                join a in academicDb.ActualLessons.AsNoTracking() on j.ActualLessonId equals a.Id
                where j.CourseOfferingId == atpmMeta.Offering.Id && a.ActualDate <= atpmEvalDate
                select new
                {
                    JournalId = j.Id,
                    a.ActualPeriodCount,
                    IsConfirmed = j.Status == ClassJournalStatus.LecturerConfirmed || j.Status == ClassJournalStatus.ClassManagerVerified
                })
                .ToListAsync(cancellationToken);

            var atpmJournalIds = atpmSessions.Select(x => x.JournalId).ToList();
            var atpmAttRecords = await academicDb.AttendanceRecords
                .AsNoTracking()
                .Where(r => atpmJournalIds.Contains(r.ElectronicClassJournalId))
                .ToListAsync(cancellationToken);
            var attByStudent = atpmAttRecords.ToLookup(r => r.StudentId);
            var sessionsById = atpmSessions.ToDictionary(x => x.JournalId);

            var record1 = ExamEligibilityApprovalRecord.CreateInitialDraft(
                atpmMeta.Offering.Code,
                atpmMeta.Offering.Id,
                atpmMeta.Year.Id,
                atpmMeta.Semester.Id,
                atpmMeta.Subject.Id,
                atpmMeta.Subject.FacultyId,
                atpmMeta.Offering.ClassId,
                policy,
                homeroomB1.UserId,
                homeroomB1.FullName,
                "chunhiem_b1",
                atpmEvalTime);

            decimal[] demoBp = [8.5m, 7.0m, 6.5m, 4.5m];
            var assessments1 = new List<ExamEligibilityAssessment>(atpmRoster.Count);

            for (int idx = 0; idx < atpmRoster.Count; idx++)
            {
                var st = atpmRoster[idx];
                var entries = attByStudent[st.StudentId]
                    .Where(r => sessionsById.ContainsKey(r.ElectronicClassJournalId))
                    .Select(r =>
                    {
                        var sess = sessionsById[r.ElectronicClassJournalId];
                        return new TeachingSessionStudentAttendanceEntry(
                            SessionId: r.ElectronicClassJournalId,
                            CourseOfferingId: atpmMeta.Offering.Id,
                            StudentId: st.StudentId,
                            SessionActualPeriods: sess.ActualPeriodCount,
                            AttendedPeriods: r.AttendedPeriods,
                            ExcusedAbsentPeriods: r.ExcusedAbsentPeriods,
                            UnexcusedAbsentPeriods: r.UnexcusedAbsentPeriods,
                            IsSessionConfirmed: sess.IsConfirmed);
                    })
                    .ToList();

                var attSnap = AttendanceEligibilityEvaluator.EvaluateFromSessions(
                    atpmMeta.Offering.Id,
                    st.StudentId,
                    atpmPlannedPeriods,
                    entries,
                    atpmEvalTime,
                    policy.EffectiveAttendancePolicy);

                var bpScore = demoBp[idx % demoBp.Length];
                var evalInput = new StudentEligibilityEvaluationInput(
                    CourseOfferingId: atpmMeta.Offering.Id,
                    StudentId: st.StudentId,
                    RosterOrderNumber: st.RosterOrderNumber,
                    SnapshotStudentCode: st.SnapshotStudentCode,
                    SnapshotStudentFullName: st.SnapshotStudentFullName,
                    SnapshotClassId: st.SnapshotClassId,
                    SnapshotClassCode: st.SnapshotClassCode,
                    CurrentStudentStatus: atpmStatuses.GetValueOrDefault(st.StudentId, StudentStatus.Studying),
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
                        ? "Đã đối chiếu bảng điểm bộ phận của Khoa CNTT: học viên chưa đạt điểm BP tối thiểu 5,0."
                        : null));
            }

            record1.ApplyEvaluationSummary(assessments1, policy, atpmEvalTime, "chunhiem_b1");
            var hist1Created = ExamEligibilityWorkflowHistory.Record(
                record1.Id,
                record1.CourseOfferingId,
                record1.VersionNumber,
                EligibilityWorkflowActionType.Created,
                null,
                EligibilityApprovalStatus.Draft,
                homeroomB1.UserId,
                "chunhiem_b1",
                homeroomB1.FullName,
                "Chủ nhiệm lớp tổng hợp biên bản xét tư cách dự thi đợt 1 từ dữ liệu chuyên cần và điểm bộ phận.",
                atpmEvalTime);

            academicDb.ExamEligibilityApprovalRecords.Add(record1);
            academicDb.ExamEligibilityAssessments.AddRange(assessments1);
            academicDb.ExamEligibilityWorkflowHistories.Add(hist1Created);

            if (record1.NeedsDataCount == 0)
            {
                var hist1Approved = record1.ApproveByHomeroom(
                    homeroomB1.UserId,
                    homeroomB1.StaffId,
                    "chunhiem_b1",
                    homeroomB1.FullName,
                    homeroomB1.AssignmentId,
                    "Đã đối chiếu quân số, phép Quân y và điểm bộ phận Trung đội B1-D48. Nhất trí phê duyệt chốt danh sách dự thi chuyển Phòng QLĐT xếp lịch thi.",
                    atpmEvalTime.AddMinutes(15));

                var adminCtx1 = new ApprovalSnapshotAdministrativeContext(
                    InstitutionName: "HỌC VIỆN KỸ THUẬT VÀ CÔNG NGHỆ AN NINH",
                    AcademicYearCode: atpmMeta.Year.Code,
                    AcademicYearName: atpmMeta.Year.Name,
                    SemesterCode: atpmMeta.Semester.Code,
                    SemesterName: atpmMeta.Semester.Name,
                    FacultyCode: cnttFaculty.Code,
                    FacultyName: cnttFaculty.Name,
                    SubjectCode: atpmMeta.Subject.Code,
                    SubjectName: atpmMeta.Subject.Name,
                    CourseOfferingCode: atpmMeta.Offering.Code,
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
                    ApprovedBy = homeroomB1.FullName,
                    HomeroomAssignmentId = homeroomB1.AssignmentId,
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

        // 2. Draft v1 for HP-DTSO-261-B2 showcasing NeedsData (awaiting confirmed BP & class journals)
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

            var b2PreparerUserId = homeroomB2Staff?.UserId ?? homeroomB1.UserId;
            var b2PreparerName = homeroomB2Staff?.FullName ?? "Chủ nhiệm Trung đội B2-D48";

            var record2 = ExamEligibilityApprovalRecord.CreateInitialDraft(
                dtsoMeta.Offering.Code,
                dtsoMeta.Offering.Id,
                dtsoMeta.Year.Id,
                dtsoMeta.Semester.Id,
                dtsoMeta.Subject.Id,
                dtsoMeta.Subject.FacultyId,
                dtsoMeta.Offering.ClassId,
                policy,
                b2PreparerUserId,
                b2PreparerName,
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
                b2PreparerUserId,
                "chunhiem_b2",
                b2PreparerName,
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
