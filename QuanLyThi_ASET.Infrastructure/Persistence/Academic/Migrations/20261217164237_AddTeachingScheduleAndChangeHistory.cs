using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic.Migrations
{
    /// <inheritdoc />
    public partial class AddTeachingScheduleAndChangeHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScheduleChangeHistories",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeachingScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduledLessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RelatedScheduledLessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangeType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    BeforeSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AffectedClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AffectedClassCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AffectedStudentCount = table.Column<int>(type: "int", nullable: false),
                    AffectedStudentsSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ChangedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduleChangeHistories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledLessonLecturers",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ScheduledLessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledLessonLecturers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TeachingSchedules",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    TargetPlannedPeriods = table.Column<int>(type: "int", nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_TeachingSchedules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeachingSchedules_CourseOfferings_CourseOfferingId",
                        column: x => x.CourseOfferingId,
                        principalSchema: "Academic",
                        principalTable: "CourseOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TeachingSchedules_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalSchema: "Academic",
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledLessons",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeachingScheduleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LessonDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartPeriod = table.Column<int>(type: "int", nullable: false),
                    EndPeriod = table.Column<int>(type: "int", nullable: false),
                    PeriodCount = table.Column<int>(type: "int", nullable: false),
                    LessonKind = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ReferenceScheduledLessonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MainLecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomOrLocationName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NormalizedLocationKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    PlannedContent = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IsAuthorizedAssignmentOverride = table.Column<bool>(type: "bit", nullable: false),
                    AssignmentOverrideReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CancellationOrChangeReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_ScheduledLessons", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduledLessons_CourseOfferings_CourseOfferingId",
                        column: x => x.CourseOfferingId,
                        principalSchema: "Academic",
                        principalTable: "CourseOfferings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduledLessons_ScheduledLessons_ReferenceScheduledLessonId",
                        column: x => x.ReferenceScheduledLessonId,
                        principalSchema: "Academic",
                        principalTable: "ScheduledLessons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ScheduledLessons_TeachingSchedules_TeachingScheduleId",
                        column: x => x.TeachingScheduleId,
                        principalSchema: "Academic",
                        principalTable: "TeachingSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleChangeHistories_Course_ChangedAt",
                schema: "Academic",
                table: "ScheduleChangeHistories",
                columns: new[] { "CourseOfferingId", "ChangedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduleChangeHistories_Lesson_ChangedAt",
                schema: "Academic",
                table: "ScheduleChangeHistories",
                columns: new[] { "ScheduledLessonId", "ChangedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledLessonLecturers_LecturerId",
                schema: "Academic",
                table: "ScheduledLessonLecturers",
                column: "LecturerId");

            migrationBuilder.CreateIndex(
                name: "UX_ScheduledLessonLecturers_Lesson_Lecturer",
                schema: "Academic",
                table: "ScheduledLessonLecturers",
                columns: new[] { "ScheduledLessonId", "LecturerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ScheduledLessonLecturers_SingleMain",
                schema: "Academic",
                table: "ScheduledLessonLecturers",
                column: "ScheduledLessonId",
                unique: true,
                filter: "[Role] = 'Main'");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledLessons_Class_Date_Period",
                schema: "Academic",
                table: "ScheduledLessons",
                columns: new[] { "ClassId", "LessonDate", "StartPeriod", "EndPeriod" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledLessons_Course_Date_Start",
                schema: "Academic",
                table: "ScheduledLessons",
                columns: new[] { "CourseOfferingId", "LessonDate", "StartPeriod" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledLessons_MainLecturer_Date",
                schema: "Academic",
                table: "ScheduledLessons",
                columns: new[] { "MainLecturerId", "LessonDate" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledLessons_ReferenceScheduledLessonId",
                schema: "Academic",
                table: "ScheduledLessons",
                column: "ReferenceScheduledLessonId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledLessons_Room_Date_Period",
                schema: "Academic",
                table: "ScheduledLessons",
                columns: new[] { "NormalizedLocationKey", "LessonDate", "StartPeriod", "EndPeriod" },
                filter: "[NormalizedLocationKey] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledLessons_TeachingScheduleId",
                schema: "Academic",
                table: "ScheduledLessons",
                column: "TeachingScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_TeachingSchedules_SemesterId_ClassId",
                schema: "Academic",
                table: "TeachingSchedules",
                columns: new[] { "SemesterId", "ClassId" });

            migrationBuilder.CreateIndex(
                name: "UX_TeachingSchedules_CourseOfferingId",
                schema: "Academic",
                table: "TeachingSchedules",
                column: "CourseOfferingId",
                unique: true,
                filter: "[IsDeleted] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScheduleChangeHistories",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "ScheduledLessonLecturers",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "ScheduledLessons",
                schema: "Academic");

            migrationBuilder.DropTable(
                name: "TeachingSchedules",
                schema: "Academic");
        }
    }
}
