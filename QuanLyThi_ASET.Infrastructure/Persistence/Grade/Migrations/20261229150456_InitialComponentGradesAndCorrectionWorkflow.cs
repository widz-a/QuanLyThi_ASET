using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyThi_ASET.Infrastructure.Persistence.Grade.Migrations
{
    /// <inheritdoc />
    public partial class InitialComponentGradesAndCorrectionWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "Grade");

            migrationBuilder.CreateTable(
                name: "GradeSheets",
                schema: "Grade",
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
                    HasPractice = table.Column<bool>(type: "bit", nullable: false),
                    ComponentStatus = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ConfirmationVersion = table.Column<int>(type: "int", nullable: false),
                    ActiveCorrectionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TotalStudentsCount = table.Column<int>(type: "int", nullable: false),
                    CompletedBpCount = table.Column<int>(type: "int", nullable: false),
                    EligibleBpCount = table.Column<int>(type: "int", nullable: false),
                    IneligibleBpCount = table.Column<int>(type: "int", nullable: false),
                    EntryDeadlineAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastSubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastSubmittedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastSubmittedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    SubmissionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    LastReturnedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LastReturnedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastReturnedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReturnReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FacultyConfirmedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FacultyConfirmedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FacultyConfirmedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    FacultyConfirmationNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsFinalSheetLockedAndPublished = table.Column<bool>(type: "bit", nullable: false),
                    LockedAndPublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LockedAndPublishedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_GradeSheets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GradeCorrectionRequests",
                schema: "Grade",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    GradeSheetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FacultyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    RequestedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedByLecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RequestReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FacultyReviewedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FacultyReviewedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    FacultyReviewNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    FacultyReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    QldtProcessedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    QldtProcessedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    QldtDecisionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    QldtProcessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResubmittedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResubmittedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ResubmissionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ResubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CompletedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CompletedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradeCorrectionRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GradeCorrectionRequests_GradeSheets_GradeSheetId",
                        column: x => x.GradeSheetId,
                        principalSchema: "Grade",
                        principalTable: "GradeSheets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GradeEntries",
                schema: "Grade",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GradeSheetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RosterOrderNumber = table.Column<int>(type: "int", nullable: false),
                    SnapshotStudentCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SnapshotStudentFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SnapshotClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotClassCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IsActiveInRoster = table.Column<bool>(type: "bit", nullable: false),
                    RegularScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    PracticeScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    MidtermScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    RoundedBp = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    IsBpEligible = table.Column<bool>(type: "bit", nullable: true),
                    EntryNote = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IsFacultyConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    FacultyConfirmedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IsUnlockedForCorrection = table.Column<bool>(type: "bit", nullable: false),
                    ActiveCorrectionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastEnteredByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastEnteredByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LastEnteredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradeEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GradeEntries_GradeSheets_GradeSheetId",
                        column: x => x.GradeSheetId,
                        principalSchema: "Grade",
                        principalTable: "GradeSheets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GradeChangeHistories",
                schema: "Grade",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GradeSheetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GradeEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotStudentCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SnapshotStudentFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ComponentType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    OldScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    NewScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    GradeCorrectionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChangedByUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ChangedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ChangedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradeChangeHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GradeChangeHistories_GradeEntries_GradeEntryId",
                        column: x => x.GradeEntryId,
                        principalSchema: "Grade",
                        principalTable: "GradeEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GradeChangeHistories_GradeSheets_GradeSheetId",
                        column: x => x.GradeSheetId,
                        principalSchema: "Grade",
                        principalTable: "GradeSheets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GradeCorrectionRequestItems",
                schema: "Grade",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GradeCorrectionRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GradeEntryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotStudentCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SnapshotStudentFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CurrentRegularScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    CurrentPracticeScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    CurrentMidtermScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    CurrentRoundedBp = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    ProposedRegularScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    ProposedPracticeScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    ProposedMidtermScore = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    ItemReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradeCorrectionRequestItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GradeCorrectionRequestItems_GradeCorrectionRequests_GradeCorrectionRequestId",
                        column: x => x.GradeCorrectionRequestId,
                        principalSchema: "Grade",
                        principalTable: "GradeCorrectionRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GradeCorrectionRequestItems_GradeEntries_GradeEntryId",
                        column: x => x.GradeEntryId,
                        principalSchema: "Grade",
                        principalTable: "GradeEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GradeChangeHistories_Entry_ChangedAt",
                schema: "Grade",
                table: "GradeChangeHistories",
                columns: new[] { "GradeEntryId", "ChangedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_GradeChangeHistories_Sheet_ChangedAt",
                schema: "Grade",
                table: "GradeChangeHistories",
                columns: new[] { "GradeSheetId", "ChangedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_GradeCorrectionRequestItems_GradeEntryId",
                schema: "Grade",
                table: "GradeCorrectionRequestItems",
                column: "GradeEntryId");

            migrationBuilder.CreateIndex(
                name: "UX_GradeCorrectionRequestItems_Request_Entry",
                schema: "Grade",
                table: "GradeCorrectionRequestItems",
                columns: new[] { "GradeCorrectionRequestId", "GradeEntryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GradeCorrectionRequests_Faculty_Status",
                schema: "Grade",
                table: "GradeCorrectionRequests",
                columns: new[] { "FacultyId", "Status", "RequestedAt" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "UX_GradeCorrectionRequests_Code",
                schema: "Grade",
                table: "GradeCorrectionRequests",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_GradeCorrectionRequests_SingleOpenPerSheet",
                schema: "Grade",
                table: "GradeCorrectionRequests",
                column: "GradeSheetId",
                unique: true,
                filter: "[Status] IN ('PendingFacultyReview', 'PendingQldtReopen', 'ReopenedForLecturerEdit', 'ResubmittedToFaculty')");

            migrationBuilder.CreateIndex(
                name: "IX_GradeEntries_Course_Confirmed_Active",
                schema: "Grade",
                table: "GradeEntries",
                columns: new[] { "CourseOfferingId", "IsFacultyConfirmed", "IsActiveInRoster" });

            migrationBuilder.CreateIndex(
                name: "IX_GradeEntries_Student_Confirmed",
                schema: "Grade",
                table: "GradeEntries",
                columns: new[] { "StudentId", "IsFacultyConfirmed" });

            migrationBuilder.CreateIndex(
                name: "UX_GradeEntries_Sheet_Student",
                schema: "Grade",
                table: "GradeEntries",
                columns: new[] { "GradeSheetId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GradeSheets_Faculty_Status",
                schema: "Grade",
                table: "GradeSheets",
                columns: new[] { "FacultyId", "ComponentStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_GradeSheets_Semester_Status",
                schema: "Grade",
                table: "GradeSheets",
                columns: new[] { "SemesterId", "ComponentStatus" });

            migrationBuilder.CreateIndex(
                name: "UX_GradeSheets_Code",
                schema: "Grade",
                table: "GradeSheets",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "UX_GradeSheets_CourseOfferingId",
                schema: "Grade",
                table: "GradeSheets",
                column: "CourseOfferingId",
                unique: true,
                filter: "[IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GradeChangeHistories",
                schema: "Grade");

            migrationBuilder.DropTable(
                name: "GradeCorrectionRequestItems",
                schema: "Grade");

            migrationBuilder.DropTable(
                name: "GradeCorrectionRequests",
                schema: "Grade");

            migrationBuilder.DropTable(
                name: "GradeEntries",
                schema: "Grade");

            migrationBuilder.DropTable(
                name: "GradeSheets",
                schema: "Grade");
        }
    }
}
