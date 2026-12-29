using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic.Migrations
{
    /// <inheritdoc />
    public partial class AddExamEligibilityReviewsAndImmutableSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ExamEligibilityApprovalRecords",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcademicYearId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FacultyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    PreviousApprovalRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReevaluationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    TotalStudentsCount = table.Column<int>(type: "int", nullable: false),
                    EligibleCount = table.Column<int>(type: "int", nullable: false),
                    IneligibleCount = table.Column<int>(type: "int", nullable: false),
                    NeedsDataCount = table.Column<int>(type: "int", nullable: false),
                    MaxAllowedAbsenceRate = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: false),
                    IncludeExcusedAbsencesInRate = table.Column<bool>(type: "bit", nullable: false),
                    MinRequiredBp = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                    PreparedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PreparedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreparedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    LastEvaluatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SubmittedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubmittedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SubmissionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReturnedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReturnedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReturnedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReturnReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedByStaffId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    VerifiedHomeroomAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApprovalNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SupersededAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    SupersededByApprovalRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamEligibilityApprovalRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamEligibilityApprovalRecords_CourseOfferings_CourseOfferingId",
                        column: x => x.CourseOfferingId,
                        principalSchema: "Academic",
                        principalTable: "CourseOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExamEligibilityApprovalRecords_ExamEligibilityApprovalRecords_PreviousApprovalRecordId",
                        column: x => x.PreviousApprovalRecordId,
                        principalSchema: "Academic",
                        principalTable: "ExamEligibilityApprovalRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalSnapshots",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovalRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    DocumentCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    InstitutionName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    AcademicYearCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AcademicYearName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    SemesterCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SemesterName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    FacultyCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FacultyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SubjectCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SubjectName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CourseOfferingCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ClassCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ClassName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ClassType = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    MaxAllowedAbsenceRate = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: false),
                    IncludeExcusedAbsencesInLimit = table.Column<bool>(type: "bit", nullable: false),
                    MinRequiredBp = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                    AdditionalRulesSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TotalStudentsCount = table.Column<int>(type: "int", nullable: false),
                    EligibleCount = table.Column<int>(type: "int", nullable: false),
                    IneligibleCount = table.Column<int>(type: "int", nullable: false),
                    NeedsDataCount = table.Column<int>(type: "int", nullable: false),
                    PreparedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreparedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PreparedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ApprovedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedByStaffId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    HomeroomAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovalNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ApprovedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FullDocumentSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    IntegrityHashSha256 = table.Column<string>(type: "nchar(64)", fixedLength: true, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovalSnapshots_CourseOfferings_CourseOfferingId",
                        column: x => x.CourseOfferingId,
                        principalSchema: "Academic",
                        principalTable: "CourseOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalSnapshots_ExamEligibilityApprovalRecords_ApprovalRecordId",
                        column: x => x.ApprovalRecordId,
                        principalSchema: "Academic",
                        principalTable: "ExamEligibilityApprovalRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExamEligibilityAssessments",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovalRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RosterOrderNumber = table.Column<int>(type: "int", nullable: false),
                    SnapshotStudentCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SnapshotStudentFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SnapshotClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotClassCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Classification = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    StudentStatusAtEvaluation = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    IsStudentStatusValid = table.Column<bool>(type: "bit", nullable: false),
                    ConfirmedJournalSessionsCount = table.Column<int>(type: "int", nullable: false),
                    UnconfirmedJournalSessionsCount = table.Column<int>(type: "int", nullable: false),
                    MissingScheduleJournalCount = table.Column<int>(type: "int", nullable: false),
                    TotalPlannedPeriods = table.Column<int>(type: "int", nullable: false),
                    AttendedPeriods = table.Column<int>(type: "int", nullable: false),
                    ExcusedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    UnexcusedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    TotalAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    EvaluatedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    AttendanceRate = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: true),
                    AttendanceEligibilityResult = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IsAttendanceEligible = table.Column<bool>(type: "bit", nullable: true),
                    ComponentGradeBp = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    IsComponentGradeConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    IsBpEligible = table.Column<bool>(type: "bit", nullable: true),
                    AdditionalConditionsEvaluatedJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AreAdditionalConditionsMet = table.Column<bool>(type: "bit", nullable: true),
                    ReasonCodesJson = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ReasonDisplaySummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ReviewerComparisonNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AssessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamEligibilityAssessments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamEligibilityAssessments_CourseOfferings_CourseOfferingId",
                        column: x => x.CourseOfferingId,
                        principalSchema: "Academic",
                        principalTable: "CourseOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExamEligibilityAssessments_ExamEligibilityApprovalRecords_ApprovalRecordId",
                        column: x => x.ApprovalRecordId,
                        principalSchema: "Academic",
                        principalTable: "ExamEligibilityApprovalRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExamEligibilityWorkflowHistories",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovalRecordId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    FromStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                    ToStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ActorFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ReasonOrNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamEligibilityWorkflowHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamEligibilityWorkflowHistories_ExamEligibilityApprovalRecords_ApprovalRecordId",
                        column: x => x.ApprovalRecordId,
                        principalSchema: "Academic",
                        principalTable: "ExamEligibilityApprovalRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ApprovalSnapshotStudentItems",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApprovalSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RosterOrderNumber = table.Column<int>(type: "int", nullable: false),
                    StudentCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StudentFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SnapshotClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotClassCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Classification = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    StudentStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ComponentGradeBp = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    IsComponentGradeConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    TotalPlannedPeriods = table.Column<int>(type: "int", nullable: false),
                    ConfirmedSessionsCount = table.Column<int>(type: "int", nullable: false),
                    AttendedPeriods = table.Column<int>(type: "int", nullable: false),
                    ExcusedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    UnexcusedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    TotalAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    EvaluatedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    AttendanceRate = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: true),
                    AttendanceEligibilityResult = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IsAttendanceEligible = table.Column<bool>(type: "bit", nullable: false),
                    AssessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReasonCodesJson = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ReasonSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ReviewerComparisonNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApprovalSnapshotStudentItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApprovalSnapshotStudentItems_ApprovalSnapshots_ApprovalSnapshotId",
                        column: x => x.ApprovalSnapshotId,
                        principalSchema: "Academic",
                        principalTable: "ApprovalSnapshots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ApprovalSnapshotStudentItems_CourseOfferings_CourseOfferingId",
                        column: x => x.CourseOfferingId,
                        principalSchema: "Academic",
                        principalTable: "CourseOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalSnapshots_Course_ApprovedAt",
                schema: "Academic",
                table: "ApprovalSnapshots",
                columns: new[] { "CourseOfferingId", "ApprovedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "UX_ApprovalSnapshots_ApprovalRecordId",
                schema: "Academic",
                table: "ApprovalSnapshots",
                column: "ApprovalRecordId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ApprovalSnapshots_Course_Version",
                schema: "Academic",
                table: "ApprovalSnapshots",
                columns: new[] { "CourseOfferingId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalSnapshotStudentItems_CourseOfferingId",
                schema: "Academic",
                table: "ApprovalSnapshotStudentItems",
                column: "CourseOfferingId");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalSnapshotStudentItems_Snapshot_Classification",
                schema: "Academic",
                table: "ApprovalSnapshotStudentItems",
                columns: new[] { "ApprovalSnapshotId", "Classification", "RosterOrderNumber" });

            migrationBuilder.CreateIndex(
                name: "UX_ApprovalSnapshotStudentItems_Snapshot_Student",
                schema: "Academic",
                table: "ApprovalSnapshotStudentItems",
                columns: new[] { "ApprovalSnapshotId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamEligibilityApprovalRecords_Class_Status",
                schema: "Academic",
                table: "ExamEligibilityApprovalRecords",
                columns: new[] { "ClassId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamEligibilityApprovalRecords_PreviousApprovalRecordId",
                schema: "Academic",
                table: "ExamEligibilityApprovalRecords",
                column: "PreviousApprovalRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamEligibilityApprovalRecords_Semester_Status",
                schema: "Academic",
                table: "ExamEligibilityApprovalRecords",
                columns: new[] { "SemesterId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_ExamEligibilityApprovalRecords_Code",
                schema: "Academic",
                table: "ExamEligibilityApprovalRecords",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "UX_ExamEligibilityApprovalRecords_Course_Version",
                schema: "Academic",
                table: "ExamEligibilityApprovalRecords",
                columns: new[] { "CourseOfferingId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ExamEligibilityApprovalRecords_SingleOpenDraftOrPending",
                schema: "Academic",
                table: "ExamEligibilityApprovalRecords",
                column: "CourseOfferingId",
                unique: true,
                filter: "[Status] IN ('Draft', 'PendingApproval', 'Returned') AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_ExamEligibilityAssessments_CourseOfferingId",
                schema: "Academic",
                table: "ExamEligibilityAssessments",
                column: "CourseOfferingId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamEligibilityAssessments_Record_Classification",
                schema: "Academic",
                table: "ExamEligibilityAssessments",
                columns: new[] { "ApprovalRecordId", "Classification", "RosterOrderNumber" });

            migrationBuilder.CreateIndex(
                name: "UX_ExamEligibilityAssessments_Record_Student",
                schema: "Academic",
                table: "ExamEligibilityAssessments",
                columns: new[] { "ApprovalRecordId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamEligibilityWorkflowHistories_Record_OccurredAt",
                schema: "Academic",
                table: "ExamEligibilityWorkflowHistories",
                columns: new[] { "ApprovalRecordId", "OccurredAt" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApprovalSnapshotStudentItems",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "ExamEligibilityAssessments",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "ExamEligibilityWorkflowHistories",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "ApprovalSnapshots",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "ExamEligibilityApprovalRecords",
                schema: "Academic");
        }
    }
}
