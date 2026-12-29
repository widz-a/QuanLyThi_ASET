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
    }
}
