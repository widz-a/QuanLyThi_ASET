using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Examination;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Examination;

/// <summary>
/// Bounded DbContext for the Examination &amp; Registration schema ([Examination]) (ADR-002, ADR-009).
/// Slice 5 populates ExamRooms, Exams, SubjectExams, ExamSessions, SessionRooms, ExamCandidates,
/// InvigilatorAssignments, RequiredLecturerAssignments, and immutable ExamScheduleChangeHistories.
/// </summary>
public sealed class ExaminationDbContext(
    DbContextOptions<ExaminationDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Examination;

    public DbSet<ExamRoom> ExamRooms => Set<ExamRoom>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<SubjectExam> SubjectExams => Set<SubjectExam>();
    public DbSet<ExamSession> ExamSessions => Set<ExamSession>();
    public DbSet<SessionRoom> SessionRooms => Set<SessionRoom>();
    public DbSet<ExamCandidate> ExamCandidates => Set<ExamCandidate>();
    public DbSet<InvigilatorAssignment> InvigilatorAssignments => Set<InvigilatorAssignment>();
    public DbSet<RequiredLecturerAssignment> RequiredLecturerAssignments => Set<RequiredLecturerAssignment>();
    public DbSet<ExamScheduleChangeHistory> ExamScheduleChangeHistories => Set<ExamScheduleChangeHistory>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceImmutableExamScheduleHistories();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceImmutableExamScheduleHistories();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnforceImmutableExamScheduleHistories()
    {
        foreach (var entry in ChangeTracker.Entries<ExamScheduleChangeHistory>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new DomainException(
                    "EXAM_HISTORY_IMMUTABLE",
                    "Nhật ký lịch sử thay đổi lịch thi và danh sách thí sinh là hồ sơ kiểm toán bất biến, không được phép sửa hoặc xóa (SRS FR-EX-019..022, Mục 4 #10).");
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ExamRoom>(b =>
        {
            b.ToTable("ExamRooms");
            b.HasKey(x => x.Id);

            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.NormalizedLocationKey).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.BuildingOrLocation).HasMaxLength(200).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(300);

            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_ExamRooms_Code");

            b.HasIndex(x => x.NormalizedLocationKey)
                .HasDatabaseName("IX_ExamRooms_NormalizedLocationKey");
        });

        modelBuilder.Entity<Exam>(b =>
        {
            b.ToTable("Exams");
            b.HasKey(x => x.Id);

            b.Property(x => x.Code).HasMaxLength(60).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.ExamType).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.PublishedByFullName).HasMaxLength(200);
            b.Property(x => x.CancellationReason).HasMaxLength(500);

            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_Exams_Code");

            b.HasIndex(x => new { x.SemesterId, x.Status, x.IsCancelled })
                .HasDatabaseName("IX_Exams_Semester_Status");
        });

        modelBuilder.Entity<SubjectExam>(b =>
        {
            b.ToTable("SubjectExams");
            b.HasKey(x => x.Id);

            b.Property(x => x.ExamFormat).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.SourceApprovalDocumentCode).HasMaxLength(100);
            b.Property(x => x.Notes).HasMaxLength(400);

            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();

            b.Ignore(x => x.RequiresPhysicalRoom);
            b.Ignore(x => x.RequiresFacultyLecturerPresence);

            b.HasOne<Exam>()
                .WithMany()
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.ExamId, x.CourseOfferingId })
                .IsUnique()
                .HasDatabaseName("UX_SubjectExams_Exam_CourseOffering");

            b.HasIndex(x => new { x.FacultyId, x.ClassId })
                .HasDatabaseName("IX_SubjectExams_Faculty_Class");
        });

        modelBuilder.Entity<ExamSession>(b =>
        {
            b.ToTable("ExamSessions");
            b.HasKey(x => x.Id);

            b.Property(x => x.Notes).HasMaxLength(400);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();

            b.HasOne<Exam>()
                .WithMany()
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<SubjectExam>()
                .WithMany()
                .HasForeignKey(x => x.SubjectExamId)
                .OnDelete(DeleteBehavior.Restrict);

            // FR-EX-006 & SRS Section 4 #3: One class / CourseOffering has at most 1 session per SubjectExam in an Exam
            b.HasIndex(x => x.SubjectExamId)
                .IsUnique()
                .HasDatabaseName("UX_ExamSessions_SubjectExamId");

            b.HasIndex(x => new { x.SessionDate, x.StartTime, x.EndTime })
                .HasDatabaseName("IX_ExamSessions_Date_TimeWindow");
        });

        modelBuilder.Entity<SessionRoom>(b =>
        {
            b.ToTable("SessionRooms");
            b.HasKey(x => x.Id);

            b.Property(x => x.SnapshotRoomCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.SnapshotRoomName).HasMaxLength(150).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();

            b.HasOne<ExamSession>()
                .WithMany()
                .HasForeignKey(x => x.ExamSessionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<SubjectExam>()
                .WithMany()
                .HasForeignKey(x => x.SubjectExamId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<ExamRoom>()
                .WithMany()
                .HasForeignKey(x => x.ExamRoomId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.ExamSessionId, x.ExamRoomId })
                .IsUnique()
                .HasDatabaseName("UX_SessionRooms_Session_Room");

            b.HasIndex(x => x.ExamRoomId)
                .HasDatabaseName("IX_SessionRooms_ExamRoomId");
        });

        modelBuilder.Entity<ExamCandidate>(b =>
        {
            b.ToTable("ExamCandidates");
            b.HasKey(x => x.Id);

            b.Property(x => x.SnapshotClassCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.SnapshotStudentCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.SnapshotStudentFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.CandidateNumberSbd).HasMaxLength(32).IsRequired();
            b.Property(x => x.PreviousSessionRoomCode).HasMaxLength(40);
            b.Property(x => x.SnapshotComponentGradeBp).HasPrecision(4, 2);

            b.Property(x => x.SourceType).HasConversion<string>().HasMaxLength(48).IsRequired();
            b.Property(x => x.EligibilityStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.RemovedBy).HasMaxLength(256);
            b.Property(x => x.RemovalReason).HasMaxLength(500);
            b.Property(x => x.RemovalDetectionSource).HasMaxLength(200);

            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();

            b.HasOne<Exam>()
                .WithMany()
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<SubjectExam>()
                .WithMany()
                .HasForeignKey(x => x.SubjectExamId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<ExamSession>()
                .WithMany()
                .HasForeignKey(x => x.ExamSessionId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<SessionRoom>()
                .WithMany()
                .HasForeignKey(x => x.SessionRoomId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.SubjectExamId, x.StudentId })
                .IsUnique()
                .HasDatabaseName("UX_ExamCandidates_SubjectExam_Student");

            b.HasIndex(x => new { x.SubjectExamId, x.CandidateNumberSbd })
                .IsUnique()
                .HasDatabaseName("UX_ExamCandidates_SubjectExam_Sbd");

            b.HasIndex(x => new { x.StudentId, x.EligibilityStatus })
                .HasDatabaseName("IX_ExamCandidates_Student_Status");

            b.HasIndex(x => new { x.SessionRoomId, x.CandidateOrderNumber })
                .HasDatabaseName("IX_ExamCandidates_Room_Order");
        });

        modelBuilder.Entity<InvigilatorAssignment>(b =>
        {
            b.ToTable("InvigilatorAssignments");
            b.HasKey(x => x.Id);

            b.Property(x => x.SnapshotStaffCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.SnapshotStaffFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.AssignedBy).HasMaxLength(256);
            b.Property(x => x.RevokedBy).HasMaxLength(256);
            b.Property(x => x.RevokeReason).HasMaxLength(300);

            b.HasOne<SessionRoom>()
                .WithMany()
                .HasForeignKey(x => x.SessionRoomId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.SessionRoomId, x.SlotNumber })
                .IsUnique()
                .HasFilter("[IsActive] = 1")
                .HasDatabaseName("UX_InvigilatorAssignments_Room_Slot_Active");

            b.HasIndex(x => new { x.SessionRoomId, x.StaffId })
                .IsUnique()
                .HasFilter("[IsActive] = 1")
                .HasDatabaseName("UX_InvigilatorAssignments_Room_Staff_Active");

            b.HasIndex(x => new { x.StaffId, x.IsActive })
                .HasDatabaseName("IX_InvigilatorAssignments_Staff_Active");
        });

        modelBuilder.Entity<RequiredLecturerAssignment>(b =>
        {
            b.ToTable("RequiredLecturerAssignments");
            b.HasKey(x => x.Id);

            b.Property(x => x.SnapshotStaffCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.SnapshotLecturerFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.AssignedBy).HasMaxLength(256);
            b.Property(x => x.RevokedBy).HasMaxLength(256);

            b.HasOne<SessionRoom>()
                .WithMany()
                .HasForeignKey(x => x.SessionRoomId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.SessionRoomId, x.LecturerId })
                .IsUnique()
                .HasFilter("[IsActive] = 1")
                .HasDatabaseName("UX_RequiredLecturerAssignments_Room_Lecturer_Active");

            b.HasIndex(x => new { x.StaffId, x.IsActive })
                .HasDatabaseName("IX_RequiredLecturerAssignments_Staff_Active");
        });

        modelBuilder.Entity<ExamScheduleChangeHistory>(b =>
        {
            b.ToTable("ExamScheduleChangeHistories");
            b.HasKey(x => x.Id);

            b.Property(x => x.ChangeType).HasConversion<string>().HasMaxLength(48).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            b.Property(x => x.ActorUserName).HasMaxLength(256).IsRequired();
            b.Property(x => x.ActorFullName).HasMaxLength(200).IsRequired();

            b.HasOne<Exam>()
                .WithMany()
                .HasForeignKey(x => x.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.ExamId, x.ChangedAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_ExamScheduleChangeHistories_Exam_ChangedAt");
        });
    }
}
