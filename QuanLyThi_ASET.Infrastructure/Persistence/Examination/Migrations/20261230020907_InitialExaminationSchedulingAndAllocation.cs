using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuanLyThi_ASET.Infrastructure.Persistence.Examination.Migrations
{
    /// <inheritdoc />
    public partial class InitialExaminationSchedulingAndAllocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "Examination");

            migrationBuilder.CreateTable(
                name: "ExamRooms",
                schema: "Examination",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    NormalizedLocationKey = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    BuildingOrLocation = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Capacity = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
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
                    table.PrimaryKey("PK_ExamRooms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Exams",
                schema: "Examination",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    AcademicYearId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    PublishedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PublishedByFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    StartedInProgressAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    StartedInProgressByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsCancelled = table.Column<bool>(type: "bit", nullable: false),
                    CancelledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CancelledByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CancellationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_Exams", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ExamScheduleChangeHistories",
                schema: "Examination",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExamSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SessionRoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangeType = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    BeforeSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterSnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ActorFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamScheduleChangeHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamScheduleChangeHistories_Exams_ExamId",
                        column: x => x.ExamId,
                        principalSchema: "Examination",
                        principalTable: "Exams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubjectExams",
                schema: "Examination",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CourseOfferingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FacultyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamFormat = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DurationMinutes = table.Column<int>(type: "int", nullable: false),
                    SourceApprovalSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceApprovalVersionNumber = table.Column<int>(type: "int", nullable: true),
                    SourceApprovalDocumentCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ActiveCandidateCount = table.Column<int>(type: "int", nullable: false),
                    RemovedCandidateCount = table.Column<int>(type: "int", nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubjectExams", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubjectExams_Exams_ExamId",
                        column: x => x.ExamId,
                        principalSchema: "Examination",
                        principalTable: "Exams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExamSessions",
                schema: "Examination",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time", nullable: false),
                    IsCompleted = table.Column<bool>(type: "bit", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamSessions_Exams_ExamId",
                        column: x => x.ExamId,
                        principalSchema: "Examination",
                        principalTable: "Exams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExamSessions_SubjectExams_SubjectExamId",
                        column: x => x.SubjectExamId,
                        principalSchema: "Examination",
                        principalTable: "SubjectExams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SessionRooms",
                schema: "Examination",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamRoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoomOrderNumber = table.Column<int>(type: "int", nullable: false),
                    SnapshotRoomCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SnapshotRoomName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    RoomCapacitySnapshot = table.Column<int>(type: "int", nullable: false),
                    AssignedCandidateCount = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionRooms", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SessionRooms_ExamRooms_ExamRoomId",
                        column: x => x.ExamRoomId,
                        principalSchema: "Examination",
                        principalTable: "ExamRooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SessionRooms_ExamSessions_ExamSessionId",
                        column: x => x.ExamSessionId,
                        principalSchema: "Examination",
                        principalTable: "ExamSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SessionRooms_SubjectExams_SubjectExamId",
                        column: x => x.SubjectExamId,
                        principalSchema: "Examination",
                        principalTable: "SubjectExams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExamCandidates",
                schema: "Examination",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SubjectExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SessionRoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreviousSessionRoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreviousSessionRoomCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotClassCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SnapshotStudentCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SnapshotStudentFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RosterOrderNumber = table.Column<int>(type: "int", nullable: false),
                    CandidateOrderNumber = table.Column<int>(type: "int", nullable: false),
                    CandidateNumberSbd = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    SnapshotComponentGradeBp = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                    SourceType = table.Column<string>(type: "nvarchar(48)", maxLength: 48, nullable: false),
                    SourceApprovalSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EligibilityStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RemovedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RemovedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    RemovalReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RemovalDetectionSource = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamCandidates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamCandidates_ExamSessions_ExamSessionId",
                        column: x => x.ExamSessionId,
                        principalSchema: "Examination",
                        principalTable: "ExamSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExamCandidates_Exams_ExamId",
                        column: x => x.ExamId,
                        principalSchema: "Examination",
                        principalTable: "Exams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExamCandidates_SessionRooms_SessionRoomId",
                        column: x => x.SessionRoomId,
                        principalSchema: "Examination",
                        principalTable: "SessionRooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExamCandidates_SubjectExams_SubjectExamId",
                        column: x => x.SubjectExamId,
                        principalSchema: "Examination",
                        principalTable: "SubjectExams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvigilatorAssignments",
                schema: "Examination",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionRoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SlotNumber = table.Column<int>(type: "int", nullable: false),
                    SnapshotStaffCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SnapshotStaffFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AssignedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RevokedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    RevokeReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvigilatorAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InvigilatorAssignments_SessionRooms_SessionRoomId",
                        column: x => x.SessionRoomId,
                        principalSchema: "Examination",
                        principalTable: "SessionRooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RequiredLecturerAssignments",
                schema: "Examination",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExamSessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionRoomId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LecturerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StaffId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FacultyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SnapshotStaffCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SnapshotLecturerFullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AssignedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RevokedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequiredLecturerAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RequiredLecturerAssignments_SessionRooms_SessionRoomId",
                        column: x => x.SessionRoomId,
                        principalSchema: "Examination",
                        principalTable: "SessionRooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ExamCandidates_ExamId",
                schema: "Examination",
                table: "ExamCandidates",
                column: "ExamId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamCandidates_ExamSessionId",
                schema: "Examination",
                table: "ExamCandidates",
                column: "ExamSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamCandidates_Room_Order",
                schema: "Examination",
                table: "ExamCandidates",
                columns: new[] { "SessionRoomId", "CandidateOrderNumber" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamCandidates_Student_Status",
                schema: "Examination",
                table: "ExamCandidates",
                columns: new[] { "StudentId", "EligibilityStatus" });

            migrationBuilder.CreateIndex(
                name: "UX_ExamCandidates_SubjectExam_Sbd",
                schema: "Examination",
                table: "ExamCandidates",
                columns: new[] { "SubjectExamId", "CandidateNumberSbd" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_ExamCandidates_SubjectExam_Student",
                schema: "Examination",
                table: "ExamCandidates",
                columns: new[] { "SubjectExamId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamRooms_NormalizedLocationKey",
                schema: "Examination",
                table: "ExamRooms",
                column: "NormalizedLocationKey");

            migrationBuilder.CreateIndex(
                name: "UX_ExamRooms_Code",
                schema: "Examination",
                table: "ExamRooms",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_Exams_Semester_Status",
                schema: "Examination",
                table: "Exams",
                columns: new[] { "SemesterId", "Status", "IsCancelled" });

            migrationBuilder.CreateIndex(
                name: "UX_Exams_Code",
                schema: "Examination",
                table: "Exams",
                column: "Code",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_ExamScheduleChangeHistories_Exam_ChangedAt",
                schema: "Examination",
                table: "ExamScheduleChangeHistories",
                columns: new[] { "ExamId", "ChangedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ExamSessions_Date_TimeWindow",
                schema: "Examination",
                table: "ExamSessions",
                columns: new[] { "SessionDate", "StartTime", "EndTime" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamSessions_ExamId",
                schema: "Examination",
                table: "ExamSessions",
                column: "ExamId");

            migrationBuilder.CreateIndex(
                name: "UX_ExamSessions_SubjectExamId",
                schema: "Examination",
                table: "ExamSessions",
                column: "SubjectExamId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvigilatorAssignments_Staff_Active",
                schema: "Examination",
                table: "InvigilatorAssignments",
                columns: new[] { "StaffId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "UX_InvigilatorAssignments_Room_Slot_Active",
                schema: "Examination",
                table: "InvigilatorAssignments",
                columns: new[] { "SessionRoomId", "SlotNumber" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "UX_InvigilatorAssignments_Room_Staff_Active",
                schema: "Examination",
                table: "InvigilatorAssignments",
                columns: new[] { "SessionRoomId", "StaffId" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_RequiredLecturerAssignments_Staff_Active",
                schema: "Examination",
                table: "RequiredLecturerAssignments",
                columns: new[] { "StaffId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "UX_RequiredLecturerAssignments_Room_Lecturer_Active",
                schema: "Examination",
                table: "RequiredLecturerAssignments",
                columns: new[] { "SessionRoomId", "LecturerId" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_SessionRooms_ExamRoomId",
                schema: "Examination",
                table: "SessionRooms",
                column: "ExamRoomId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionRooms_SubjectExamId",
                schema: "Examination",
                table: "SessionRooms",
                column: "SubjectExamId");

            migrationBuilder.CreateIndex(
                name: "UX_SessionRooms_Session_Room",
                schema: "Examination",
                table: "SessionRooms",
                columns: new[] { "ExamSessionId", "ExamRoomId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubjectExams_Faculty_Class",
                schema: "Examination",
                table: "SubjectExams",
                columns: new[] { "FacultyId", "ClassId" });

            migrationBuilder.CreateIndex(
                name: "UX_SubjectExams_Exam_CourseOffering",
                schema: "Examination",
                table: "SubjectExams",
                columns: new[] { "ExamId", "CourseOfferingId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExamCandidates",
                schema: "Examination");

            migrationBuilder.DropTable(
                name: "ExamScheduleChangeHistories",
                schema: "Examination");

            migrationBuilder.DropTable(
                name: "InvigilatorAssignments",
                schema: "Examination");

            migrationBuilder.DropTable(
                name: "RequiredLecturerAssignments",
                schema: "Examination");

            migrationBuilder.DropTable(
                name: "SessionRooms",
                schema: "Examination");

            migrationBuilder.DropTable(
                name: "ExamRooms",
                schema: "Examination");

            migrationBuilder.DropTable(
                name: "ExamSessions",
                schema: "Examination");

            migrationBuilder.DropTable(
                name: "SubjectExams",
                schema: "Examination");

            migrationBuilder.DropTable(
                name: "Exams",
                schema: "Examination");
        }
    }
}
