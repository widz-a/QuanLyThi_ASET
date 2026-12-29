using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

/// <summary>
/// Bounded DbContext for the Academic Management schema ([Academic]) (ADR-002, ADR-009).
/// Owns AcademicYears, Semesters, Subjects, CourseOfferings, CourseOfferingLecturers,
/// CourseOfferingStudents (Roster Snapshot), and CourseOfferingRosterHistories.
/// </summary>
public sealed class AcademicDbContext(
    DbContextOptions<AcademicDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Academic;

    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<CourseOffering> CourseOfferings => Set<CourseOffering>();
    public DbSet<CourseOfferingLecturer> CourseOfferingLecturers => Set<CourseOfferingLecturer>();
    public DbSet<CourseOfferingStudent> CourseOfferingStudents => Set<CourseOfferingStudent>();
    public DbSet<CourseOfferingRosterHistory> CourseOfferingRosterHistories => Set<CourseOfferingRosterHistory>();

    // Slice 3A: Teaching Schedule, Scheduled Lessons, Lesson Lecturers & Change Histories
    public DbSet<TeachingSchedule> TeachingSchedules => Set<TeachingSchedule>();
    public DbSet<ScheduledLesson> ScheduledLessons => Set<ScheduledLesson>();
    public DbSet<ScheduledLessonLecturer> ScheduledLessonLecturers => Set<ScheduledLessonLecturer>();
    public DbSet<ScheduleChangeHistory> ScheduleChangeHistories => Set<ScheduleChangeHistory>();

    // Slice 3B: Actual Lessons, Electronic Class Journals, Attendance Records, Version Snapshots & Confirmation Events
    public DbSet<ActualLesson> ActualLessons => Set<ActualLesson>();
    public DbSet<ActualLessonLecturer> ActualLessonLecturers => Set<ActualLessonLecturer>();
    public DbSet<ElectronicClassJournal> ElectronicClassJournals => Set<ElectronicClassJournal>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<ClassJournalVersionSnapshot> ClassJournalVersionSnapshots => Set<ClassJournalVersionSnapshot>();
    public DbSet<ClassJournalConfirmationEvent> ClassJournalConfirmationEvents => Set<ClassJournalConfirmationEvent>();

    // Slice 3C: Student Course Attendance Summaries (Read/Projection Entity derived from confirmed Class Journals)
    public DbSet<StudentCourseAttendanceSummary> StudentCourseAttendanceSummaries => Set<StudentCourseAttendanceSummary>();

    // Slice 3D: Exam Eligibility Approval Records, Assessments, Workflow Histories & Immutable ApprovalSnapshots
    public DbSet<ExamEligibilityApprovalRecord> ExamEligibilityApprovalRecords => Set<ExamEligibilityApprovalRecord>();
    public DbSet<ExamEligibilityAssessment> ExamEligibilityAssessments => Set<ExamEligibilityAssessment>();
    public DbSet<ExamEligibilityWorkflowHistory> ExamEligibilityWorkflowHistories => Set<ExamEligibilityWorkflowHistory>();
    public DbSet<ApprovalSnapshot> ApprovalSnapshots => Set<ApprovalSnapshot>();
    public DbSet<ApprovalSnapshotStudentItem> ApprovalSnapshotStudentItems => Set<ApprovalSnapshotStudentItem>();

    public override int SaveChanges()
    {
        EnforceImmutableApprovalSnapshots();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        EnforceImmutableApprovalSnapshots();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void EnforceImmutableApprovalSnapshots()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is ApprovalSnapshot or ApprovalSnapshotStudentItem
                && entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new DomainException(
                    "APPROVAL_SNAPSHOT_IMMUTABLE",
                    "ApprovalSnapshot đã được Chủ nhiệm lớp phê duyệt là hồ sơ đóng băng bất biến (Write-Once), tuyệt đối không được phép sửa đổi hoặc xóa (FR-ELG-008, FR-ELG-009).");
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AcademicYear>(b =>
        {
            b.ToTable("AcademicYears");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Code).HasMaxLength(32).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_AcademicYears_Code");
        });

        modelBuilder.Entity<Semester>(b =>
        {
            b.ToTable("Semesters");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(150).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_Semesters_Code");

            b.HasIndex(x => new { x.AcademicYearId, x.TermNumber })
                .HasDatabaseName("IX_Semesters_AcademicYearId_TermNumber");

            b.HasOne<AcademicYear>()
                .WithMany()
                .HasForeignKey(x => x.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Subject>(b =>
        {
            b.ToTable("Subjects");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_Subjects_Code");

            b.HasIndex(x => x.FacultyId)
                .HasDatabaseName("IX_Subjects_FacultyId");
        });

        modelBuilder.Entity<CourseOffering>(b =>
        {
            b.ToTable("CourseOfferings");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Code).HasMaxLength(80).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.OpenedBy).HasMaxLength(256);
            b.Property(x => x.Notes).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_CourseOfferings_Code");

            // FR-ACA-002: One Course Offering per (Semester, Subject, Class)
            b.HasIndex(x => new { x.SemesterId, x.SubjectId, x.ClassId })
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_CourseOfferings_Semester_Subject_Class");

            b.HasIndex(x => new { x.Status, x.SemesterId })
                .HasDatabaseName("IX_CourseOfferings_Status_SemesterId");

            b.HasOne<Semester>()
                .WithMany()
                .HasForeignKey(x => x.SemesterId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<Subject>()
                .WithMany()
                .HasForeignKey(x => x.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CourseOfferingLecturer>(b =>
        {
            b.ToTable("CourseOfferingLecturers");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Role).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.AssignedBy).HasMaxLength(256).IsRequired();
            b.Property(x => x.RemovedBy).HasMaxLength(256);
            b.Property(x => x.RemoveReason).HasMaxLength(500);

            // FR-ACA-003: SQL Server filtered unique index guaranteeing at most ONE active Main Lecturer per CourseOffering!
            b.HasIndex(x => x.CourseOfferingId)
                .IsUnique()
                .HasFilter("[Role] = 'Main' AND [IsActive] = 1")
                .HasDatabaseName("UX_CourseOfferingLecturers_SingleMain");

            // Prevents assigning the same lecturer twice to the same CourseOffering concurrently
            b.HasIndex(x => new { x.CourseOfferingId, x.LecturerId })
                .IsUnique()
                .HasFilter("[IsActive] = 1")
                .HasDatabaseName("UX_CourseOfferingLecturers_ActivePair");

            b.HasIndex(x => new { x.LecturerId, x.IsActive })
                .HasDatabaseName("IX_CourseOfferingLecturers_LecturerId_IsActive");
        });

        modelBuilder.Entity<CourseOfferingStudent>(b =>
        {
            b.ToTable("CourseOfferingStudents");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.SnapshotStudentCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.SnapshotStudentFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SnapshotGivenName).HasMaxLength(80).IsRequired();
            b.Property(x => x.SnapshotFamilyMiddleName).HasMaxLength(160).IsRequired();
            b.Property(x => x.SnapshotClassCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.EnrollmentStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CompletionStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.AddedBy).HasMaxLength(256).IsRequired();
            b.Property(x => x.RemovedBy).HasMaxLength(256);
            b.Property(x => x.LastChangeReason).HasMaxLength(500);

            b.HasIndex(x => new { x.CourseOfferingId, x.StudentId })
                .IsUnique()
                .HasDatabaseName("UX_CourseOfferingStudents_Course_Student");

            b.HasIndex(x => new { x.CourseOfferingId, x.EnrollmentStatus, x.RosterOrderNumber })
                .HasDatabaseName("IX_CourseOfferingStudents_Course_ActiveOrder");

            b.HasIndex(x => new { x.StudentId, x.EnrollmentStatus })
                .HasDatabaseName("IX_CourseOfferingStudents_StudentId_Status");
        });

        modelBuilder.Entity<CourseOfferingRosterHistory>(b =>
        {
            b.ToTable("CourseOfferingRosterHistories");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.ActionType).HasConversion<string>().HasMaxLength(40).IsRequired();
            b.Property(x => x.ContentSummary).HasMaxLength(600).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500);
            b.Property(x => x.PerformedBy).HasMaxLength(256).IsRequired();

            b.HasIndex(x => new { x.CourseOfferingId, x.PerformedAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_CourseOfferingRosterHistories_Course_PerformedAt");
        });

        // =====================================================================
        // SLICE 3A: TEACHING SCHEDULE & SCHEDULED LESSONS ([Academic])
        // =====================================================================

        modelBuilder.Entity<TeachingSchedule>(b =>
        {
            b.ToTable("TeachingSchedules");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.PublishedBy).HasMaxLength(256);
            b.Property(x => x.Notes).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => x.CourseOfferingId)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_TeachingSchedules_CourseOfferingId");

            b.HasIndex(x => new { x.SemesterId, x.ClassId })
                .HasDatabaseName("IX_TeachingSchedules_SemesterId_ClassId");

            b.HasOne<CourseOffering>()
                .WithMany()
                .HasForeignKey(x => x.CourseOfferingId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<Semester>()
                .WithMany()
                .HasForeignKey(x => x.SemesterId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ScheduledLesson>(b =>
        {
            b.ToTable("ScheduledLessons");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);
            b.Ignore(x => x.IsEffectiveSlot);

            b.Property(x => x.LessonKind).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.RoomOrLocationName).HasMaxLength(200).IsRequired();
            b.Property(x => x.NormalizedLocationKey).HasMaxLength(80);
            b.Property(x => x.PlannedContent).HasMaxLength(1000).IsRequired();
            b.Property(x => x.AssignmentOverrideReason).HasMaxLength(500);
            b.Property(x => x.CancellationOrChangeReason).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => new { x.CourseOfferingId, x.LessonDate, x.StartPeriod })
                .HasDatabaseName("IX_ScheduledLessons_Course_Date_Start");

            b.HasIndex(x => new { x.ClassId, x.LessonDate, x.StartPeriod, x.EndPeriod })
                .HasDatabaseName("IX_ScheduledLessons_Class_Date_Period");

            b.HasIndex(x => new { x.NormalizedLocationKey, x.LessonDate, x.StartPeriod, x.EndPeriod })
                .HasFilter("[NormalizedLocationKey] IS NOT NULL AND [IsDeleted] = 0")
                .HasDatabaseName("IX_ScheduledLessons_Room_Date_Period");

            b.HasIndex(x => new { x.MainLecturerId, x.LessonDate })
                .HasDatabaseName("IX_ScheduledLessons_MainLecturer_Date");

            b.HasOne<TeachingSchedule>()
                .WithMany()
                .HasForeignKey(x => x.TeachingScheduleId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<CourseOffering>()
                .WithMany()
                .HasForeignKey(x => x.CourseOfferingId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<ScheduledLesson>()
                .WithMany()
                .HasForeignKey(x => x.ReferenceScheduledLessonId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ScheduledLessonLecturer>(b =>
        {
            b.ToTable("ScheduledLessonLecturers");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Role).HasConversion<string>().HasMaxLength(24).IsRequired();

            b.HasIndex(x => x.ScheduledLessonId)
                .IsUnique()
                .HasFilter("[Role] = 'Main'")
                .HasDatabaseName("UX_ScheduledLessonLecturers_SingleMain");

            b.HasIndex(x => new { x.ScheduledLessonId, x.LecturerId })
                .IsUnique()
                .HasDatabaseName("UX_ScheduledLessonLecturers_Lesson_Lecturer");

            b.HasIndex(x => x.LecturerId)
                .HasDatabaseName("IX_ScheduledLessonLecturers_LecturerId");
        });

        modelBuilder.Entity<ScheduleChangeHistory>(b =>
        {
            b.ToTable("ScheduleChangeHistories");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.ChangeType).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            b.Property(x => x.AffectedClassCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.ChangedBy).HasMaxLength(256).IsRequired();

            b.HasIndex(x => new { x.CourseOfferingId, x.ChangedAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_ScheduleChangeHistories_Course_ChangedAt");

            b.HasIndex(x => new { x.ScheduledLessonId, x.ChangedAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_ScheduleChangeHistories_Lesson_ChangedAt");
        });

        // =====================================================================
        // SLICE 3B: ACTUAL LESSONS, ELECTRONIC CLASS JOURNALS & ATTENDANCE ([Academic])
        // =====================================================================

        modelBuilder.Entity<ActualLesson>(b =>
        {
            b.ToTable("ActualLessons");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.OriginType).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.SubstituteOrAdHocReason).HasMaxLength(500);
            b.Property(x => x.ActualRoomOrLocationName).HasMaxLength(200).IsRequired();
            b.Property(x => x.NormalizedActualLocationKey).HasMaxLength(80);
            b.Property(x => x.DiscrepancySummary).HasMaxLength(1000);
            b.Property(x => x.PeriodVarianceExplanation).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            // At most one active ActualLesson may be bound to a specific ScheduledLesson slot
            b.HasIndex(x => x.ScheduledLessonId)
                .IsUnique()
                .HasFilter("[ScheduledLessonId] IS NOT NULL AND [IsDeleted] = 0")
                .HasDatabaseName("UX_ActualLessons_ScheduledLessonId_Active");

            b.HasIndex(x => new { x.CourseOfferingId, x.ActualDate, x.ActualStartPeriod })
                .HasDatabaseName("IX_ActualLessons_Course_ActualDate");

            b.HasIndex(x => new { x.TaughtByLecturerId, x.ActualDate })
                .HasDatabaseName("IX_ActualLessons_TaughtByLecturer_Date");

            b.HasOne<CourseOffering>()
                .WithMany()
                .HasForeignKey(x => x.CourseOfferingId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<ScheduledLesson>()
                .WithMany()
                .HasForeignKey(x => x.ScheduledLessonId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ActualLessonLecturer>(b =>
        {
            b.ToTable("ActualLessonLecturers");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Role).HasConversion<string>().HasMaxLength(24).IsRequired();

            b.HasIndex(x => x.ActualLessonId)
                .IsUnique()
                .HasFilter("[Role] = 'Main'")
                .HasDatabaseName("UX_ActualLessonLecturers_SingleMain");

            b.HasIndex(x => new { x.ActualLessonId, x.LecturerId })
                .IsUnique()
                .HasDatabaseName("UX_ActualLessonLecturers_Lesson_Lecturer");

            b.HasIndex(x => x.LecturerId)
                .HasDatabaseName("IX_ActualLessonLecturers_LecturerId");
        });

        modelBuilder.Entity<ElectronicClassJournal>(b =>
        {
            b.ToTable("ElectronicClassJournals");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);
            b.Ignore(x => x.IsOfficiallyConfirmed);
            b.Ignore(x => x.IsEditable);

            b.Property(x => x.LessonContent).HasMaxLength(2000).IsRequired();
            b.Property(x => x.ContentCompletionStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.ContentAdjustmentOrIncompleteReason).HasMaxLength(500);
            b.Property(x => x.LearningAndDisciplineRemarks).HasMaxLength(1000);
            b.Property(x => x.GeneralNotes).HasMaxLength(1000);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.LecturerConfirmedBy).HasMaxLength(256);
            b.Property(x => x.ClassManagerVerifiedBy).HasMaxLength(256);
            b.Property(x => x.ClassManagerVerificationNote).HasMaxLength(500);
            b.Property(x => x.LastReopenedBy).HasMaxLength(256);
            b.Property(x => x.LastReopenReason).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => x.ActualLessonId)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_ElectronicClassJournals_ActualLessonId");

            b.HasIndex(x => new { x.CourseOfferingId, x.Status })
                .HasDatabaseName("IX_ElectronicClassJournals_Course_Status");

            b.HasIndex(x => new { x.ClassId, x.Status })
                .HasDatabaseName("IX_ElectronicClassJournals_Class_Status");

            b.HasOne<ActualLesson>()
                .WithMany()
                .HasForeignKey(x => x.ActualLessonId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<CourseOffering>()
                .WithMany()
                .HasForeignKey(x => x.CourseOfferingId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AttendanceRecord>(b =>
        {
            b.ToTable("AttendanceRecords");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);
            b.Ignore(x => x.TotalAbsentPeriods);

            b.Property(x => x.SnapshotStudentCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.SnapshotStudentFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SnapshotClassCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.AbsenceReasonOrNote).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasIndex(x => new { x.ElectronicClassJournalId, x.StudentId })
                .IsUnique()
                .HasDatabaseName("UX_AttendanceRecords_Journal_Student");

            b.HasIndex(x => new { x.CourseOfferingId, x.StudentId })
                .HasDatabaseName("IX_AttendanceRecords_Course_Student");

            b.HasIndex(x => x.ActualLessonId)
                .HasDatabaseName("IX_AttendanceRecords_ActualLessonId");
        });

        modelBuilder.Entity<ClassJournalVersionSnapshot>(b =>
        {
            b.ToTable("ClassJournalVersionSnapshots");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.SnapshotStage).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.SnapshotPayloadJson).IsRequired();
            b.Property(x => x.CapturedBy).HasMaxLength(256).IsRequired();

            b.HasIndex(x => new { x.ElectronicClassJournalId, x.VersionNumber, x.SnapshotStage })
                .IsUnique()
                .HasDatabaseName("UX_ClassJournalVersionSnapshots_Journal_Version_Stage");

            b.HasIndex(x => new { x.CourseOfferingId, x.CapturedAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_ClassJournalVersionSnapshots_Course_CapturedAt");
        });

        modelBuilder.Entity<ClassJournalConfirmationEvent>(b =>
        {
            b.ToTable("ClassJournalConfirmationEvents");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.EventType).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(32);
            b.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.ReasonOrNote).HasMaxLength(500);
            b.Property(x => x.ActorUserName).HasMaxLength(256).IsRequired();

            b.HasIndex(x => new { x.ElectronicClassJournalId, x.OccurredAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_ClassJournalConfirmationEvents_Journal_OccurredAt");
        });

        // =====================================================================
        // SLICE 3C: STUDENT COURSE ATTENDANCE SUMMARIES ([Academic])
        // =====================================================================

        modelBuilder.Entity<StudentCourseAttendanceSummary>(b =>
        {
            b.ToTable("StudentCourseAttendanceSummaries");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);
            b.Ignore(x => x.MaxAllowedAbsentPeriods);
            b.Ignore(x => x.RemainingAllowedAbsentPeriods);

            b.Property(x => x.SnapshotStudentCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.SnapshotStudentFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SnapshotClassCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.EnrollmentStatus).HasConversion<string>().HasMaxLength(24).IsRequired();

            b.Property(x => x.AttendanceRate).HasPrecision(6, 4);
            b.Property(x => x.MaxAllowedAbsenceRate).HasPrecision(6, 4);

            b.Property(x => x.EligibilityResult).HasConversion<string>().HasMaxLength(40).IsRequired();
            b.Property(x => x.WarningLevel).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.ReasonCode).HasMaxLength(64);
            b.Property(x => x.ReasonSummary).HasMaxLength(1000).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasIndex(x => new { x.CourseOfferingId, x.StudentId })
                .IsUnique()
                .HasDatabaseName("UX_StudentCourseAttendanceSummaries_Course_Student");

            b.HasIndex(x => new { x.CourseOfferingId, x.EnrollmentStatus, x.RosterOrderNumber })
                .HasDatabaseName("IX_StudentCourseAttendanceSummaries_Course_Enrollment_Order");

            b.HasIndex(x => new { x.ClassId, x.EnrollmentStatus, x.EligibilityResult })
                .HasDatabaseName("IX_StudentCourseAttendanceSummaries_Class_Eligibility");

            b.HasIndex(x => new { x.StudentId, x.EnrollmentStatus })
                .HasDatabaseName("IX_StudentCourseAttendanceSummaries_Student_Enrollment");
        });

        // =====================================================================
        // SLICE 3D: EXAM ELIGIBILITY REVIEWS & IMMUTABLE APPROVAL SNAPSHOTS ([Academic])
        // =====================================================================

        modelBuilder.Entity<ExamEligibilityApprovalRecord>(b =>
        {
            b.ToTable("ExamEligibilityApprovalRecords");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);
            b.Ignore(x => x.IsEditableDraftOrReturned);
            b.Ignore(x => x.IsImmutableApprovedOrSuperseded);

            b.Property(x => x.Code).HasMaxLength(100).IsRequired();
            b.Property(x => x.ReevaluationReason).HasMaxLength(500);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();

            b.Property(x => x.MaxAllowedAbsenceRate).HasPrecision(6, 4);
            b.Property(x => x.MinRequiredBp).HasPrecision(4, 2);

            b.Property(x => x.PreparedByFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SubmittedByFullName).HasMaxLength(200);
            b.Property(x => x.SubmissionNote).HasMaxLength(500);
            b.Property(x => x.ReturnedByFullName).HasMaxLength(200);
            b.Property(x => x.ReturnReason).HasMaxLength(500);
            b.Property(x => x.ApprovedByFullName).HasMaxLength(200);
            b.Property(x => x.ApprovalNotes).HasMaxLength(500);

            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_ExamEligibilityApprovalRecords_Code");

            b.HasIndex(x => new { x.CourseOfferingId, x.VersionNumber })
                .IsUnique()
                .HasDatabaseName("UX_ExamEligibilityApprovalRecords_Course_Version");

            // Prevents 2 concurrent active Draft / PendingApproval / Returned reviews for the same CourseOffering
            b.HasIndex(x => x.CourseOfferingId)
                .IsUnique()
                .HasFilter("[Status] IN ('Draft', 'PendingApproval', 'Returned') AND [IsDeleted] = 0")
                .HasDatabaseName("UX_ExamEligibilityApprovalRecords_SingleOpenDraftOrPending");

            b.HasIndex(x => new { x.ClassId, x.Status })
                .HasDatabaseName("IX_ExamEligibilityApprovalRecords_Class_Status");

            b.HasIndex(x => new { x.SemesterId, x.Status })
                .HasDatabaseName("IX_ExamEligibilityApprovalRecords_Semester_Status");

            b.HasOne<CourseOffering>()
                .WithMany()
                .HasForeignKey(x => x.CourseOfferingId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<ExamEligibilityApprovalRecord>()
                .WithMany()
                .HasForeignKey(x => x.PreviousApprovalRecordId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamEligibilityAssessment>(b =>
        {
            b.ToTable("ExamEligibilityAssessments");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.SnapshotStudentCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.SnapshotStudentFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SnapshotClassCode).HasMaxLength(40).IsRequired();

            b.Property(x => x.Classification).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.StudentStatusAtEvaluation).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.AttendanceRate).HasPrecision(6, 4);
            b.Property(x => x.AttendanceEligibilityResult).HasConversion<string>().HasMaxLength(40).IsRequired();
            b.Property(x => x.ComponentGradeBp).HasPrecision(4, 2);

            b.Property(x => x.ReasonCodesJson).HasMaxLength(500).IsRequired();
            b.Property(x => x.ReasonDisplaySummary).HasMaxLength(1000).IsRequired();
            b.Property(x => x.ReviewerComparisonNote).HasMaxLength(500);

            b.HasIndex(x => new { x.ApprovalRecordId, x.StudentId })
                .IsUnique()
                .HasDatabaseName("UX_ExamEligibilityAssessments_Record_Student");

            b.HasIndex(x => new { x.ApprovalRecordId, x.Classification, x.RosterOrderNumber })
                .HasDatabaseName("IX_ExamEligibilityAssessments_Record_Classification");

            b.HasOne<ExamEligibilityApprovalRecord>()
                .WithMany()
                .HasForeignKey(x => x.ApprovalRecordId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<CourseOffering>()
                .WithMany()
                .HasForeignKey(x => x.CourseOfferingId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamEligibilityWorkflowHistory>(b =>
        {
            b.ToTable("ExamEligibilityWorkflowHistories");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.ActionType).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.FromStatus).HasConversion<string>().HasMaxLength(24);
            b.Property(x => x.ToStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.ActorUserName).HasMaxLength(256).IsRequired();
            b.Property(x => x.ActorFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.ReasonOrNote).HasMaxLength(500);

            b.HasIndex(x => new { x.ApprovalRecordId, x.OccurredAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_ExamEligibilityWorkflowHistories_Record_OccurredAt");

            b.HasOne<ExamEligibilityApprovalRecord>()
                .WithMany()
                .HasForeignKey(x => x.ApprovalRecordId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ApprovalSnapshot>(b =>
        {
            b.ToTable("ApprovalSnapshots");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.DocumentCode).HasMaxLength(100).IsRequired();
            b.Property(x => x.InstitutionName).HasMaxLength(250).IsRequired();
            b.Property(x => x.AcademicYearCode).HasMaxLength(32).IsRequired();
            b.Property(x => x.AcademicYearName).HasMaxLength(150).IsRequired();
            b.Property(x => x.SemesterCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.SemesterName).HasMaxLength(150).IsRequired();
            b.Property(x => x.FacultyCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.FacultyName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SubjectCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.SubjectName).HasMaxLength(200).IsRequired();
            b.Property(x => x.CourseOfferingCode).HasMaxLength(80).IsRequired();
            b.Property(x => x.ClassCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.ClassName).HasMaxLength(200).IsRequired();
            b.Property(x => x.ClassType).HasConversion<string>().HasMaxLength(24).IsRequired();

            b.Property(x => x.MaxAllowedAbsenceRate).HasPrecision(6, 4);
            b.Property(x => x.MinRequiredBp).HasPrecision(4, 2);
            b.Property(x => x.AdditionalRulesSnapshotJson).IsRequired();

            b.Property(x => x.PreparedByFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.ApprovedByFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.ApprovalNotes).HasMaxLength(500);
            b.Property(x => x.FullDocumentSnapshotJson).IsRequired();
            b.Property(x => x.IntegrityHashSha256).HasMaxLength(64).IsFixedLength().IsRequired();

            b.HasIndex(x => x.ApprovalRecordId)
                .IsUnique()
                .HasDatabaseName("UX_ApprovalSnapshots_ApprovalRecordId");

            b.HasIndex(x => new { x.CourseOfferingId, x.VersionNumber })
                .IsUnique()
                .HasDatabaseName("UX_ApprovalSnapshots_Course_Version");

            b.HasIndex(x => new { x.CourseOfferingId, x.ApprovedAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_ApprovalSnapshots_Course_ApprovedAt");

            b.HasOne<ExamEligibilityApprovalRecord>()
                .WithMany()
                .HasForeignKey(x => x.ApprovalRecordId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<CourseOffering>()
                .WithMany()
                .HasForeignKey(x => x.CourseOfferingId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ApprovalSnapshotStudentItem>(b =>
        {
            b.ToTable("ApprovalSnapshotStudentItems");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.StudentCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.StudentFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SnapshotClassCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.Classification).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.StudentStatus).HasConversion<string>().HasMaxLength(24).IsRequired();

            b.Property(x => x.ComponentGradeBp).HasPrecision(4, 2);
            b.Property(x => x.AttendanceRate).HasPrecision(6, 4);
            b.Property(x => x.AttendanceEligibilityResult).HasConversion<string>().HasMaxLength(40).IsRequired();

            b.Property(x => x.ReasonCodesJson).HasMaxLength(500).IsRequired();
            b.Property(x => x.ReasonSummary).HasMaxLength(1000).IsRequired();
            b.Property(x => x.ReviewerComparisonNote).HasMaxLength(500);

            b.HasIndex(x => new { x.ApprovalSnapshotId, x.StudentId })
                .IsUnique()
                .HasDatabaseName("UX_ApprovalSnapshotStudentItems_Snapshot_Student");

            b.HasIndex(x => new { x.ApprovalSnapshotId, x.Classification, x.RosterOrderNumber })
                .HasDatabaseName("IX_ApprovalSnapshotStudentItems_Snapshot_Classification");

            b.HasOne<ApprovalSnapshot>()
                .WithMany()
                .HasForeignKey(x => x.ApprovalSnapshotId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<CourseOffering>()
                .WithMany()
                .HasForeignKey(x => x.CourseOfferingId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
