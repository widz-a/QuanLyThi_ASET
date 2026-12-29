using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Grade;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Grade;

/// <summary>
/// Bounded DbContext for the Grade &amp; Appeal Management schema ([Grade]) (ADR-002, ADR-009, ADR-012).
/// Slice 4 populates GradeSheets, GradeEntries, GradeChangeHistories, GradeCorrectionRequests, and GradeCorrectionRequestItems.
/// </summary>
public sealed class GradeDbContext(
    DbContextOptions<GradeDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Grade;

    public DbSet<GradeSheet> GradeSheets => Set<GradeSheet>();
    public DbSet<GradeEntry> GradeEntries => Set<GradeEntry>();
    public DbSet<GradeChangeHistory> GradeChangeHistories => Set<GradeChangeHistory>();
    public DbSet<GradeCorrectionRequest> GradeCorrectionRequests => Set<GradeCorrectionRequest>();
    public DbSet<GradeCorrectionRequestItem> GradeCorrectionRequestItems => Set<GradeCorrectionRequestItem>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceImmutableGradeChangeHistories();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceImmutableGradeChangeHistories();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnforceImmutableGradeChangeHistories()
    {
        foreach (var entry in ChangeTracker.Entries<GradeChangeHistory>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new DomainException(
                    "GRADE_HISTORY_IMMUTABLE",
                    "Nhật ký lịch sử thay đổi điểm là hồ sơ kiểm toán bất biến, tuyệt đối không được phép chỉnh sửa hoặc xóa (SRS FR-GR-006, Mục 4 #7 & #10).");
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<GradeSheet>(b =>
        {
            b.ToTable("GradeSheets");
            b.HasKey(x => x.Id);

            b.Property(x => x.Code).HasMaxLength(100).IsRequired();
            b.Property(x => x.ComponentStatus).HasConversion<string>().HasMaxLength(40).IsRequired();

            b.Property(x => x.LastSubmittedByFullName).HasMaxLength(200);
            b.Property(x => x.SubmissionNote).HasMaxLength(500);
            b.Property(x => x.LastReturnedByFullName).HasMaxLength(200);
            b.Property(x => x.ReturnReason).HasMaxLength(500);
            b.Property(x => x.FacultyConfirmedByFullName).HasMaxLength(200);
            b.Property(x => x.FacultyConfirmationNote).HasMaxLength(500);

            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.DeletedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_GradeSheets_Code");

            b.HasIndex(x => x.CourseOfferingId)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_GradeSheets_CourseOfferingId");

            b.HasIndex(x => new { x.SemesterId, x.ComponentStatus })
                .HasDatabaseName("IX_GradeSheets_Semester_Status");

            b.HasIndex(x => new { x.FacultyId, x.ComponentStatus })
                .HasDatabaseName("IX_GradeSheets_Faculty_Status");
        });

        modelBuilder.Entity<GradeEntry>(b =>
        {
            b.ToTable("GradeEntries");
            b.HasKey(x => x.Id);

            b.Property(x => x.SnapshotStudentCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.SnapshotStudentFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.SnapshotClassCode).HasMaxLength(40).IsRequired();

            b.Property(x => x.RegularScore).HasPrecision(4, 2);
            b.Property(x => x.PracticeScore).HasPrecision(4, 2);
            b.Property(x => x.MidtermScore).HasPrecision(4, 2);
            b.Property(x => x.RoundedBp).HasPrecision(4, 2);

            b.Property(x => x.EntryNote).HasMaxLength(300);
            b.Property(x => x.LastEnteredByFullName).HasMaxLength(200);

            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();

            b.HasOne<GradeSheet>()
                .WithMany()
                .HasForeignKey(x => x.GradeSheetId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.GradeSheetId, x.StudentId })
                .IsUnique()
                .HasDatabaseName("UX_GradeEntries_Sheet_Student");

            b.HasIndex(x => new { x.CourseOfferingId, x.IsFacultyConfirmed, x.IsActiveInRoster })
                .HasDatabaseName("IX_GradeEntries_Course_Confirmed_Active");

            b.HasIndex(x => new { x.StudentId, x.IsFacultyConfirmed })
                .HasDatabaseName("IX_GradeEntries_Student_Confirmed");
        });

        modelBuilder.Entity<GradeChangeHistory>(b =>
        {
            b.ToTable("GradeChangeHistories");
            b.HasKey(x => x.Id);

            b.Property(x => x.SnapshotStudentCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.SnapshotStudentFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.ComponentType).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.OldScore).HasPrecision(4, 2);
            b.Property(x => x.NewScore).HasPrecision(4, 2);

            b.Property(x => x.ChangedByUserName).HasMaxLength(256).IsRequired();
            b.Property(x => x.ChangedByFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500);

            b.HasOne<GradeSheet>()
                .WithMany()
                .HasForeignKey(x => x.GradeSheetId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<GradeEntry>()
                .WithMany()
                .HasForeignKey(x => x.GradeEntryId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.GradeSheetId, x.ChangedAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_GradeChangeHistories_Sheet_ChangedAt");

            b.HasIndex(x => new { x.GradeEntryId, x.ChangedAt })
                .IsDescending(false, true)
                .HasDatabaseName("IX_GradeChangeHistories_Entry_ChangedAt");
        });

        modelBuilder.Entity<GradeCorrectionRequest>(b =>
        {
            b.ToTable("GradeCorrectionRequests");
            b.HasKey(x => x.Id);

            b.Property(x => x.Code).HasMaxLength(100).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
            b.Property(x => x.RequestedByFullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.RequestReason).HasMaxLength(500).IsRequired();

            b.Property(x => x.FacultyReviewedByFullName).HasMaxLength(200);
            b.Property(x => x.FacultyReviewNote).HasMaxLength(500);
            b.Property(x => x.QldtProcessedByFullName).HasMaxLength(200);
            b.Property(x => x.QldtDecisionNote).HasMaxLength(500);
            b.Property(x => x.ResubmittedByFullName).HasMaxLength(200);
            b.Property(x => x.ResubmissionNote).HasMaxLength(500);
            b.Property(x => x.CompletedByFullName).HasMaxLength(200);

            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();

            b.HasOne<GradeSheet>()
                .WithMany()
                .HasForeignKey(x => x.GradeSheetId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasDatabaseName("UX_GradeCorrectionRequests_Code");

            b.HasIndex(x => x.GradeSheetId)
                .IsUnique()
                .HasFilter("[Status] IN ('PendingFacultyReview', 'PendingQldtReopen', 'ReopenedForLecturerEdit', 'ResubmittedToFaculty')")
                .HasDatabaseName("UX_GradeCorrectionRequests_SingleOpenPerSheet");

            b.HasIndex(x => new { x.FacultyId, x.Status, x.RequestedAt })
                .IsDescending(false, false, true)
                .HasDatabaseName("IX_GradeCorrectionRequests_Faculty_Status");
        });

        modelBuilder.Entity<GradeCorrectionRequestItem>(b =>
        {
            b.ToTable("GradeCorrectionRequestItems");
            b.HasKey(x => x.Id);

            b.Property(x => x.SnapshotStudentCode).HasMaxLength(50).IsRequired();
            b.Property(x => x.SnapshotStudentFullName).HasMaxLength(200).IsRequired();

            b.Property(x => x.CurrentRegularScore).HasPrecision(4, 2);
            b.Property(x => x.CurrentPracticeScore).HasPrecision(4, 2);
            b.Property(x => x.CurrentMidtermScore).HasPrecision(4, 2);
            b.Property(x => x.CurrentRoundedBp).HasPrecision(4, 2);

            b.Property(x => x.ProposedRegularScore).HasPrecision(4, 2);
            b.Property(x => x.ProposedPracticeScore).HasPrecision(4, 2);
            b.Property(x => x.ProposedMidtermScore).HasPrecision(4, 2);
            b.Property(x => x.ItemReason).HasMaxLength(300);

            b.HasOne<GradeCorrectionRequest>()
                .WithMany()
                .HasForeignKey(x => x.GradeCorrectionRequestId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<GradeEntry>()
                .WithMany()
                .HasForeignKey(x => x.GradeEntryId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.GradeCorrectionRequestId, x.GradeEntryId })
                .IsUnique()
                .HasDatabaseName("UX_GradeCorrectionRequestItems_Request_Entry");
        });
    }
}
