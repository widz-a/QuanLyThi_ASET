using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentCourseAttendanceSummaries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StudentCourseAttendanceSummaries",
                schema: "Academic",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RosterOrderNumber = table.Column<int>(type: "int", nullable: false),
                    SnapshotStudentCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SnapshotStudentFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SnapshotClassCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    EnrollmentStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    TotalPlannedPeriods = table.Column<int>(type: "int", nullable: false),
                    ConfirmedSessionsCount = table.Column<int>(type: "int", nullable: false),
                    UnconfirmedSessionsCount = table.Column<int>(type: "int", nullable: false),
                    TotalConfirmedPeriods = table.Column<int>(type: "int", nullable: false),
                    TotalAttendedPeriods = table.Column<int>(type: "int", nullable: false),
                    ExcusedAbsentSessionsCount = table.Column<int>(type: "int", nullable: false),
                    UnexcusedAbsentSessionsCount = table.Column<int>(type: "int", nullable: false),
                    ExcusedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    UnexcusedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    TotalAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    EvaluatedAbsentPeriods = table.Column<int>(type: "int", nullable: false),
                    AttendanceRate = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: true),
                    MaxAllowedAbsenceRate = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: false),
                    IncludeExcusedAbsencesInRate = table.Column<bool>(type: "bit", nullable: false),
                    EligibilityResult = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ExceedsAbsenceLimit = table.Column<bool>(type: "bit", nullable: false),
                    WarningLevel = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    HasAbnormalWarning = table.Column<bool>(type: "bit", nullable: false),
                    ReasonCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ReasonSummary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    LastCalculatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentCourseAttendanceSummaries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StudentCourseAttendanceSummaries_Class_Eligibility",
                schema: "Academic",
                table: "StudentCourseAttendanceSummaries",
                columns: new[] { "ClassId", "EnrollmentStatus", "EligibilityResult" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentCourseAttendanceSummaries_Course_Enrollment_Order",
                schema: "Academic",
                table: "StudentCourseAttendanceSummaries",
                columns: new[] { "CourseOfferingId", "EnrollmentStatus", "RosterOrderNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentCourseAttendanceSummaries_Student_Enrollment",
                schema: "Academic",
                table: "StudentCourseAttendanceSummaries",
                columns: new[] { "StudentId", "EnrollmentStatus" });

            migrationBuilder.CreateIndex(
                name: "UX_StudentCourseAttendanceSummaries_Course_Student",
                schema: "Academic",
                table: "StudentCourseAttendanceSummaries",
                columns: new[] { "CourseOfferingId", "StudentId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StudentCourseAttendanceSummaries",
                schema: "Academic");
        }
    }
}
