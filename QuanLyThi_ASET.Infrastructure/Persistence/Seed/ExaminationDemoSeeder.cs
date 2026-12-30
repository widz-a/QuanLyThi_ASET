using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Examination;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Examination;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Seed;

/// <summary>
/// Development-ONLY seeder for Slice 5 ([Examination] schema: ExamRooms, sample Published Exam for HP-CTDL-261-B8,
/// Session, Room allocation linked to IdentityCatalogAndDemoSeeder.DemoSessionRoomId, 3-digit SBDs, and 2 Invigilators).
/// Never runs in Production.
/// </summary>
public static class ExaminationDemoSeeder
{
    public static async Task SeedDevelopmentExaminationsAsync(
        ExaminationDbContext examinationDb,
        AcademicDbContext academicDb,
        PersonnelDbContext personnelDb,
        IEligibilityApprovedCandidateProvider approvedCandidateProvider,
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

        if (await examinationDb.ExamRooms.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        var seedTime = new DateTimeOffset(2026, 12, 29, 16, 0, 0, TimeSpan.FromHours(7));

        // 1. Seed fixed ExamRoom catalog (FR-EX-007)
        var room101 = ExamRoom.Create("P.101", "Phòng thi 101", "Nhà A1 – Tầng 1", 30, "Phòng thi tự luận tiêu chuẩn", seedTime, "qldt_demo");
        var room102 = ExamRoom.Create("P.102", "Phòng thi 102", "Nhà A1 – Tầng 1", 30, "Phòng thi tự luận tiêu chuẩn", seedTime, "qldt_demo");
        var room201 = ExamRoom.Create("P.201", "Phòng thi 201", "Nhà A1 – Tầng 2", 35, "Phòng thi lý thuyết / vấn đáp", seedTime, "qldt_demo");
        var roomLab301 = ExamRoom.Create("PM.301", "Phòng máy thực hành 301", "Nhà B2 – Tầng 3", 25, "Phòng máy thi thực hành an toàn thông tin", seedTime, "qldt_demo");

        examinationDb.ExamRooms.AddRange(room101, room102, room201, roomLab301);
        await examinationDb.SaveChangesAsync(cancellationToken);

        // 2. Seed sample Published EndOfCourse Exam for HP-CTDL-261-B8 (if Homeroom-approved snapshot exists)
        var offering = await academicDb.CourseOfferings
            .FirstOrDefaultAsync(o => o.Id == IdentityCatalogAndDemoSeeder.DemoCourseOfferingId, cancellationToken);

        if (offering is null)
        {
            return;
        }

        var approvedPkg = await approvedCandidateProvider.GetLatestApprovedCandidatesForCourseOfferingAsync(
            offering.Id,
            cancellationToken);

        if (approvedPkg is null || approvedPkg.EligibleCandidates.Count == 0)
        {
            return;
        }

        var semester = await academicDb.Semesters.AsNoTracking().FirstAsync(s => s.Id == offering.SemesterId, cancellationToken);
        var subject = await academicDb.Subjects.AsNoTracking().FirstAsync(s => s.Id == offering.SubjectId, cancellationToken);
        var schoolClass = await personnelDb.Classes.AsNoTracking().FirstAsync(c => c.Id == offering.ClassId, cancellationToken);

        var activeStaff = await personnelDb.Staff
            .AsNoTracking()
            .Where(s => s.IsActive)
            .OrderBy(s => s.StaffCode)
            .ToListAsync(cancellationToken);

        var invig1 = activeStaff.FirstOrDefault(s => s.StaffCode == "CB-CT-01") ?? activeStaff.FirstOrDefault();
        var invig2 = activeStaff.FirstOrDefault(s => s.Id != invig1?.Id && s.StaffCode == "CB-QLHV-02")
                     ?? activeStaff.FirstOrDefault(s => s.Id != invig1?.Id);

        if (invig1 is null || invig2 is null)
        {
            return;
        }

        var examStart = new DateOnly(2027, 1, 8);
        var examEnd = new DateOnly(2027, 1, 15);
        var exam = Exam.Create(
            code: "KT-HK1-2627",
            name: "Kỳ thi Kết thúc học phần Học kỳ 1 (2026 - 2027)",
            academicYearId: semester.AcademicYearId,
            semesterId: semester.Id,
            examType: ExamType.EndOfCourse,
            startDate: examStart,
            endDate: examEnd,
            description: "Kỳ thi kết thúc học phần đợt 1 dành cho các học phần đã hoàn thành giảng dạy và chốt biên bản tư cách dự thi.",
            now: seedTime,
            actor: "qldt_demo");

        var seeds = approvedPkg.EligibleCandidates
            .Select(c => new ExamCandidateSeedInput(
                c.StudentId,
                offering.ClassId,
                schoolClass.Code,
                c.StudentCode,
                c.StudentFullName,
                c.RosterOrderNumber,
                c.ComponentGradeBp,
                approvedPkg.ApprovalSnapshotId))
            .ToList();

        var orderedAssignments = ExamRoomAllocationCalculator.OrderAndAssignSbd(
            ExamType.EndOfCourse,
            offering.ClassId,
            seeds);

        var subjectExam = SubjectExam.Create(
            exam.Id,
            offering.Id,
            subject.Id,
            subject.FacultyId,
            offering.ClassId,
            ExamFormat.Written,
            durationMinutes: 90,
            sourceApprovalSnapshotId: approvedPkg.ApprovalSnapshotId,
            sourceApprovalVersionNumber: approvedPkg.VersionNumber,
            sourceApprovalDocumentCode: approvedPkg.DocumentCode,
            notes: "Đề đóng – Tự luận 90 phút",
            now: seedTime,
            actor: "qldt_demo");

        var session = ExamSession.Create(
            exam.Id,
            subjectExam.Id,
            offering.ClassId,
            examStart,
            examEnd,
            sessionDate: new DateOnly(2027, 1, 10),
            startTime: new TimeOnly(7, 30),
            endTime: new TimeOnly(9, 0),
            notes: "Ca sáng đợt 1",
            now: seedTime,
            actor: "qldt_demo");

        var sessionRoom = SessionRoom.Create(
            examId: exam.Id,
            subjectExamId: subjectExam.Id,
            examSessionId: session.Id,
            examRoomId: room101.Id,
            classId: offering.ClassId,
            roomOrderNumber: 1,
            snapshotRoomCode: room101.Code,
            snapshotRoomName: room101.Name,
            roomCapacitySnapshot: room101.Capacity,
            assignedCandidateCount: orderedAssignments.Count,
            now: seedTime,
            actor: "qldt_demo",
            explicitId: IdentityCatalogAndDemoSeeder.DemoSessionRoomId);

        var candidateEntities = orderedAssignments
            .Select(a =>
            {
                var c = ExamCandidate.CreateFromOrderedAssignment(
                    exam.Id,
                    subjectExam.Id,
                    a,
                    ExamCandidateSourceType.HomeroomApprovalSnapshot,
                    seedTime,
                    "qldt_demo");
                c.AssignToSessionAndRoom(session.Id, sessionRoom.Id, sessionRoom.ClassId, seedTime, "qldt_demo");
                return c;
            })
            .ToList();

        subjectExam.RecalculateCandidateCounts(candidateEntities, seedTime, "qldt_demo");

        var ia1 = InvigilatorAssignment.Assign(
            exam.Id, session.Id, sessionRoom.Id, invig1.Id, 1, invig1.StaffCode, invig1.FullName, seedTime, "qldt_demo");
        var ia2 = InvigilatorAssignment.Assign(
            exam.Id, session.Id, sessionRoom.Id, invig2.Id, 2, invig2.StaffCode, invig2.FullName, seedTime, "qldt_demo");

        exam.Publish(Guid.Empty, "Phòng Quản lý Đào tạo", seedTime.AddMinutes(15), "qldt_demo");

        // DEC-ADR-023 #3: Transition offering to Examination status when EndOfCourse exam is published
        if (offering.Status is CourseOfferingStatus.Open or CourseOfferingStatus.Teaching)
        {
            int mainLecCount = await academicDb.CourseOfferingLecturers
                .CountAsync(l => l.CourseOfferingId == offering.Id && l.IsActive && l.Role == LecturerAssignmentRole.Main, cancellationToken);
            if (mainLecCount == 1)
            {
                offering.TransitionTo(CourseOfferingStatus.Examination, mainLecCount, seedTime.AddMinutes(15), "qldt_demo");
                await academicDb.SaveChangesAsync(cancellationToken);
            }
        }

        examinationDb.Exams.Add(exam);
        examinationDb.SubjectExams.Add(subjectExam);
        examinationDb.ExamSessions.Add(session);
        examinationDb.SessionRooms.Add(sessionRoom);
        examinationDb.ExamCandidates.AddRange(candidateEntities);
        examinationDb.InvigilatorAssignments.AddRange(ia1, ia2);
        examinationDb.ExamScheduleChangeHistories.Add(ExamScheduleChangeHistory.Record(
            exam.Id,
            subjectExam.Id,
            session.Id,
            sessionRoom.Id,
            null,
            ExamScheduleChangeType.ExamPublished,
            null,
            null,
            "Khởi tạo và công bố lịch thi mẫu Học kỳ 1 (2026-2027)",
            null,
            "qldt_demo",
            "Phòng Quản lý Đào tạo",
            seedTime.AddMinutes(15)));

        await examinationDb.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded Development Slice 5 Examination catalog and published exam '{ExamCode}'.", exam.Code);
    }
}
