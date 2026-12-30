using FluentAssertions;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Examination;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class ExaminationDomainRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 9, 0, 0, TimeSpan.FromHours(7));

    [Theory]
    [InlineData(1, "001")]
    [InlineData(9, "009")]
    [InlineData(29, "029")]
    [InlineData(105, "105")]
    [InlineData(999, "999")]
    [InlineData(1000, "1000")]
    public void FormatCandidateNumberSbd_Should_Produce_ThreeDigit_ZeroPadded_Sequence_Per_DEC_ADR_023(
        int orderNumber,
        string expectedSbd)
    {
        ExamRoomAllocationCalculator.FormatCandidateNumberSbd(orderNumber)
            .Should().Be(expectedSbd);

        var invalidAct = () => ExamRoomAllocationCalculator.FormatCandidateNumberSbd(0);
        invalidAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "SBD_ORDER_INVALID");
    }

    [Fact]
    public void OrderAndAssignSbd_Should_Follow_RosterOrder_For_EndOfCourse_And_VietnameseGivenName_With_StudentCodeTieBreaker_For_Retake()
    {
        var classId = Guid.NewGuid();
        var snapId = Guid.NewGuid();

        var seeds = new[]
        {
            new ExamCandidateSeedInput(Guid.NewGuid(), classId, "B1-D48", "HV480003", "Lê Minh Quân", RosterOrderNumber: 1, ComponentGradeBp: 7.0m, snapId),
            new ExamCandidateSeedInput(Guid.NewGuid(), classId, "B1-D48", "HV480004", "Phạm Tuấn Hùng", RosterOrderNumber: 2, ComponentGradeBp: 6.5m, snapId),
            new ExamCandidateSeedInput(Guid.NewGuid(), classId, "B1-D48", "HV480002", "Nguyễn Hoàng An", RosterOrderNumber: 3, ComponentGradeBp: 8.0m, snapId),
            new ExamCandidateSeedInput(Guid.NewGuid(), classId, "B1-D48", "HV480001", "Nguyễn Hoàng An", RosterOrderNumber: 4, ComponentGradeBp: 8.5m, snapId),
            new ExamCandidateSeedInput(Guid.NewGuid(), classId, "B1-D48", "HV480005", "Trần Quốc Dũng", RosterOrderNumber: 5, ComponentGradeBp: 5.5m, snapId)
        };

        // 1. EndOfCourse follows RosterOrderNumber (1 -> 5) regardless of alphabetical name
        var endOfCourseOrdered = ExamRoomAllocationCalculator.OrderAndAssignSbd(
            ExamType.EndOfCourse,
            classId,
            seeds);

        endOfCourseOrdered.Select(x => (x.StudentCode, x.CandidateNumberSbd)).Should().Equal(
            ("HV480003", "001"),
            ("HV480004", "002"),
            ("HV480002", "003"),
            ("HV480001", "004"),
            ("HV480005", "005"));

        // 2. Retake / Improvement / Supplementary sorts by Vietnamese GivenName -> FamilyAndMiddleName -> StudentCode (FR-EX-011)
        //    An (HV480001 before HV480002 by StudentCode tie-breaker) -> Dũng -> Hùng -> Quân
        foreach (var nonRegularType in new[] { ExamType.Retake, ExamType.Improvement, ExamType.Supplementary })
        {
            var sorted = ExamRoomAllocationCalculator.OrderAndAssignSbd(nonRegularType, classId, seeds);
            sorted.Select(x => (x.StudentCode, x.CandidateNumberSbd)).Should().Equal(
                ("HV480001", "001"),
                ("HV480002", "002"),
                ("HV480005", "003"),
                ("HV480004", "004"),
                ("HV480003", "005"));
        }
    }

    [Fact]
    public void OrderAndAssignSbd_And_RoomAllocation_Should_Strictly_Reject_Mixed_Classes_Across_All_ExamTypes()
    {
        var classB1 = Guid.NewGuid();
        var classB2 = Guid.NewGuid();

        var mixedSeeds = new[]
        {
            new ExamCandidateSeedInput(Guid.NewGuid(), classB1, "B1-D48", "HV01", "Bùi Quốc An", 1, 7.5m, null),
            new ExamCandidateSeedInput(Guid.NewGuid(), classB2, "B2-D48", "HV02", "Trần Văn Bình", 1, 7.0m, null)
        };

        var orderMixedAct = () => ExamRoomAllocationCalculator.OrderAndAssignSbd(ExamType.Retake, classB1, mixedSeeds);
        orderMixedAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "EXAM_MIXED_CLASSES_FORBIDDEN");

        var allocateMixedAct = () => ExamRoomAllocationCalculator.AllocateCandidatesSequentiallyToRooms(
            ExamFormat.Written,
            classB1,
            [(Guid.NewGuid(), classB1, 1), (Guid.NewGuid(), classB2, 2)],
            [new PhysicalExamRoomSpec(Guid.NewGuid(), "P.101", "Phòng 101", 30, IsActive: true)]);

        allocateMixedAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "EXAM_MIXED_CLASSES_FORBIDDEN");
    }

    [Fact]
    public void AllocateCandidatesSequentiallyToRooms_Should_Split_31_Candidates_Into_30_And_1_Preserving_Sbd_And_Enforce_Capacity_And_Essay_Rules()
    {
        var classId = Guid.NewGuid();
        var seeds = Enumerable.Range(1, 31)
            .Select(i => new ExamCandidateSeedInput(
                Guid.NewGuid(),
                classId,
                "B1-D48",
                $"HV48{i:D4}",
                $"Học viên {i:D2}",
                RosterOrderNumber: i,
                ComponentGradeBp: 7.5m,
                SourceApprovalSnapshotId: null))
            .ToList();

        var ordered = ExamRoomAllocationCalculator.OrderAndAssignSbd(ExamType.EndOfCourse, classId, seeds);
        var activeTuples = ordered.Select(c => (c.StudentId, c.ClassId, c.CandidateOrderNumber)).ToList();

        var room101 = new PhysicalExamRoomSpec(Guid.NewGuid(), "P.101", "Phòng 101", Capacity: 30, IsActive: true);
        var room102 = new PhysicalExamRoomSpec(Guid.NewGuid(), "P.102", "Phòng 102", Capacity: 30, IsActive: true);
        var room103Surplus = new PhysicalExamRoomSpec(Guid.NewGuid(), "P.103", "Phòng 103", Capacity: 30, IsActive: true);

        // 1. Insufficient capacity (only 1 room of 30 for 31 candidates) -> EXAM_INSUFFICIENT_ROOM_CAPACITY
        var insufficientAct = () => ExamRoomAllocationCalculator.AllocateCandidatesSequentiallyToRooms(
            ExamFormat.Written,
            classId,
            activeTuples,
            [room101]);
        insufficientAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "EXAM_INSUFFICIENT_ROOM_CAPACITY");

        // 2. Surplus trailing empty room (3 rooms for 31 candidates when 2 rooms suffice) -> EXAM_SURPLUS_EMPTY_ROOM
        var surplusAct = () => ExamRoomAllocationCalculator.AllocateCandidatesSequentiallyToRooms(
            ExamFormat.Written,
            classId,
            activeTuples,
            [room101, room102, room103Surplus]);
        surplusAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "EXAM_SURPLUS_EMPTY_ROOM");

        // 3. Exact sequential split across P.101 (001..030) and P.102 (031) keeping SBD untouched
        var slices = ExamRoomAllocationCalculator.AllocateCandidatesSequentiallyToRooms(
            ExamFormat.Written,
            classId,
            activeTuples,
            [room101, room102]);

        slices.Should().HaveCount(2);
        slices[0].RoomCode.Should().Be("P.101");
        slices[0].AssignedStudentIds.Should().Equal(ordered.Take(30).Select(x => x.StudentId));
        slices[1].RoomCode.Should().Be("P.102");
        slices[1].AssignedStudentIds.Should().ContainSingle().Which.Should().Be(ordered[30].StudentId);
        ordered[30].CandidateNumberSbd.Should().Be("031");

        // 4. Essay (Tiểu luận) requires NO physical room (FR-EX-005); passing rooms throws EXAM_ESSAY_NO_PHYSICAL_ROOM
        var essayWithRoomAct = () => ExamRoomAllocationCalculator.AllocateCandidatesSequentiallyToRooms(
            ExamFormat.Essay,
            classId,
            activeTuples,
            [room101, room102]);
        essayWithRoomAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "EXAM_ESSAY_NO_PHYSICAL_ROOM");

        ExamRoomAllocationCalculator.AllocateCandidatesSequentiallyToRooms(
            ExamFormat.Essay,
            classId,
            activeTuples,
            []).Should().BeEmpty();

        // 5. MajorProject & Combined DO require physical rooms (FR-EX-005)
        foreach (var roomFormat in new[] { ExamFormat.MajorProject, ExamFormat.Combined })
        {
            var missingRoomsAct = () => ExamRoomAllocationCalculator.AllocateCandidatesSequentiallyToRooms(
                roomFormat,
                classId,
                activeTuples,
                []);
            missingRoomsAct.Should().Throw<DomainException>()
                .Where(e => e.ErrorCode == "EXAM_ROOMS_REQUIRED");
        }
    }

    [Fact]
    public void RemoveInPlaceDueToIneligibility_Should_Withdraw_Candidate_Without_Shifting_Remaining_Candidates_Rooms_Or_Sbds()
    {
        var examId = Guid.NewGuid();
        var subjectExamId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var sessionRoomId = Guid.NewGuid();
        var classId = Guid.NewGuid();

        var ordered = ExamRoomAllocationCalculator.OrderAndAssignSbd(
            ExamType.EndOfCourse,
            classId,
            [
                new ExamCandidateSeedInput(Guid.NewGuid(), classId, "B1-D48", "HV001", "Bùi Quốc An", 1, 8.0m, null),
                new ExamCandidateSeedInput(Guid.NewGuid(), classId, "B1-D48", "HV002", "Nguyễn Hoàng Dũng", 2, 7.5m, null),
                new ExamCandidateSeedInput(Guid.NewGuid(), classId, "B1-D48", "HV003", "Phạm Tuấn Hùng", 3, 6.5m, null)
            ]);

        var candidates = ordered
            .Select(o =>
            {
                var c = ExamCandidate.CreateFromOrderedAssignment(
                    examId,
                    subjectExamId,
                    o,
                    ExamCandidateSourceType.HomeroomApprovalSnapshot,
                    Now,
                    "cb_qldt");
                c.AssignToSessionAndRoom(sessionId, sessionRoomId, classId, Now, "cb_qldt");
                return c;
            })
            .ToList();

        // Remove middle candidate (SBD 002) in-place per DEC-ADR-020 #3
        candidates[1].RemoveInPlaceDueToIneligibility(
            currentRoomCode: "P.101",
            reason: "Bảo lưu kết quả học tập theo QĐ 99/QĐ-HV",
            detectionSource: "Đối soát trạng thái học viên",
            now: Now.AddHours(2),
            actor: "cb_qldt");

        candidates[1].EligibilityStatus.Should().Be(ExamCandidateStatus.RemovedIneligible);
        candidates[1].SessionRoomId.Should().BeNull();
        candidates[1].PreviousSessionRoomId.Should().Be(sessionRoomId);
        candidates[1].PreviousSessionRoomCode.Should().Be("P.101");
        candidates[1].CandidateNumberSbd.Should().Be("002");

        // Remaining candidates 001 and 003 keep exact SessionRoomId and exact SBD!
        candidates[0].SessionRoomId.Should().Be(sessionRoomId);
        candidates[0].CandidateNumberSbd.Should().Be("001");
        candidates[2].SessionRoomId.Should().Be(sessionRoomId);
        candidates[2].CandidateNumberSbd.Should().Be("003");
    }

    [Fact]
    public void Invigilator_OralLecturer_And_PublishedExam_Lifecycle_Guards_Should_Enforce_All_Invariants()
    {
        var staffA = Guid.NewGuid();
        var duplicateInvigAct = () => InvigilatorAssignment.EnsureExactTwoDistinctInvigilators("P.101", staffA, staffA);
        duplicateInvigAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "INVIGILATOR_DUPLICATE_IN_SAME_ROOM");

        var wrongFacultyAct = () => RequiredLecturerAssignment.Assign(
            examId: Guid.NewGuid(),
            examSessionId: Guid.NewGuid(),
            sessionRoomId: Guid.NewGuid(),
            lecturerId: Guid.NewGuid(),
            staffId: Guid.NewGuid(),
            lecturerFacultyId: Guid.NewGuid(),
            requiredSubjectFacultyId: Guid.NewGuid(),
            snapshotStaffCode: "GV-ANM-01",
            snapshotLecturerFullName: "Thiếu tá Nguyễn Văn B",
            now: Now,
            actor: "cb_qldt");

        wrongFacultyAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ORAL_LECTURER_WRONG_FACULTY");

        var exam = Exam.Create(
            code: "KT-HK1-2026",
            name: "Kỳ thi kết thúc học phần HK1",
            academicYearId: Guid.NewGuid(),
            semesterId: Guid.NewGuid(),
            examType: ExamType.EndOfCourse,
            startDate: new DateOnly(2027, 1, 5),
            endDate: new DateOnly(2027, 1, 20),
            description: null,
            now: Now,
            actor: "cb_qldt");

        exam.Publish(Guid.NewGuid(), "Cán bộ Phòng QLĐT", Now.AddMinutes(10), "cb_qldt");

        // Published exam CANNOT be deleted (SRS Section 4 #10, Section 6)
        var deletePublishedAct = () => exam.SoftDelete(Now.AddMinutes(15), "cb_qldt");
        deletePublishedAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "EXAM_PUBLISHED_CANNOT_DELETE");

        // Post-publish header update without reason MUST be rejected
        var updateWithoutReasonAct = () => exam.UpdateHeader(
            name: "Kỳ thi kết thúc học phần HK1 (điều chỉnh)",
            startDate: new DateOnly(2027, 1, 5),
            endDate: new DateOnly(2027, 1, 22),
            description: null,
            postPublishReason: "   ",
            now: Now.AddMinutes(20),
            actor: "cb_qldt");

        updateWithoutReasonAct.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "EXAM_POST_PUBLISH_REASON_REQUIRED");
    }
}
