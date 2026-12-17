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
}
