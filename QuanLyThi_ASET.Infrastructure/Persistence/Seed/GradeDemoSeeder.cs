using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Grade;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Grade;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Seed;

/// <summary>
/// Development-ONLY seeder for Slice 4 ([Grade] schema: Component Grade Sheets, GradeEntries, and GradeChangeHistories).
/// Seeds real Faculty-confirmed component grades for HP-CTDL-261-B8 (producing BP = [8.5, 7.0, 6.5, 4.5] so Slice 3D &amp; Student self-view work live)
/// and a SubmittedToFaculty sheet for CUSTOM group HP-NN1-261-N1. Never runs in Production.
/// </summary>
public static class GradeDemoSeeder
{
    public static async Task SeedDevelopmentComponentGradesAsync(
        GradeDbContext gradeDb,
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

        if (await gradeDb.GradeSheets.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var gv01Staff = await personnelDb.Staff
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.StaffCode == "GV-CNTT-01" && s.UserId != null, cancellationToken);

        var khoaK4Staff = await personnelDb.Staff
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.StaffCode == "CB-KHOA-K4-01" && s.UserId != null, cancellationToken);

        if (gv01Staff?.UserId is null || khoaK4Staff?.UserId is null)
        {
            return;
        }

        var targetIds = new[]
        {
            IdentityCatalogAndDemoSeeder.DemoCourseOfferingId,
            AcademicDemoSeeder.DemoCourseOfferingNgoaiNguN1Id,
            AcademicDemoSeeder.DemoCourseOfferingNgoaiNguN2Id
        };
        var offerings = await (
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            join sem in academicDb.Semesters.AsNoTracking() on co.SemesterId equals sem.Id
            where targetIds.Contains(co.Id)
            select new { Offering = co, Subject = sub, Semester = sem })
            .ToDictionaryAsync(x => x.Offering.Id, cancellationToken);

        var khoaK12Staff = await personnelDb.Staff
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.StaffCode == "CB-KHOA-01" && s.UserId != null, cancellationToken);
        if (khoaK12Staff?.UserId is null)
        {
            return;
        }

        // 1. Seed FacultyConfirmed sheet for HP-CTDL-261-B8 (HasPractice = true, BP = [8.5, 7.0, 6.5, 4.5])
        if (offerings.TryGetValue(IdentityCatalogAndDemoSeeder.DemoCourseOfferingId, out var ctdl))
        {
            var roster = await academicDb.CourseOfferingStudents
                .AsNoTracking()
                .Where(r => r.CourseOfferingId == ctdl.Offering.Id && r.EnrollmentStatus == RosterEnrollmentStatus.Active)
                .OrderBy(r => r.RosterOrderNumber)
                .ToListAsync(cancellationToken);

            if (roster.Count > 0)
            {
                var evalTime = new DateTimeOffset(2026, 12, 19, 15, 0, 0, TimeSpan.FromHours(7));
                var sheet = GradeSheet.Create(
                    ctdl.Offering.Code,
                    ctdl.Offering.Id,
                    ctdl.Semester.AcademicYearId,
                    ctdl.Semester.Id,
                    ctdl.Subject.Id,
                    ctdl.Subject.FacultyId,
                    ctdl.Offering.ClassId,
                    ctdl.Offering.HasPractice,
                    evalTime,
                    "giangvien_01");

                // 0.5-step tuples yielding exact rounded BP = [8.5, 7.0, 6.5, 4.5]
                (decimal Kttx, decimal Th, decimal Ghp, string? Note)[] sampleScores =
                [
                    (8.5m, 8.5m, 8.5m, null), // (8.5 + 8.5 + 17) / 4 = 8.5 -> 8.5
                    (7.0m, 7.0m, 7.0m, null), // (7 + 7 + 14) / 4 = 7.0 -> 7.0
                    (6.0m, 6.0m, 6.5m, null), // (6 + 6 + 13) / 4 = 6.25 -> 6.5
                    (4.5m, 4.5m, 4.5m, "Chưa hoàn thành bài thực hành kiểm thử bảo mật") // 4.5 -> < 5.0
                ];

                var entries = new List<GradeEntry>(roster.Count);
                var histories = new List<GradeChangeHistory>();

                for (int i = 0; i < roster.Count; i++)
                {
                    var r = roster[i];
                    var entry = GradeEntry.CreateForRosterStudent(
                        sheet.Id,
                        ctdl.Offering.Id,
                        r.StudentId,
                        r.RosterOrderNumber,
                        r.SnapshotStudentCode,
                        r.SnapshotStudentFullName,
                        r.SnapshotClassId,
                        r.SnapshotClassCode,
                        true,
                        evalTime,
                        "giangvien_01");

                    var sc = sampleScores[i % sampleScores.Length];
                    var diffs = entry.ApplyComponentScores(
                        sheet.ComponentStatus,
                        false,
                        sheet.HasPractice,
                        sc.Kttx,
                        sc.Th,
                        sc.Ghp,
                        sc.Note,
                        gv01Staff.UserId.Value,
                        "giangvien_01",
                        gv01Staff.FullName,
                        "Nhập điểm thành phần KTTX, TH, GHP đợt 1",
                        evalTime.AddMinutes(10));

                    entries.Add(entry);
                    histories.AddRange(diffs);
                }

                sheet.SubmitToFaculty(
                    entries,
                    activeCorrectionRequest: null,
                    gv01Staff.UserId.Value,
                    "giangvien_01",
                    gv01Staff.FullName,
                    "Đã hoàn thành chấm điểm KTTX, Thực hành và Giữa học phần Trung đội B8-D14, kính trình Khoa K12 xác nhận.",
                    evalTime.AddMinutes(20));

                sheet.ConfirmByFaculty(
                    entries,
                    activeCorrectionRequest: null,
                    khoaK12Staff.UserId.Value,
                    "khoa_cntt",
                    khoaK12Staff.FullName,
                    "Khoa K12 đã kiểm tra và xác nhận chính thức bảng điểm thành phần học phần Cấu trúc dữ liệu và giải thuật.",
                    evalTime.AddMinutes(45));

                gradeDb.GradeSheets.Add(sheet);
                gradeDb.GradeEntries.AddRange(entries);
                gradeDb.GradeChangeHistories.AddRange(histories);
            }
        }

        // 2. Seed SubmittedToFaculty sheets for both CUSTOM groups (HasPractice = false)
        foreach (var groupOfferingId in new[]
        {
            AcademicDemoSeeder.DemoCourseOfferingNgoaiNguN1Id,
            AcademicDemoSeeder.DemoCourseOfferingNgoaiNguN2Id
        })
        {
            if (!offerings.TryGetValue(groupOfferingId, out var ngoaiNgu))
            {
                continue;
            }

            var roster = await academicDb.CourseOfferingStudents
                .AsNoTracking()
                .Where(r => r.CourseOfferingId == ngoaiNgu.Offering.Id && r.EnrollmentStatus == RosterEnrollmentStatus.Active)
                .OrderBy(r => r.RosterOrderNumber)
                .ToListAsync(cancellationToken);

            if (roster.Count > 0)
            {
                var sheet = GradeSheet.Create(
                    ngoaiNgu.Offering.Code,
                    ngoaiNgu.Offering.Id,
                    ngoaiNgu.Semester.AcademicYearId,
                    ngoaiNgu.Semester.Id,
                    ngoaiNgu.Subject.Id,
                    ngoaiNgu.Subject.FacultyId,
                    ngoaiNgu.Offering.ClassId,
                    ngoaiNgu.Offering.HasPractice,
                    now.AddHours(-2),
                    "khoa_k4");

                var entries = new List<GradeEntry>(roster.Count);
                var histories = new List<GradeChangeHistory>();

                for (int i = 0; i < roster.Count; i++)
                {
                    var r = roster[i];
                    var entry = GradeEntry.CreateForRosterStudent(
                        sheet.Id,
                        ngoaiNgu.Offering.Id,
                        r.StudentId,
                        r.RosterOrderNumber,
                        r.SnapshotStudentCode,
                        r.SnapshotStudentFullName,
                        r.SnapshotClassId,
                        r.SnapshotClassCode,
                        true,
                        now.AddHours(-2),
                        "khoa_k4");

                    decimal kttx = i % 2 == 0 ? 8.0m : 7.5m;
                    decimal ghp = i % 2 == 0 ? 7.5m : 7.0m;
                    var diffs = entry.ApplyComponentScores(
                        sheet.ComponentStatus,
                        false,
                        sheet.HasPractice,
                        kttx,
                        practiceScore: null,
                        ghp,
                        entryNote: null,
                        khoaK4Staff.UserId.Value,
                        "khoa_k4",
                        khoaK4Staff.FullName,
                        $"Nhập điểm KTTX và GHP lớp ghép Ngoại ngữ 1 {ngoaiNgu.Offering.Code}",
                        now.AddHours(-1));

                    entries.Add(entry);
                    histories.AddRange(diffs);
                }

                sheet.SubmitToFaculty(
                    entries,
                    activeCorrectionRequest: null,
                    khoaK4Staff.UserId.Value,
                    "khoa_k4",
                    khoaK4Staff.FullName,
                    $"Kính chuyển Khoa K4 kiểm tra xác nhận điểm thành phần lớp ghép Ngoại ngữ 1 {ngoaiNgu.Offering.Code}.",
                    now.AddMinutes(-30));

                gradeDb.GradeSheets.Add(sheet);
                gradeDb.GradeEntries.AddRange(entries);
                gradeDb.GradeChangeHistories.AddRange(histories);
            }
        }

        await gradeDb.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded Development-only Slice 4 Component Grade Sheets ([Grade] schema) across PLATOON and CUSTOM Course Offerings.");
    }
}
