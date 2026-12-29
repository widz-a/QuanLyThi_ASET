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
/// Seeds real Faculty-confirmed component grades for HP-ATPM-261-B1 (producing BP = [8.5, 7.0, 6.5, 4.5] so Slice 3D &amp; Student self-view work live)
/// and a SubmittedToFaculty sheet for CUSTOM class HP-TACN-261-N1. Never runs in Production.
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

        var khoaCnttStaff = await personnelDb.Staff
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.StaffCode == "CB-KHOA-01" && s.UserId != null, cancellationToken);

        if (gv01Staff?.UserId is null || khoaCnttStaff?.UserId is null)
        {
            return;
        }

        var targetIds = new[] { IdentityCatalogAndDemoSeeder.DemoCourseOfferingId, AcademicDemoSeeder.DemoCourseOfferingEng1Id };
        var offerings = await (
            from co in academicDb.CourseOfferings.AsNoTracking()
            join sub in academicDb.Subjects.AsNoTracking() on co.SubjectId equals sub.Id
            join sem in academicDb.Semesters.AsNoTracking() on co.SemesterId equals sem.Id
            where targetIds.Contains(co.Id)
            select new { Offering = co, Subject = sub, Semester = sem })
            .ToDictionaryAsync(x => x.Offering.Id, cancellationToken);

        // 1. Seed FacultyConfirmed sheet for HP-ATPM-261-B1 (HasPractice = true, BP = [8.5, 7.0, 6.5, 4.5])
        if (offerings.TryGetValue(IdentityCatalogAndDemoSeeder.DemoCourseOfferingId, out var atpm))
        {
            var roster = await academicDb.CourseOfferingStudents
                .AsNoTracking()
                .Where(r => r.CourseOfferingId == atpm.Offering.Id && r.EnrollmentStatus == RosterEnrollmentStatus.Active)
                .OrderBy(r => r.RosterOrderNumber)
                .ToListAsync(cancellationToken);

            if (roster.Count > 0)
            {
                var evalTime = new DateTimeOffset(2026, 12, 19, 15, 0, 0, TimeSpan.FromHours(7));
                var sheet = GradeSheet.Create(
                    atpm.Offering.Code,
                    atpm.Offering.Id,
                    atpm.Semester.AcademicYearId,
                    atpm.Semester.Id,
                    atpm.Subject.Id,
                    atpm.Subject.FacultyId,
                    atpm.Offering.ClassId,
                    atpm.Offering.HasPractice,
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
                        atpm.Offering.Id,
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
                    "Đã hoàn thành chấm điểm KTTX, Thực hành và Giữa học phần Trung đội B1-D48, kính trình Khoa CNTT xác nhận.",
                    evalTime.AddMinutes(20));

                sheet.ConfirmByFaculty(
                    entries,
                    activeCorrectionRequest: null,
                    khoaCnttStaff.UserId.Value,
                    "khoa_cntt",
                    khoaCnttStaff.FullName,
                    "Khoa CNTT đã kiểm tra và xác nhận chính thức bảng điểm thành phần học phần An toàn phần mềm.",
                    evalTime.AddMinutes(45));

                gradeDb.GradeSheets.Add(sheet);
                gradeDb.GradeEntries.AddRange(entries);
                gradeDb.GradeChangeHistories.AddRange(histories);
            }
        }

        // 2. Seed SubmittedToFaculty sheet for CUSTOM class HP-TACN-261-N1 (HasPractice = false)
        if (offerings.TryGetValue(AcademicDemoSeeder.DemoCourseOfferingEng1Id, out var tacn))
        {
            var roster = await academicDb.CourseOfferingStudents
                .AsNoTracking()
                .Where(r => r.CourseOfferingId == tacn.Offering.Id && r.EnrollmentStatus == RosterEnrollmentStatus.Active)
                .OrderBy(r => r.RosterOrderNumber)
                .ToListAsync(cancellationToken);

            if (roster.Count > 0)
            {
                var sheet = GradeSheet.Create(
                    tacn.Offering.Code,
                    tacn.Offering.Id,
                    tacn.Semester.AcademicYearId,
                    tacn.Semester.Id,
                    tacn.Subject.Id,
                    tacn.Subject.FacultyId,
                    tacn.Offering.ClassId,
                    tacn.Offering.HasPractice,
                    now.AddHours(-2),
                    "khoa_cntt");

                var entries = new List<GradeEntry>(roster.Count);
                var histories = new List<GradeChangeHistory>();

                for (int i = 0; i < roster.Count; i++)
                {
                    var r = roster[i];
                    var entry = GradeEntry.CreateForRosterStudent(
                        sheet.Id,
                        tacn.Offering.Id,
                        r.StudentId,
                        r.RosterOrderNumber,
                        r.SnapshotStudentCode,
                        r.SnapshotStudentFullName,
                        r.SnapshotClassId,
                        r.SnapshotClassCode,
                        true,
                        now.AddHours(-2),
                        "khoa_cntt");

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
                        khoaCnttStaff.UserId.Value,
                        "khoa_cntt",
                        khoaCnttStaff.FullName,
                        "Nhập điểm KTTX và GHP lớp ghép ngoại ngữ Nhóm 1",
                        now.AddHours(-1));

                    entries.Add(entry);
                    histories.AddRange(diffs);
                }

                sheet.SubmitToFaculty(
                    entries,
                    activeCorrectionRequest: null,
                    khoaCnttStaff.UserId.Value,
                    "khoa_cntt",
                    khoaCnttStaff.FullName,
                    "Kính chuyển Khoa Lý luận chính trị & Khoa học cơ bản kiểm tra xác nhận điểm thành phần lớp ghép ANH-N1-D48.",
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
