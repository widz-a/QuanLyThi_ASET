using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic.Migrations
{
    /// <inheritdoc />
    public partial class AddActualLessonsAndElectronicClassJournals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ActualLessonLecturers",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActualLessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActualLessonLecturers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ActualLessons",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduledLessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OriginType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ActualDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ActualStartPeriod = table.Column<int>(type: "int", nullable: false),
                    ActualEndPeriod = table.Column<int>(type: "int", nullable: false),
                    ActualPeriodCount = table.Column<int>(type: "int", nullable: false),
                    TaughtByLecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsSubstituteTeaching = table.Column<bool>(type: "bit", nullable: false),
                    ReplacedLecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubstituteOrAdHocReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ActualRoomOrLocationName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NormalizedActualLocationKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    HasScheduleDiscrepancy = table.Column<bool>(type: "bit", nullable: false),
                    DiscrepancySummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ExceedsPeriodThreshold = table.Column<bool>(type: "bit", nullable: false),
                    PeriodVarianceExplanation = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_ActualLessons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ActualLessons_CourseOfferings_CourseOfferingId",
                        column: x => x.CourseOfferingId,
                        principalSchema: "Academic",
                        principalTable: "CourseOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ActualLessons_ScheduledLessons_ScheduledLessonId",
                        column: x => x.ScheduledLessonId,
                        principalSchema: "Academic",
                        principalTable: "ScheduledLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceRecords",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ElectronicClassJournalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActualLessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RosterOrderNumber = table.Column<int>(type: "int", nullable: false),
                    SnapshotStudentCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SnapshotStudentFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SnapshotClassCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    AttendedPeriods = table.Column<int>(type: "int", nullable: false),
                    ExcusedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    UnexcusedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    AbsenceReasonOrNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClassJournalConfirmationEvents",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ElectronicClassJournalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    FromStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ToStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ReasonOrNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BeforeSummaryJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterSummaryJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ActorUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassJournalConfirmationEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClassJournalVersionSnapshots",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ElectronicClassJournalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    SnapshotStage = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SnapshotPayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CapturedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CapturedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    CapturedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassJournalVersionSnapshots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ElectronicClassJournals",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActualLessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LessonContent = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    ContentCompletionStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ContentAdjustmentOrIncompleteReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LearningAndDisciplineRemarks = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    GeneralNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RosterCount = table.Column<int>(type: "int", nullable: false),
                    PresentCount = table.Column<int>(type: "int", nullable: false),
                    AbsentCount = table.Column<int>(type: "int", nullable: false),
                    ExcusedAbsentCount = table.Column<int>(type: "int", nullable: false),
                    UnexcusedAbsentCount = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CurrentVersionNumber = table.Column<int>(type: "int", nullable: false),
                    LecturerConfirmedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LecturerConfirmedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    LecturerConfirmedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClassManagerVerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClassManagerVerifiedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ClassManagerVerifiedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ClassManagerVerificationNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastReopenedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastReopenedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    LastReopenedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastReopenReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_ElectronicClassJournals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicClassJournals_ActualLessons_ActualLessonId",
                        column: x => x.ActualLessonId,
                        principalSchema: "Academic",
                        principalTable: "ActualLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicClassJournals_CourseOfferings_CourseOfferingId",
                        column: x => x.CourseOfferingId,
                        principalSchema: "Academic",
                        principalTable: "CourseOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ActualLessonLecturers_LecturerId",
                schema: "Academic",
                table: "ActualLessonLecturers",
                column: "LecturerId");

            migrationBuilder.CreateIndex(
                name: "UX_ActualLessonLecturers_Lesson_Lecturer",
                schema: "Academic",
                table: "ActualLessonLecturers",
                columns: new[] { "ActualLessonId", "LecturerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ActualLessonLecturers_SingleMain",
                schema: "Academic",
                table: "ActualLessonLecturers",
                column: "ActualLessonId",
                unique: true,
                filter: "[Role] = 'Main'");

            migrationBuilder.CreateIndex(
                name: "IX_ActualLessons_Course_ActualDate",
                schema: "Academic",
                table: "ActualLessons",
                columns: new[] { "CourseOfferingId", "ActualDate", "ActualStartPeriod" });

            migrationBuilder.CreateIndex(
                name: "IX_ActualLessons_TaughtByLecturer_Date",
                schema: "Academic",
                table: "ActualLessons",
                columns: new[] { "TaughtByLecturerId", "ActualDate" });

            migrationBuilder.CreateIndex(
                name: "UX_ActualLessons_ScheduledLessonId_Active",
                schema: "Academic",
                table: "ActualLessons",
                column: "ScheduledLessonId",
                unique: true,
                filter: "[ScheduledLessonId] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_ActualLessonId",
                schema: "Academic",
                table: "AttendanceRecords",
                column: "ActualLessonId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_Course_Student",
                schema: "Academic",
                table: "AttendanceRecords",
                columns: new[] { "CourseOfferingId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "UX_AttendanceRecords_Journal_Student",
                schema: "Academic",
                table: "AttendanceRecords",
                columns: new[] { "ElectronicClassJournalId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassJournalConfirmationEvents_Journal_OccurredAt",
                schema: "Academic",
                table: "ClassJournalConfirmationEvents",
                columns: new[] { "ElectronicClassJournalId", "OccurredAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ClassJournalVersionSnapshots_Course_CapturedAt",
                schema: "Academic",
                table: "ClassJournalVersionSnapshots",
                columns: new[] { "CourseOfferingId", "CapturedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "UX_ClassJournalVersionSnapshots_Journal_Version_Stage",
                schema: "Academic",
                table: "ClassJournalVersionSnapshots",
                columns: new[] { "ElectronicClassJournalId", "VersionNumber", "SnapshotStage" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicClassJournals_Class_Status",
                schema: "Academic",
                table: "ElectronicClassJournals",
                columns: new[] { "ClassId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicClassJournals_Course_Status",
                schema: "Academic",
                table: "ElectronicClassJournals",
                columns: new[] { "CourseOfferingId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_ElectronicClassJournals_ActualLessonId",
                schema: "Academic",
                table: "ElectronicClassJournals",
                column: "ActualLessonId",
                unique: true,
                filter: "[IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ActualLessonLecturers",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "AttendanceRecords",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "ClassJournalConfirmationEvents",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "ClassJournalVersionSnapshots",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "ElectronicClassJournals",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "ActualLessons",
                schema: "Academic");
        }
    }
}
