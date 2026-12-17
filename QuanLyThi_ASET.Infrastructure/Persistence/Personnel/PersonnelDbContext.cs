using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

/// <summary>
/// Bounded DbContext for the Personnel & Student Organization schema ([Personnel]) (ADR-009).
/// Owns Faculties, Staff, Lecturers, Classes (PLATOON/CUSTOM), Students, StudentStatusHistories,
/// ClassMemberships, and HomeroomAssignments.
/// </summary>
public sealed class PersonnelDbContext(
    DbContextOptions<PersonnelDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Personnel;

    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<Lecturer> Lecturers => Set<Lecturer>();
    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentStatusHistory> StudentStatusHistories => Set<StudentStatusHistory>();
    public DbSet<ClassMembership> ClassMemberships => Set<ClassMembership>();
    public DbSet<HomeroomAssignment> HomeroomAssignments => Set<HomeroomAssignment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Faculty>(b =>
        {
            b.ToTable("Faculties");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Code).HasMaxLength(32).IsRequired();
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
                .HasDatabaseName("UX_Faculties_Code");
        });

        modelBuilder.Entity<Staff>(b =>
        {
            b.ToTable("Staff");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.StaffCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.GivenName).HasMaxLength(80).IsRequired();
            b.Property(x => x.FamilyAndMiddleName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Gender).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(x => x.Email).HasMaxLength(256);
            b.Property(x => x.PhoneNumber).HasMaxLength(32);
            b.Property(x => x.UnitName).HasMaxLength(200).IsRequired();
            b.Property(x => x.PositionTitle).HasMaxLength(150);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => x.StaffCode)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_Staff_StaffCode");

            b.HasIndex(x => x.UserId)
                .IsUnique()
                .HasFilter("[UserId] IS NOT NULL AND [IsDeleted] = 0")
                .HasDatabaseName("UX_Staff_UserId");

            b.HasOne<Faculty>()
                .WithMany()
                .HasForeignKey(x => x.FacultyId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Lecturer>(b =>
        {
            b.ToTable("Lecturers");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.AcademicTitle).HasMaxLength(100);
            b.Property(x => x.Specialization).HasMaxLength(200);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            // 1-1 Staff -> Lecturer
            b.HasIndex(x => x.StaffId)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_Lecturers_StaffId");

            b.HasIndex(x => x.FacultyId)
                .HasDatabaseName("IX_Lecturers_FacultyId");

            b.HasOne<Staff>()
                .WithMany()
                .HasForeignKey(x => x.StaffId)
                .OnDelete(DeleteBehavior.Restrict);

            // FR-DATA-004: Every lecturer belongs to EXACTLY ONE Faculty
            b.HasOne<Faculty>()
                .WithMany()
                .HasForeignKey(x => x.FacultyId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SchoolClass>(b =>
        {
            b.ToTable("Classes");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(200).IsRequired();
            b.Property(x => x.Type).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CohortName).HasMaxLength(64);
            b.Property(x => x.Description).HasMaxLength(500);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_Classes_Code");

            b.HasIndex(x => new { x.Type, x.IsActive })
                .HasDatabaseName("IX_Classes_Type_IsActive");
        });

        modelBuilder.Entity<Student>(b =>
        {
            b.ToTable("Students");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.StudentCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.GivenName).HasMaxLength(80).IsRequired();
            b.Property(x => x.FamilyAndMiddleName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Gender).HasConversion<string>().HasMaxLength(16).IsRequired();
            b.Property(x => x.Hometown).HasMaxLength(250).IsRequired();
            b.Property(x => x.PhoneNumber).HasMaxLength(32);
            b.Property(x => x.Email).HasMaxLength(256);
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            b.HasQueryFilter(x => !x.IsDeleted);

            b.HasIndex(x => x.StudentCode)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_Students_StudentCode");

            b.HasIndex(x => x.UserId)
                .IsUnique()
                .HasFilter("[UserId] IS NOT NULL AND [IsDeleted] = 0")
                .HasDatabaseName("UX_Students_UserId");

            b.HasIndex(x => new { x.CurrentPlatoonClassId, x.Status })
                .HasDatabaseName("IX_Students_CurrentPlatoon_Status");

            // Vietnamese sort key + StudentCode tie-breaker index (ADR-013)
            b.HasIndex(x => new { x.GivenName, x.FamilyAndMiddleName, x.StudentCode })
                .HasDatabaseName("IX_Students_VietnameseNameSort");

            b.HasOne<SchoolClass>()
                .WithMany()
                .HasForeignKey(x => x.CurrentPlatoonClassId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StudentStatusHistory>(b =>
        {
            b.ToTable("StudentStatusHistories");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.PreviousStatus).HasConversion<string>().HasMaxLength(24);
            b.Property(x => x.NewStatus).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            b.Property(x => x.ChangedBy).HasMaxLength(256).IsRequired();

            b.HasIndex(x => new { x.StudentId, x.ChangedAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_StudentStatusHistories_StudentId_ChangedAt");
        });

        modelBuilder.Entity<ClassMembership>(b =>
        {
            b.ToTable("ClassMemberships");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.ClassType).HasConversion<string>().HasMaxLength(24).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(256).IsRequired();
            b.Property(x => x.EndedBy).HasMaxLength(256);
            b.Property(x => x.Reason).HasMaxLength(500);
            b.Property(x => x.EndReason).HasMaxLength(500);

            // FR-DATA-006: SQL Server filtered unique index guaranteeing at most ONE active PLATOON per student!
            b.HasIndex(x => x.StudentId)
                .IsUnique()
                .HasFilter("[ClassType] = 'Platoon' AND [EndDate] IS NULL")
                .HasDatabaseName("UX_ClassMemberships_Student_ActivePlatoon");

            // Prevents duplicate active membership of the same student in the exact same class
            b.HasIndex(x => new { x.StudentId, x.ClassId })
                .IsUnique()
                .HasFilter("[EndDate] IS NULL")
                .HasDatabaseName("UX_ClassMemberships_Student_Class_Active");

            b.HasIndex(x => new { x.ClassId, x.EndDate })
                .HasDatabaseName("IX_ClassMemberships_ClassId_EndDate");
        });

        modelBuilder.Entity<HomeroomAssignment>(b =>
        {
            b.ToTable("HomeroomAssignments");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.AssignedBy).HasMaxLength(256).IsRequired();
            b.Property(x => x.EndedBy).HasMaxLength(256);
            b.Property(x => x.Reason).HasMaxLength(500);
            b.Property(x => x.EndReason).HasMaxLength(500);

            // FR-DATA-008: SQL Server filtered unique index guaranteeing at most ONE active Homeroom Teacher per class!
            b.HasIndex(x => x.ClassId)
                .IsUnique()
                .HasFilter("[EndAt] IS NULL")
                .HasDatabaseName("UX_HomeroomAssignments_Class_Active");

            b.HasIndex(x => new { x.StaffId, x.EndAt })
                .HasDatabaseName("IX_HomeroomAssignments_StaffId_EndAt");
        });
    }
}
