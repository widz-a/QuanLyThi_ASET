using System.Reflection;
using FluentAssertions;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class ExamEligibilityDomainRulesTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 28, 10, 0, 0, TimeSpan.FromHours(7));

    [Fact]
    public void EvaluateStudent_Exact20PercentAbsence_ConfirmedBp5_And_Studying_Should_Be_Eligible()
    {
        var offeringId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var classId = Guid.NewGuid();

        // 9 absent periods out of 45 planned periods = exact 20.00% boundary -> Eligible
        var attSnapshot = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId,
            studentId,
            totalPlannedPeriods: 45,
            sessionEntries:
            [
                new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringId, studentId, 5, 0, 5, 0, IsSessionConfirmed: true),
                new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringId, studentId, 4, 0, 0, 4, IsSessionConfirmed: true)
            ],
            assessedAt: FixedNow);

        var result = ExamEligibilityEvaluator.EvaluateStudent(new StudentEligibilityEvaluationInput(
            CourseOfferingId: offeringId,
            StudentId: studentId,
            RosterOrderNumber: 1,
            SnapshotStudentCode: "HV480001",
            SnapshotStudentFullName: "Bùi Quốc An",
            SnapshotClassId: classId,
            SnapshotClassCode: "B1-D48",
            CurrentStudentStatus: StudentStatus.Studying,
            AttendanceSnapshot: attSnapshot,
            MissingPastScheduleJournalCount: 0,
            ComponentGradeBp: 5.0m,
            IsComponentGradeConfirmed: true));

        result.Classification.Should().Be(EligibilityClassification.Eligible);
        result.IsStudentStatusValid.Should().BeTrue();
        result.IsAttendanceEligible.Should().BeTrue();
        result.IsBpEligible.Should().BeTrue();
        result.ReasonCodes.Should().BeEmpty();
    }

    [Fact]
    public void EvaluateStudent_Over20PercentAbsence_EvenWithHighBp_Should_Be_Ineligible()
    {
        var offeringId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var classId = Guid.NewGuid();

        // 10 absent periods out of 45 planned periods = 22.22% > 20% -> Ineligible
        var attSnapshot = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId,
            studentId,
            totalPlannedPeriods: 45,
            sessionEntries:
            [
                new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringId, studentId, 10, 0, 4, 6, IsSessionConfirmed: true)
            ],
            assessedAt: FixedNow);

        var result = ExamEligibilityEvaluator.EvaluateStudent(new StudentEligibilityEvaluationInput(
            CourseOfferingId: offeringId,
            StudentId: studentId,
            RosterOrderNumber: 1,
            SnapshotStudentCode: "HV480002",
            SnapshotStudentFullName: "Nguyễn Hoàng Dũng",
            SnapshotClassId: classId,
            SnapshotClassCode: "B1-D48",
            CurrentStudentStatus: StudentStatus.Studying,
            AttendanceSnapshot: attSnapshot,
            MissingPastScheduleJournalCount: 0,
            ComponentGradeBp: 9.0m,
            IsComponentGradeConfirmed: true));

        result.Classification.Should().Be(EligibilityClassification.Ineligible);
        result.IsAttendanceEligible.Should().BeFalse();
        result.ReasonCodes.Should().Contain(EligibilityReasonCodes.AbsenceRateOver20Percent);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(8.0, false)]
    public void EvaluateStudent_MissingOrUnconfirmedBp_WithPassingAttendance_Should_Be_NeedsData_Never_Ineligible(
        double? rawBp,
        bool isConfirmed)
    {
        var offeringId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var classId = Guid.NewGuid();

        var attSnapshot = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId,
            studentId,
            totalPlannedPeriods: 45,
            sessionEntries: [],
            assessedAt: FixedNow);

        var result = ExamEligibilityEvaluator.EvaluateStudent(new StudentEligibilityEvaluationInput(
            CourseOfferingId: offeringId,
            StudentId: studentId,
            RosterOrderNumber: 1,
            SnapshotStudentCode: "HV480003",
            SnapshotStudentFullName: "Lê Minh Quân",
            SnapshotClassId: classId,
            SnapshotClassCode: "B1-D48",
            CurrentStudentStatus: StudentStatus.Studying,
            AttendanceSnapshot: attSnapshot,
            MissingPastScheduleJournalCount: 0,
            ComponentGradeBp: rawBp.HasValue ? (decimal)rawBp.Value : null,
            IsComponentGradeConfirmed: isConfirmed));

        result.Classification.Should().Be(EligibilityClassification.NeedsData);
        result.IsBpEligible.Should().BeNull();
        result.ReasonCodes.Should().Contain(EligibilityReasonCodes.MissingConfirmedComponentGrade);
    }

    [Fact]
    public void EvaluateStudent_ConfirmedBpBelow5_Should_Be_Ineligible()
    {
        var offeringId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var classId = Guid.NewGuid();

        var attSnapshot = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId,
            studentId,
            totalPlannedPeriods: 45,
            sessionEntries: [],
            assessedAt: FixedNow);

        var result = ExamEligibilityEvaluator.EvaluateStudent(new StudentEligibilityEvaluationInput(
            CourseOfferingId: offeringId,
            StudentId: studentId,
            RosterOrderNumber: 1,
            SnapshotStudentCode: "HV480004",
            SnapshotStudentFullName: "Phạm Tuấn Hùng",
            SnapshotClassId: classId,
            SnapshotClassCode: "B1-D48",
            CurrentStudentStatus: StudentStatus.Studying,
            AttendanceSnapshot: attSnapshot,
            MissingPastScheduleJournalCount: 0,
            ComponentGradeBp: 4.5m,
            IsComponentGradeConfirmed: true));

        result.Classification.Should().Be(EligibilityClassification.Ineligible);
        result.IsBpEligible.Should().BeFalse();
        result.ReasonCodes.Should().Contain(EligibilityReasonCodes.ComponentGradeBelowMinimum);
    }

    [Fact]
    public void EvaluateStudent_ZeroPlannedPeriods_Or_UnconfirmedJournals_Or_MissingPastJournals_Should_Be_NeedsData()
    {
        var offeringId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var classId = Guid.NewGuid();

        // Case A: Zero planned periods
        var zeroPlanSnap = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId, studentId, totalPlannedPeriods: 0, sessionEntries: [], assessedAt: FixedNow);

        var resZeroPlan = ExamEligibilityEvaluator.EvaluateStudent(new StudentEligibilityEvaluationInput(
            offeringId, studentId, 1, "HV01", "Học viên 1", classId, "B1",
            StudentStatus.Studying, zeroPlanSnap, MissingPastScheduleJournalCount: 0,
            ComponentGradeBp: 8.0m, IsComponentGradeConfirmed: true));

        resZeroPlan.Classification.Should().Be(EligibilityClassification.NeedsData);
        resZeroPlan.ReasonCodes.Should().Contain(EligibilityReasonCodes.MissingOrZeroPlannedPeriods);

        // Case B: Unconfirmed Draft/Reopened class journal exists
        var unconfirmedJournalSnap = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId,
            studentId,
            totalPlannedPeriods: 45,
            sessionEntries:
            [
                new TeachingSessionStudentAttendanceEntry(Guid.NewGuid(), offeringId, studentId, 4, 4, 0, 0, IsSessionConfirmed: false)
            ],
            assessedAt: FixedNow);

        var resUnconfirmed = ExamEligibilityEvaluator.EvaluateStudent(new StudentEligibilityEvaluationInput(
            offeringId, studentId, 1, "HV01", "Học viên 1", classId, "B1",
            StudentStatus.Studying, unconfirmedJournalSnap, MissingPastScheduleJournalCount: 0,
            ComponentGradeBp: 8.0m, IsComponentGradeConfirmed: true));

        resUnconfirmed.Classification.Should().Be(EligibilityClassification.NeedsData);
        resUnconfirmed.ReasonCodes.Should().Contain(EligibilityReasonCodes.UnconfirmedClassJournals);

        // Case C: Past scheduled lesson missing journal
        var cleanSnap = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId, studentId, totalPlannedPeriods: 45, sessionEntries: [], assessedAt: FixedNow);

        var resMissingPast = ExamEligibilityEvaluator.EvaluateStudent(new StudentEligibilityEvaluationInput(
            offeringId, studentId, 1, "HV01", "Học viên 1", classId, "B1",
            StudentStatus.Studying, cleanSnap, MissingPastScheduleJournalCount: 2,
            ComponentGradeBp: 8.0m, IsComponentGradeConfirmed: true));

        resMissingPast.Classification.Should().Be(EligibilityClassification.NeedsData);
        resMissingPast.ReasonCodes.Should().Contain(EligibilityReasonCodes.MissingPastScheduleJournals);
    }

    [Theory]
    [InlineData(StudentStatus.OnLeave)]
    [InlineData(StudentStatus.DroppedOut)]
    [InlineData(StudentStatus.Graduated)]
    public void EvaluateStudent_NonStudyingStatus_Should_Always_Be_Ineligible_EvenWhenBpIsMissing(StudentStatus status)
    {
        var offeringId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var classId = Guid.NewGuid();

        var attSnapshot = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringId, studentId, totalPlannedPeriods: 45, sessionEntries: [], assessedAt: FixedNow);

        var result = ExamEligibilityEvaluator.EvaluateStudent(new StudentEligibilityEvaluationInput(
            offeringId, studentId, 1, "HV05", "Học viên Bảo lưu", classId, "B1",
            status, attSnapshot, MissingPastScheduleJournalCount: 0,
            ComponentGradeBp: null, IsComponentGradeConfirmed: false));

        result.Classification.Should().Be(EligibilityClassification.Ineligible);
        result.IsStudentStatusValid.Should().BeFalse();
        result.ReasonCodes.Should().Contain(EligibilityReasonCodes.StudentStatusNotStudying);
    }

    [Fact]
    public void EvaluateStudent_CrossCourseOfferingAttendance_Should_Throw_DomainException()
    {
        var offeringA = Guid.NewGuid();
        var offeringB = Guid.NewGuid();
        var studentId = Guid.NewGuid();

        var wrongOfferingSnap = AttendanceEligibilityEvaluator.EvaluateFromSessions(
            offeringB, studentId, totalPlannedPeriods: 45, sessionEntries: [], assessedAt: FixedNow);

        var act = () => ExamEligibilityEvaluator.EvaluateStudent(new StudentEligibilityEvaluationInput(
            offeringA, studentId, 1, "HV01", "Học viên 1", Guid.NewGuid(), "B1",
            StudentStatus.Studying, wrongOfferingSnap, 0, 8.0m, true));

        act.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ELIGIBILITY_ATTENDANCE_IDENTITY_MISMATCH");
    }

    [Fact]
    public void ApprovalRecord_Should_Block_HomeroomApproval_When_NeedsDataExists_And_Enforce_Immutability_Once_Approved()
    {
        var offeringId = Guid.NewGuid();
        var classId = Guid.NewGuid();
        var qldtUserId = Guid.NewGuid();
        var homeroomUserId = Guid.NewGuid();
        var homeroomStaffId = Guid.NewGuid();
        var homeroomAssignmentId = Guid.NewGuid();
        var policy = ExamEligibilityPolicyOptions.Default;

        var record = ExamEligibilityApprovalRecord.CreateInitialDraft(
            "HP-ATPM-261-B1",
            offeringId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            classId,
            policy,
            homeroomUserId,
            "Đại úy Hoàng Chủ Nhiệm",
            "chunhiem_b1",
            FixedNow);

        // 1. Apply assessments containing NeedsData -> Direct 1-step Homeroom Approve from Draft MUST fail with ELIGIBILITY_APPROVAL_BLOCKED_NEEDS_DATA
        var stuId = Guid.NewGuid();
        var attSnap = AttendanceEligibilityEvaluator.EvaluateFromSessions(offeringId, stuId, 45, [], FixedNow);
        var needsDataInput = new StudentEligibilityEvaluationInput(
            offeringId, stuId, 1, "HV01", "Bùi Quốc An", classId, "B1-D48",
            StudentStatus.Studying, attSnap, 0, ComponentGradeBp: null, IsComponentGradeConfirmed: false);
        var needsDataEval = ExamEligibilityEvaluator.EvaluateStudent(needsDataInput, policy);
        var needsDataAssessment = ExamEligibilityAssessment.CreateFromEvaluation(record.Id, needsDataInput, needsDataEval);

        record.ApplyEvaluationSummary([needsDataAssessment], policy, FixedNow, "chunhiem_b1");
        record.NeedsDataCount.Should().Be(1);

        var blockedApprove = () => record.ApproveByHomeroom(
            homeroomUserId, homeroomStaffId, "chunhiem_b1", "Đại úy Hoàng Chủ Nhiệm",
            homeroomAssignmentId, "Duyệt", FixedNow.AddMinutes(10));

        blockedApprove.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ELIGIBILITY_APPROVAL_BLOCKED_NEEDS_DATA");

        // 2. Recording supplement request (Returned) from Draft requires mandatory reason
        var emptyReturn = () => record.ReturnByHomeroom(homeroomUserId, "chunhiem_b1", "Đại úy Hoàng Chủ Nhiệm", "   ", FixedNow.AddMinutes(11));
        emptyReturn.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ELIGIBILITY_RETURN_REASON_REQUIRED");

        record.ReturnByHomeroom(homeroomUserId, "chunhiem_b1", "Đại úy Hoàng Chủ Nhiệm", "Đề nghị bổ sung điểm BP xác nhận từ Khoa", FixedNow.AddMinutes(12));
        record.Status.Should().Be(EligibilityApprovalStatus.Returned);

        // 3. Refresh with confirmed BP -> ReviewerComparisonNote does NOT alter classification -> Direct 1-step Approve & Freeze Snapshot
        var eligibleInput = needsDataInput with { ComponentGradeBp = 4.5m, IsComponentGradeConfirmed = true };
        var ineligibleEval = ExamEligibilityEvaluator.EvaluateStudent(eligibleInput, policy);
        var finalAssessment = ExamEligibilityAssessment.CreateFromEvaluation(record.Id, eligibleInput, ineligibleEval);

        finalAssessment.UpdateReviewerComparisonNote("Học viên có đơn xin bảo lưu điểm thực hành nhưng chưa đủ 5,0.", record.Status);
        finalAssessment.Classification.Should().Be(EligibilityClassification.Ineligible);

        record.ApplyEvaluationSummary([finalAssessment], policy, FixedNow.AddMinutes(20), "chunhiem_b1");
        record.NeedsDataCount.Should().Be(0);

        record.ApproveByHomeroom(
            homeroomUserId, homeroomStaffId, "chunhiem_b1", "Đại úy Hoàng Chủ Nhiệm",
            homeroomAssignmentId, "Nhất trí chốt danh sách chuyển Phòng QLĐT xếp lịch thi", FixedNow.AddMinutes(30));

        record.Status.Should().Be(EligibilityApprovalStatus.Approved);

        // 4. Approved record blocks refresh, note edit, and soft delete
        var refreshAfterApproved = () => record.ApplyEvaluationSummary([finalAssessment], policy, FixedNow.AddMinutes(40), "qldt_demo");
        refreshAfterApproved.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ELIGIBILITY_RECORD_LOCKED_FOR_REFRESH");

        var noteEditAfterApproved = () => finalAssessment.UpdateReviewerComparisonNote("Sửa sau khi duyệt", record.Status);
        noteEditAfterApproved.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ASSESSMENT_NOTE_RECORD_LOCKED");

        var deleteAfterApproved = () => record.SoftDelete(FixedNow.AddMinutes(45), "qldt_demo");
        deleteAfterApproved.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "ELIGIBILITY_APPROVED_CANNOT_DELETE");

        // 5. Freeze ApprovalSnapshot & verify cryptographic integrity
        var adminCtx = new ApprovalSnapshotAdministrativeContext(
            "HỌC VIỆN KỸ THUẬT VÀ CÔNG NGHỆ AN NINH",
            "2026-2027", "Năm học 2026 - 2027",
            "2026-2027-HK1", "Học kỳ 1",
            "K-CNTT", "Khoa CNTT",
            "ATPM-301", "An toàn phần mềm",
            "HP-ATPM-261-B1",
            "B1-D48", "Trung đội B1-D48",
            ClassType.Platoon);

        var (snapshot, items) = ApprovalSnapshot.FreezeApprovedRecord(
            record,
            adminCtx,
            [finalAssessment],
            "[]",
            """{"DocumentCode":"BBTC-HP-ATPM-261-B1-V1","Verified":true}""");

        snapshot.VerifyIntegrity().Should().BeTrue();
        items.Should().ContainSingle().Which.TotalPlannedPeriods.Should().Be(45);
    }

    [Fact]
    public void ApprovalSnapshot_And_ApprovalSnapshotStudentItem_Should_Have_Zero_Public_Setters_Or_Mutators()
    {
        foreach (var immutableType in new[] { typeof(ApprovalSnapshot), typeof(ApprovalSnapshotStudentItem) })
        {
            var publicSettableProps = immutableType
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.SetMethod is { IsPublic: true })
                .ToList();

            publicSettableProps.Should().BeEmpty($"{immutableType.Name} must be strictly write-once with zero public setters");

            var allowedPublicInstanceMethods = new HashSet<string>(StringComparer.Ordinal)
            {
                nameof(ApprovalSnapshot.VerifyIntegrity),
                nameof(object.Equals),
                nameof(object.GetHashCode),
                nameof(object.ToString),
                nameof(object.GetType)
            };

            var unexpectedMethods = immutableType
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && !allowedPublicInstanceMethods.Contains(m.Name))
                .ToList();

            unexpectedMethods.Should().BeEmpty($"{immutableType.Name} must expose zero mutating instance methods");
        }
    }
}
