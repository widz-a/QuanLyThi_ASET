using FluentAssertions;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Grade;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class ComponentGradeDomainRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 14, 0, 0, TimeSpan.FromHours(7));

    private static (GradeSheet Sheet, GradeEntry Entry1, GradeEntry Entry2) CreateSamplePracticeSheetWithTwoStudents()
    {
        var offeringId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var sheet = GradeSheet.Create(
            courseOfferingCode: "HP-ATPM-B1",
            courseOfferingId: offeringId,
            academicYearId: Guid.NewGuid(),
            semesterId: Guid.NewGuid(),
            subjectId: Guid.NewGuid(),
            facultyId: Guid.NewGuid(),
            classId: classId,
            hasPractice: true,
            now: Now,
            actorUserName: "gv_01");

        var entry1 = GradeEntry.CreateForRosterStudent(
            gradeSheetId: sheet.Id,
            courseOfferingId: offeringId,
            studentId: Guid.NewGuid(),
            rosterOrderNumber: 1,
            snapshotStudentCode: "HV480001",
            snapshotStudentFullName: "Bùi Quốc An",
            snapshotClassId: classId,
            snapshotClassCode: "B1-D48",
            isActiveInRoster: true,
            now: Now,
            actorUserName: "gv_01");

        var entry2 = GradeEntry.CreateForRosterStudent(
            gradeSheetId: sheet.Id,
            courseOfferingId: offeringId,
            studentId: Guid.NewGuid(),
            rosterOrderNumber: 2,
            snapshotStudentCode: "HV480002",
            snapshotStudentFullName: "Phạm Tuấn Hùng",
            snapshotClassId: classId,
            snapshotClassCode: "B1-D48",
            isActiveInRoster: true,
            now: Now,
            actorUserName: "gv_01");

        return (sheet, entry1, entry2);
    }

    [Fact]
    public void ApplyComponentScores_Should_Reject_NonHalfStep_Compute_RoundedBp_And_Emit_Immutable_ChangeHistories()
    {
        var (sheet, entry1, _) = CreateSamplePracticeSheetWithTwoStudents();
        var lecturerUserId = Guid.NewGuid();

        // 1. Reject 7.3 (non-0.5 increment per DEC-ADR-019 #2 - 1B)
        var invalidAct = () => entry1.ApplyComponentScores(
            sheet.ComponentStatus,
            sheet.IsFinalSheetLockedAndPublished,
            hasPractice: true,
            regularScore: 7.3m,
            practiceScore: 8.0m,
            midtermScore: 8.0m,
            entryNote: null,
            actorUserId: lecturerUserId,
            actorUserName: "gv_01",
            actorFullName: "Thiếu tá Đặng Quốc Bảo",
            changeReason: "Nhập điểm",
            now: Now);

        invalidAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "GRADE_NOT_HALF_STEP");

        // 2. Partial entry (missing GHP) keeps RoundedBp null (never defaults to 0!)
        var partialHistories = entry1.ApplyComponentScores(
            sheet.ComponentStatus,
            sheet.IsFinalSheetLockedAndPublished,
            hasPractice: true,
            regularScore: 8.0m,
            practiceScore: 8.5m,
            midtermScore: null,
            entryNote: "Chờ chấm GHP",
            actorUserId: lecturerUserId,
            actorUserName: "gv_01",
            actorFullName: "Thiếu tá Đặng Quốc Bảo",
            changeReason: "Nhập đợt 1",
            now: Now);

        entry1.RoundedBp.Should().BeNull();
        entry1.IsBpEligible.Should().BeNull();
        partialHistories.Should().HaveCount(2);

        // 3. Full entry computes BP = (8.0 + 8.5 + 2*9.0) / 4 = 34.5 / 4 = 8.625 -> 8.5
        var fullHistories = entry1.ApplyComponentScores(
            sheet.ComponentStatus,
            sheet.IsFinalSheetLockedAndPublished,
            hasPractice: true,
            regularScore: 8.0m,
            practiceScore: 8.5m,
            midtermScore: 9.0m,
            entryNote: null,
            actorUserId: lecturerUserId,
            actorUserName: "gv_01",
            actorFullName: "Thiếu tá Đặng Quốc Bảo",
            changeReason: "Hoàn tất GHP",
            now: Now.AddMinutes(5));

        entry1.RoundedBp.Should().Be(8.5m);
        entry1.IsBpEligible.Should().BeTrue();
        fullHistories.Should().HaveCount(2); // MidtermGhp (null -> 9.0) + ComponentAverageBp (null -> 8.5)
    }

    [Fact]
    public void SubmitToFaculty_Should_Block_When_Any_Active_Student_Lacks_Required_Component_Scores()
    {
        var (sheet, entry1, entry2) = CreateSamplePracticeSheetWithTwoStudents();
        var gvId = Guid.NewGuid();

        entry1.ApplyComponentScores(sheet.ComponentStatus, false, true, 7.0m, 7.5m, 8.0m, null, gvId, "gv_01", "GV 01", null, Now);
        // entry2 still missing scores!

        var act = () => sheet.SubmitToFaculty([entry1, entry2], null, gvId, "gv_01", "GV 01", null, Now);

        act.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "GRADE_SHEET_INCOMPLETE_SCORES");
    }

    [Fact]
    public void SelectiveReopening_Should_Unlock_Only_Requested_Student_Rows_And_Protect_Other_Confirmed_Rows()
    {
        // Proof of DEC-ADR-020 #1 (Selective Row-Level Reopening on Post-Confirmation Grade Correction)
        var (sheet, entry1, entry2) = CreateSamplePracticeSheetWithTwoStudents();
        var gvUserId = Guid.NewGuid();
        var gvLecturerId = Guid.NewGuid();
        var facultyUserId = Guid.NewGuid();
        var qldtUserId = Guid.NewGuid();

        entry1.ApplyComponentScores(sheet.ComponentStatus, false, true, 8.0m, 8.5m, 9.0m, null, gvUserId, "gv_01", "GV 01", null, Now);
        entry2.ApplyComponentScores(sheet.ComponentStatus, false, true, 4.0m, 4.5m, 4.5m, null, gvUserId, "gv_01", "GV 01", null, Now);

        sheet.SubmitToFaculty([entry1, entry2], null, gvUserId, "gv_01", "GV 01", "Gửi Khoa", Now.AddMinutes(5));
        sheet.ConfirmByFaculty([entry1, entry2], null, facultyUserId, "tk_cntt", "Trưởng khoa CNTT", "Khoa xác nhận", Now.AddMinutes(10));

        sheet.ComponentStatus.Should().Be(ComponentGradeSheetStatus.FacultyConfirmed);
        sheet.ConfirmationVersion.Should().Be(1);
        entry1.IsFacultyConfirmed.Should().BeTrue();
        entry2.IsFacultyConfirmed.Should().BeTrue();

        // Direct edit while FacultyConfirmed must be rejected
        var lockedEditAct = () => entry2.ApplyComponentScores(sheet.ComponentStatus, false, true, 6.0m, 6.0m, 6.0m, null, gvUserId, "gv_01", "GV 01", "Sửa chui", Now.AddMinutes(12));
        lockedEditAct.Should().Throw<DomainException>().Where(e => e.ErrorCode == "GRADE_SHEET_LOCKED_FOR_EDIT");

        // Soft-delete once confirmed must be rejected (SRS Section 4 #10)
        var deleteAct = () => sheet.SoftDelete(Now.AddMinutes(13), "gv_01");
        deleteAct.Should().Throw<DomainException>().Where(e => e.ErrorCode == "GRADE_SHEET_CONFIRMED_CANNOT_DELETE");

        // 1. Lecturer creates correction request ONLY for entry2
        var (corrReq, corrItems) = GradeCorrectionRequest.Create(
            confirmedSheet: sheet,
            courseOfferingCode: "HP-ATPM-B1",
            sequenceNumber: 1,
            requestedByUserId: gvUserId,
            requestedByLecturerId: gvLecturerId,
            actorUserName: "gv_01",
            requestedByFullName: "GV 01",
            requestReason: "Cập nhật điểm chấm phúc tra bài GHP của HV480002",
            requestedItems: [(entry2, 5.5m, 5.5m, 6.0m, "Chấm lại bài GHP")],
            now: Now.AddMinutes(15));

        corrItems.Should().ContainSingle();

        // QLĐT trying to process BEFORE Faculty review must fail
        var prematureQldtAct = () => corrReq.ProcessByQldt(true, qldtUserId, "cb_qldt", "Cán bộ QLĐT", "Mở sớm", Now.AddMinutes(16));
        prematureQldtAct.Should().Throw<DomainException>().Where(e => e.ErrorCode == "CORRECTION_INVALID_QLDT_STATE");

        // 2. Faculty approves -> QLĐT approves selective reopen
        corrReq.ReviewByFaculty(true, facultyUserId, "tk_cntt", "Trưởng khoa CNTT", "Đồng ý chuyển QLĐT", Now.AddMinutes(20));
        corrReq.ProcessByQldt(true, qldtUserId, "cb_qldt", "Cán bộ QLĐT", "Đồng ý mở khóa riêng HV480002", Now.AddMinutes(25));
        sheet.ReopenSelectedEntriesForCorrection([entry2], corrReq.Id, "cb_qldt", Now.AddMinutes(25));

        sheet.ComponentStatus.Should().Be(ComponentGradeSheetStatus.PartiallyReopenedForCorrection);

        // entry1 remains Faculty-confirmed and locked!
        entry1.IsFacultyConfirmed.Should().BeTrue();
        entry1.IsUnlockedForCorrection.Should().BeFalse();
        entry1.CanLecturerEditRow(sheet.ComponentStatus, false).Should().BeFalse();

        // entry2 is unlocked for correction
        entry2.IsFacultyConfirmed.Should().BeFalse();
        entry2.IsUnlockedForCorrection.Should().BeTrue();
        entry2.CanLecturerEditRow(sheet.ComponentStatus, false).Should().BeTrue();

        // Attempting to touch entry1 during PartiallyReopenedForCorrection throws GRADE_ENTRY_LOCKED_NOT_IN_CORRECTION_REQUEST!
        var editOtherStudentAct = () => entry1.ApplyComponentScores(
            sheet.ComponentStatus, false, true, 9.5m, 9.5m, 9.5m, null, gvUserId, "gv_01", "GV 01", "Sửa sang HV1", Now.AddMinutes(30));

        editOtherStudentAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "GRADE_ENTRY_LOCKED_NOT_IN_CORRECTION_REQUEST");

        // Editing entry2 succeeds and links history to corrReq.Id
        var corrHistories = entry2.ApplyComponentScores(
            sheet.ComponentStatus, false, true, 5.5m, 5.5m, 6.0m, "Đã sửa theo phiếu", gvUserId, "gv_01", "GV 01", "Sửa điểm theo phiếu YCSD", Now.AddMinutes(31));

        entry2.RoundedBp.Should().Be(6.0m); // (5.5 + 5.5 + 12.0)/4 = 23.0/4 = 5.75 -> 6.0
        entry2.IsBpEligible.Should().BeTrue();
        corrHistories.Should().NotBeEmpty().And.OnlyContain(h => h.GradeCorrectionRequestId == corrReq.Id);

        // 3. Resubmit & Faculty re-confirm completes the cycle (ConfirmationVersion = 2)
        sheet.SubmitToFaculty([entry1, entry2], corrReq, gvUserId, "gv_01", "GV 01", "Đã sửa xong HV480002", Now.AddMinutes(35));
        corrReq.Status.Should().Be(GradeCorrectionRequestStatus.ResubmittedToFaculty);

        sheet.ConfirmByFaculty([entry1, entry2], corrReq, facultyUserId, "tk_cntt", "Trưởng khoa CNTT", "Xác nhận lần 2", Now.AddMinutes(40));
        sheet.ComponentStatus.Should().Be(ComponentGradeSheetStatus.FacultyConfirmed);
        sheet.ConfirmationVersion.Should().Be(2);
        sheet.ActiveCorrectionRequestId.Should().BeNull();
        corrReq.Status.Should().Be(GradeCorrectionRequestStatus.Completed);
        entry1.IsFacultyConfirmed.Should().BeTrue();
        entry2.IsFacultyConfirmed.Should().BeTrue();
        entry2.IsUnlockedForCorrection.Should().BeFalse();
    }
}
