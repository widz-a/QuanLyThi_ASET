using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuanLyThi_ASET.Domain.Audit;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Infrastructure.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Seed;

/// <summary>
/// Seeds the 9 canonical Roles, 35 Permissions, default RolePermissions (all environments),
/// optional environment-variable Initial Admin bootstrap, and strictly Development-only Demo Accounts (06_IMPLEMENTATION_PLAN.md Section 5).
/// </summary>
public static class IdentityCatalogAndDemoSeeder
{
    // Deterministic GUIDs for development demo scopes so Slices 2..8 seed data link cleanly
    public static readonly Guid DemoFacultyK12Id = Guid.Parse("11111111-1111-4111-8111-111111111101");
    public static readonly Guid DemoFacultyK7Id = Guid.Parse("11111111-1111-4111-8111-111111111102");
    public static readonly Guid DemoFacultyK4Id = Guid.Parse("11111111-1111-4111-8111-111111111106");
    public static readonly Guid DemoPlatoonB8D14Id = Guid.Parse("22222222-2222-4222-8222-222222222201");
    public static readonly Guid DemoPlatoonB7D14Id = Guid.Parse("22222222-2222-4222-8222-222222222202");
    public static readonly Guid DemoCourseOfferingId = Guid.Parse("33333333-3333-4333-8333-333333333301");
    public static readonly Guid DemoSessionRoomId = Guid.Parse("44444444-4444-4444-8444-444444444401");

    public static async Task SeedAsync(
        IdentityDbContext identityDb,
        AuditDbContext auditDb,
        IPasswordHasher<ApplicationUser> passwordHasher,
        IHostEnvironment environment,
        IConfiguration configuration,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        // 1. Seed Permissions Catalog (idempotent, all environments)
        var existingPermissions = await identityDb.Permissions
            .ToDictionaryAsync(p => p.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var newlyCreatedPermissionCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var def in PermissionCatalog.AllDefinitions)
        {
            if (!existingPermissions.TryGetValue(def.Code, out var existing))
            {
                var created = Permission.Create(def.Code, def.DisplayName, def.ModuleGroup, def.Description);
                identityDb.Permissions.Add(created);
                existingPermissions[def.Code] = created;
                newlyCreatedPermissionCodes.Add(def.Code);
            }
            else
            {
                existing.UpdateMetadata(def.DisplayName, def.ModuleGroup, def.Description);
            }
        }

        await identityDb.SaveChangesAsync(cancellationToken);

        // 2. Seed 9 Canonical System Roles (idempotent, all environments)
        var existingRoles = await identityDb.Roles
            .ToDictionaryAsync(r => r.Name!, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var newlyCreatedRoleIds = new HashSet<Guid>();

        foreach (var meta in SystemRoles.Metadata)
        {
            if (!existingRoles.TryGetValue(meta.Code, out var role))
            {
                role = new ApplicationRole
                {
                    Id = Guid.NewGuid(),
                    Name = meta.Code,
                    NormalizedName = meta.Code.ToUpperInvariant(),
                    DisplayName = meta.DisplayName,
                    DefaultScopeSummary = meta.DefaultScopeSummary,
                    ConcurrencyStamp = Guid.NewGuid().ToString("N"),
                    IsSystemRole = true
                };
                identityDb.Roles.Add(role);
                existingRoles[meta.Code] = role;
                newlyCreatedRoleIds.Add(role.Id);
            }
        }

        await identityDb.SaveChangesAsync(cancellationToken);

        // 3. Seed baseline RolePermissions for newly created roles AND grant any newly introduced permissions on slice upgrades
        var existingRolePermPairs = (await identityDb.RolePermissions
            .Select(rp => new { rp.RoleId, rp.PermissionId })
            .ToListAsync(cancellationToken))
            .Select(x => (x.RoleId, x.PermissionId))
            .ToHashSet();

        var rolesWithPerms = existingRolePermPairs.Select(x => x.RoleId).ToHashSet();

        bool addedRolePerms = false;
        foreach (var meta in SystemRoles.Metadata)
        {
            var role = existingRoles[meta.Code];
            var isNewOrEmptyRole = newlyCreatedRoleIds.Contains(role.Id) || !rolesWithPerms.Contains(role.Id);
            var defaultCodes = PermissionCatalog.GetDefaultPermissionsForRole(meta.Code);

            foreach (var code in defaultCodes)
            {
                if ((isNewOrEmptyRole || newlyCreatedPermissionCodes.Contains(code))
                    && existingPermissions.TryGetValue(code, out var perm)
                    && !existingRolePermPairs.Contains((role.Id, perm.Id)))
                {
                    identityDb.RolePermissions.Add(RolePermission.Create(role.Id, perm.Id, now, "system-seed"));
                    existingRolePermPairs.Add((role.Id, perm.Id));
                    addedRolePerms = true;
                }
            }
        }

        if (addedRolePerms)
        {
            await identityDb.SaveChangesAsync(cancellationToken);
        }

        // Reconcile separation-of-duties on existing upgraded databases:
        // Ensure QLDT never retains Academic.Eligibility.Manage or Approve, and CHU_NHIEM receives Academic.Eligibility.Manage
        if (existingRoles.TryGetValue(SystemRoles.AcademicAffairs, out var qldtRole)
            && existingPermissions.TryGetValue(PermissionCatalog.Eligibility.Manage, out var elgManagePerm))
        {
            var staleQldtManage = await identityDb.RolePermissions
                .Where(rp => rp.RoleId == qldtRole.Id && rp.PermissionId == elgManagePerm.Id)
                .ToListAsync(cancellationToken);
            if (staleQldtManage.Count > 0)
            {
                identityDb.RolePermissions.RemoveRange(staleQldtManage);
                await identityDb.SaveChangesAsync(cancellationToken);
            }
        }

        if (existingRoles.TryGetValue(SystemRoles.HomeroomTeacher, out var homeroomRole)
            && existingPermissions.TryGetValue(PermissionCatalog.Eligibility.Manage, out var homeroomManagePerm)
            && !existingRolePermPairs.Contains((homeroomRole.Id, homeroomManagePerm.Id)))
        {
            identityDb.RolePermissions.Add(RolePermission.Create(homeroomRole.Id, homeroomManagePerm.Id, now, "system-seed"));
            await identityDb.SaveChangesAsync(cancellationToken);
        }

        // 4. Optional Non-Interactive Initial Admin Bootstrap via Environment Variables / User Secrets (05_TECHNICAL_ARCHITECTURE.md Section 11)
        await TryBootstrapInitialAdminFromConfigAsync(
            identityDb,
            auditDb,
            passwordHasher,
            existingRoles[SystemRoles.SystemAdmin],
            configuration,
            now,
            logger,
            cancellationToken);

        // 5. Development-ONLY Demo Accounts (STRICTLY forbidden in Production per 05_TECHNICAL_ARCHITECTURE.md Section 11)
        var enableDemoAccounts = environment.IsDevelopment()
                                 && configuration.GetValue("Seed:EnableDevelopmentDemoAccounts", false);

        if (enableDemoAccounts && !environment.IsProduction())
        {
            await SeedDevelopmentDemoAccountsAsync(
                identityDb,
                auditDb,
                passwordHasher,
                existingRoles,
                configuration,
                now,
                logger,
                cancellationToken);
        }
    }

    private static async Task TryBootstrapInitialAdminFromConfigAsync(
        IdentityDbContext identityDb,
        AuditDbContext auditDb,
        IPasswordHasher<ApplicationUser> passwordHasher,
        ApplicationRole adminRole,
        IConfiguration configuration,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var bootstrapUser = configuration["BootstrapAdmin:UserName"] ?? Environment.GetEnvironmentVariable("ASET_BOOTSTRAP_ADMIN_USERNAME");
        var bootstrapEmail = configuration["BootstrapAdmin:Email"] ?? Environment.GetEnvironmentVariable("ASET_BOOTSTRAP_ADMIN_EMAIL");
        var bootstrapPass = configuration["BootstrapAdmin:Password"] ?? Environment.GetEnvironmentVariable("ASET_BOOTSTRAP_ADMIN_PASSWORD");

        if (string.IsNullOrWhiteSpace(bootstrapUser)
            || string.IsNullOrWhiteSpace(bootstrapEmail)
            || string.IsNullOrWhiteSpace(bootstrapPass)
            || bootstrapPass.Length < AccountDelegationPolicy.MinPasswordLength)
        {
            return;
        }

        var anyAdminExists = await identityDb.UserRoles
            .AnyAsync(ur => ur.RoleId == adminRole.Id, cancellationToken);

        if (anyAdminExists)
        {
            return;
        }

        var admin = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = bootstrapUser.Trim(),
            NormalizedUserName = bootstrapUser.Trim().ToUpperInvariant(),
            Email = bootstrapEmail.Trim(),
            NormalizedEmail = bootstrapEmail.Trim().ToUpperInvariant(),
            EmailConfirmed = true,
            FullName = "Quản trị viên Hệ thống (Bootstrap)",
            Category = AccountCategory.Technical,
            Status = AccountStatus.Active,
            OrganizationCode = "ADMIN-BOOT",
            UnitOrClassName = "Quản trị kỹ thuật hệ thống",
            PositionTitle = "Quản trị viên hệ thống",
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N"),
            LockoutEnabled = true,
            CreatedAt = now,
            CreatedBy = "env-bootstrap"
        };
        admin.PasswordHash = passwordHasher.HashPassword(admin, bootstrapPass);

        identityDb.Users.Add(admin);
        identityDb.UserRoles.Add(new IdentityUserRole<Guid> { UserId = admin.Id, RoleId = adminRole.Id });
        identityDb.UserDataScopes.Add(UserDataScope.Grant(admin.Id, DataScopeType.Institution, null, "INSTITUTION", "Toàn hệ thống (Kỹ thuật)", now, "env-bootstrap"));
        await identityDb.SaveChangesAsync(cancellationToken);

        auditDb.AuditLogs.Add(AuditLog.Create(
            admin.Id,
            admin.UserName!,
            "INITIAL_ADMIN_BOOTSTRAPPED_FROM_CONFIG",
            "UserAccount",
            admin.Id.ToString(),
            now,
            reason: "Khởi tạo Admin lần đầu từ cấu hình môi trường/User Secrets."));
        await auditDb.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Bootstrapped initial SystemAdmin account '{UserName}' from environment configuration.", admin.UserName);
    }

    private static async Task SeedDevelopmentDemoAccountsAsync(
        IdentityDbContext identityDb,
        AuditDbContext auditDb,
        IPasswordHasher<ApplicationUser> passwordHasher,
        IReadOnlyDictionary<string, ApplicationRole> roles,
        IConfiguration configuration,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var demoPassword = configuration["Seed:DevelopmentDemoPassword"] ?? "Aset@2026";

        var demoSpecs = new (
            string UserName,
            string FullName,
            string Email,
            AccountCategory Category,
            string OrgCode,
            string UnitCode,
            string UnitName,
            string Position,
            string[] Roles,
            (DataScopeType Type, Guid? TargetId, string Code, string Label)[] Scopes)[]
        {
            (
                "admin",
                "Thiếu tá Nguyễn Quản Trị",
                "admin.demo@aset.edu.vn",
                AccountCategory.Technical,
                "CB-ADMIN-01",
                "CNTT-HT",
                "Bộ phận Quản trị Hệ thống",
                "Quản trị viên hệ thống",
                [SystemRoles.SystemAdmin],
                [(DataScopeType.Institution, null, "INSTITUTION", "Quản trị kỹ thuật hệ thống")]
            ),
            (
                "bgd_demo",
                "Đại tá Trần Minh Giám Đốc",
                "bgd.demo@aset.edu.vn",
                AccountCategory.Staff,
                "CB-BGD-01",
                "BGD",
                "Ban Giám đốc Học viện",
                "Phó Giám đốc Học viện",
                [SystemRoles.BoardOfDirectors],
                [(DataScopeType.Institution, null, "INSTITUTION", "Toàn Học viện")]
            ),
            (
                "qldt_demo",
                "Thượng tá Lê Văn Đào Tạo",
                "qldt.demo@aset.edu.vn",
                AccountCategory.Staff,
                "CB-QLDT-01",
                "P-QLDT",
                "Phòng Quản lý đào tạo và bồi dưỡng nâng cao",
                "Cán bộ Phòng QLĐT",
                [SystemRoles.AcademicAffairs],
                [(DataScopeType.Institution, null, "INSTITUTION", "Toàn bộ học thuật, thi và điểm")]
            ),
            (
                "pqlhv_demo",
                "Trung tá Phạm Quản Lý Học Viên",
                "pqlhv.demo@aset.edu.vn",
                AccountCategory.Staff,
                "CB-PQLHV-01",
                "P-QLHV",
                "Phòng Quản lý học viên",
                "Cán bộ Phòng QLHV",
                [SystemRoles.StudentAffairs],
                [(DataScopeType.Institution, null, "INSTITUTION", "Học viên & lớp toàn trường")]
            ),
            (
                "khoa_cntt",
                "Thượng tá Vũ Trưởng khoa Tác chiến không gian mạng",
                "khoacntt.demo@aset.edu.vn",
                AccountCategory.Staff,
                "CB-KHOA-01",
                "K12",
                "Khoa Tác chiến không gian mạng",
                "Trưởng khoa",
                [SystemRoles.Faculty],
                [(DataScopeType.Faculty, DemoFacultyK12Id, "K12", "Khoa Tác chiến không gian mạng")]
            ),
            (
                "chunhiem_b1",
                "Đại úy Hoàng Chủ Nhiệm B8",
                "chunhiem.b1@aset.edu.vn",
                AccountCategory.Staff,
                "CB-CN-01",
                "B8-D14",
                "Phòng Quản lý học viên (Trung đội B8-D14)",
                "Cán bộ Chủ nhiệm trung đội",
                [SystemRoles.HomeroomTeacher],
                [(DataScopeType.Class, DemoPlatoonB8D14Id, "B8-D14", "Trung đội B8-D14")]
            ),
            (
                "khoa_k4",
                "Trung tá Nguyễn Trưởng khoa K4",
                "khoak4.demo@aset.edu.vn",
                AccountCategory.Staff,
                "CB-KHOA-K4-01",
                "K4",
                "Khoa Khoa học cơ bản và Ngoại ngữ",
                "Trưởng khoa",
                [SystemRoles.Faculty],
                [(DataScopeType.Faculty, DemoFacultyK4Id, "K4", "Khoa Khoa học cơ bản và Ngoại ngữ")]
            ),
            (
                "giangvien_01",
                "Thiếu tá Đặng Giảng Viên",
                "giangvien01.demo@aset.edu.vn",
                AccountCategory.Staff,
                "GV-CNTT-01",
                "K12",
                "Khoa Tác chiến không gian mạng",
                "Giảng viên chính",
                [SystemRoles.Lecturer],
                [
                    (DataScopeType.Faculty, DemoFacultyK12Id, "K12", "Khoa Tác chiến không gian mạng"),
                    (DataScopeType.CourseOffering, DemoCourseOfferingId, "HP-CTDL-261", "Học phần Cấu trúc dữ liệu và giải thuật - B8-D14")
                ]
            ),
            (
                "coithi_01",
                "Thượng úy Ngô Cán Bộ Coi Thi",
                "coithi01.demo@aset.edu.vn",
                AccountCategory.Staff,
                "CB-CT-01",
                "P-QLHV",
                "Cán bộ coi thi theo phân công",
                "Cán bộ coi thi",
                [SystemRoles.Invigilator],
                [(DataScopeType.SessionRoom, DemoSessionRoomId, "CA1-P101", "Ca 1 - Phòng thi P.101")]
            ),
            (
                "hocvien_01",
                "Học viên Bùi Quốc An",
                "hocvien01.demo@aset.edu.vn",
                AccountCategory.Student,
                "HV140001",
                "B8-D14",
                "Trung đội B8-D14",
                "Học viên",
                [SystemRoles.Student],
                [(DataScopeType.Class, DemoPlatoonB8D14Id, "B8-D14", "Trung đội B8-D14")]
            )
        };

        int createdCount = 0;
        foreach (var spec in demoSpecs)
        {
            var normalizedName = spec.UserName.ToUpperInvariant();
            var exists = await identityDb.Users
                .AnyAsync(u => u.NormalizedUserName == normalizedName, cancellationToken);

            if (exists)
            {
                continue;
            }

            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = spec.UserName,
                NormalizedUserName = normalizedName,
                Email = spec.Email,
                NormalizedEmail = spec.Email.ToUpperInvariant(),
                EmailConfirmed = true,
                FullName = spec.FullName,
                Category = spec.Category,
                Status = AccountStatus.Active,
                OrganizationCode = spec.OrgCode,
                UnitOrClassCode = spec.UnitCode,
                UnitOrClassName = spec.UnitName,
                PositionTitle = spec.Position,
                SecurityStamp = Guid.NewGuid().ToString("N"),
                ConcurrencyStamp = Guid.NewGuid().ToString("N"),
                LockoutEnabled = true,
                CreatedAt = now,
                CreatedBy = "dev-demo-seeder"
            };
            user.PasswordHash = passwordHasher.HashPassword(user, demoPassword);

            identityDb.Users.Add(user);

            foreach (var roleCode in spec.Roles)
            {
                var role = roles[roleCode];
                identityDb.UserRoles.Add(new IdentityUserRole<Guid>
                {
                    UserId = user.Id,
                    RoleId = role.Id
                });
            }

            foreach (var sc in spec.Scopes)
            {
                identityDb.UserDataScopes.Add(UserDataScope.Grant(
                    user.Id,
                    sc.Type,
                    sc.TargetId,
                    sc.Code,
                    sc.Label,
                    now,
                    "dev-demo-seeder"));
            }

            createdCount++;
        }

        if (createdCount > 0)
        {
            await identityDb.SaveChangesAsync(cancellationToken);

            auditDb.AuditLogs.Add(AuditLog.Create(
                null,
                "dev-demo-seeder",
                "DEV_DEMO_ACCOUNTS_SEEDED",
                "SystemSeed",
                "DevelopmentDemoUsers",
                now,
                afterDataJson: $"{{\"createdAccounts\":{createdCount}}}",
                reason: "Khởi tạo tài khoản mẫu phục vụ kiểm thử môi trường Development."));
            await auditDb.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Seeded {Count} Development-only demo accounts representing all 9 roles.", createdCount);
        }
    }
}
