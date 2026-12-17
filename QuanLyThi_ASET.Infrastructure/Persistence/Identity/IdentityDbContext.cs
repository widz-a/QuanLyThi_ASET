using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Infrastructure.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;
using AspNetIdentityDbContext = Microsoft.AspNetCore.Identity.EntityFrameworkCore.IdentityDbContext<
    QuanLyThi_ASET.Infrastructure.Identity.ApplicationUser,
    QuanLyThi_ASET.Infrastructure.Identity.ApplicationRole,
    System.Guid,
    Microsoft.AspNetCore.Identity.IdentityUserClaim<System.Guid>,
    Microsoft.AspNetCore.Identity.IdentityUserRole<System.Guid>,
    Microsoft.AspNetCore.Identity.IdentityUserLogin<System.Guid>,
    Microsoft.AspNetCore.Identity.IdentityRoleClaim<System.Guid>,
    Microsoft.AspNetCore.Identity.IdentityUserToken<System.Guid>>;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Identity;

/// <summary>
/// Bounded DbContext for the Identity & Authorization schema ([Identity]) (ADR-004, ADR-009).
/// Combines ASP.NET Core Identity authentication stores with custom RBAC Permissions, RolePermissions,
/// UserDataScopes, and revocable UserSessions.
/// </summary>
public sealed class IdentityDbContext : AspNetIdentityDbContext, IBoundedDbContext
{
    public string SchemaName => DatabaseSchemas.Identity;
    public DbContext AsDbContext => this;

    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserDataScope> UserDataScopes => Set<UserDataScope>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();

    public IdentityDbContext(
        DbContextOptions<IdentityDbContext> options,
        SharedSqlConnectionHolder? connectionHolder = null)
        : base(options)
    {
        connectionHolder?.RegisterContext(this);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyAppException(innerException: ex);
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema(SchemaName);

        // Clean table names inside [Identity] schema
        builder.Entity<ApplicationUser>(b =>
        {
            b.ToTable("Users");
            b.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            b.Property(x => x.Category).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            b.Property(x => x.OrganizationCode).HasMaxLength(64);
            b.Property(x => x.UnitOrClassCode).HasMaxLength(64);
            b.Property(x => x.UnitOrClassName).HasMaxLength(200);
            b.Property(x => x.PositionTitle).HasMaxLength(150);
            b.Property(x => x.CreatedBy).HasMaxLength(256);
            b.Property(x => x.UpdatedBy).HasMaxLength(256);
            b.Property(x => x.RowVersion).IsRowVersion();

            // Filtered unique index on NormalizedEmail so optional/null student emails are allowed while non-null emails are unique (FR-DATA-002)
            b.HasIndex(x => x.NormalizedEmail)
                .HasDatabaseName("EmailIndex")
                .IsUnique()
                .HasFilter("[NormalizedEmail] IS NOT NULL");

            b.HasIndex(x => x.OrganizationCode)
                .IsUnique()
                .HasFilter("[OrganizationCode] IS NOT NULL")
                .HasDatabaseName("UX_Users_OrganizationCode");
        });

        builder.Entity<ApplicationRole>(b =>
        {
            b.ToTable("Roles");
            b.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            b.Property(x => x.DefaultScopeSummary).HasMaxLength(500).IsRequired();
        });

        builder.Entity<IdentityUserRole<Guid>>(b => b.ToTable("UserRoles"));
        builder.Entity<IdentityUserClaim<Guid>>(b => b.ToTable("UserClaims"));
        builder.Entity<IdentityUserLogin<Guid>>(b => b.ToTable("UserLogins"));
        builder.Entity<IdentityRoleClaim<Guid>>(b => b.ToTable("RoleClaims"));
        builder.Entity<IdentityUserToken<Guid>>(b => b.ToTable("UserTokens"));

        builder.Entity<Permission>(b =>
        {
            b.ToTable("Permissions");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.Code).HasMaxLength(150).IsRequired();
            b.Property(x => x.DisplayName).HasMaxLength(250).IsRequired();
            b.Property(x => x.ModuleGroup).HasMaxLength(100).IsRequired();
            b.Property(x => x.Description).HasMaxLength(500);

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasDatabaseName("UX_Permissions_Code");
        });

        builder.Entity<RolePermission>(b =>
        {
            b.ToTable("RolePermissions");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.GrantedBy).HasMaxLength(256);

            b.HasIndex(x => new { x.RoleId, x.PermissionId })
                .IsUnique()
                .HasDatabaseName("UX_RolePermissions_RoleId_PermissionId");

            b.HasOne<ApplicationRole>()
                .WithMany()
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Restrict);

            b.HasOne<Permission>()
                .WithMany()
                .HasForeignKey(x => x.PermissionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<UserDataScope>(b =>
        {
            b.ToTable("UserDataScopes");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.ScopeType).HasConversion<string>().HasMaxLength(40).IsRequired();
            b.Property(x => x.TargetCode).HasMaxLength(64);
            b.Property(x => x.TargetDisplayName).HasMaxLength(250);
            b.Property(x => x.GrantedBy).HasMaxLength(256);
            b.Property(x => x.RevokedBy).HasMaxLength(256);
            b.Property(x => x.RevokeReason).HasMaxLength(500);

            b.HasIndex(x => new { x.UserId, x.IsActive, x.ScopeType })
                .HasDatabaseName("IX_UserDataScopes_UserId_IsActive_ScopeType");

            b.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<UserSession>(b =>
        {
            b.ToTable("UserSessions");
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DomainEvents);

            b.Property(x => x.SessionKey).HasMaxLength(80).IsRequired();
            b.Property(x => x.IpAddress).HasMaxLength(64);
            b.Property(x => x.UserAgent).HasMaxLength(400);
            b.Property(x => x.RevokedReason).HasMaxLength(300);

            b.HasIndex(x => x.SessionKey)
                .IsUnique()
                .HasDatabaseName("UX_UserSessions_SessionKey");

            b.HasIndex(x => new { x.UserId, x.RevokedAt, x.ExpiresAt })
                .HasDatabaseName("IX_UserSessions_UserId_Active");

            b.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Prevent accidental cascade deletes across [Identity] tables
        foreach (var fk in builder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}
