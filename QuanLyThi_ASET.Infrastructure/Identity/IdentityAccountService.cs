using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;

namespace QuanLyThi_ASET.Infrastructure.Identity;

public sealed class IdentityAccountService(
    IdentityDbContext identityDb,
    AuditDbContext auditDb,
    IPasswordHasher<ApplicationUser> passwordHasher,
    ICurrentUserService currentUser,
    IDataScopeService dataScopeService,
    IAuditService auditService,
    ICorrelationContext correlationContext,
    IBusinessClock clock) : IIdentityAccountService
{
    private static readonly ApplicationUser DummyUser = new() { UserName = "timing_guard" };
    private static readonly string DummyPasswordHash = BCrypt.Net.BCrypt.EnhancedHashPassword("TimingGuardPlaceholder123!", 10);

    public async Task<bool> IsInitialAdminSetupRequiredAsync(CancellationToken cancellationToken = default)
    {
        var hasAdmin = await (
            from ur in identityDb.UserRoles.AsNoTracking()
            join r in identityDb.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where r.NormalizedName == SystemRoles.SystemAdmin
            select ur.UserId)
            .AnyAsync(cancellationToken);

        return !hasAdmin;
    }

    public async Task<Guid> InitializeFirstAdminAsync(
        string userName,
        string email,
        string fullName,
        string password,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var setupAllowed = await IsInitialAdminSetupRequiredAsync(cancellationToken);
        if (!setupAllowed)
        {
            var rejectedAudit = Domain.Audit.AuditLog.Create(
                actorUserId: currentUser.UserId,
                actorIdentifier: currentUser.UserName ?? userName,
                action: "INITIAL_ADMIN_SETUP_REJECTED",
                objectType: "SystemSetup",
                objectId: "InitialAdmin",
                occurredAt: clock.BusinessNow,
                reason: "Từ chối khởi tạo lại vì hệ thống đã tồn tại tài khoản ADMIN.",
                ipAddress: ipAddress,
                correlationId: correlationContext.CorrelationId);
            auditDb.AuditLogs.Add(rejectedAudit);
            await auditDb.SaveChangesAsync(cancellationToken);

            throw new DomainException(
                "SETUP_ALREADY_COMPLETED",
                "Hệ thống đã có Quản trị viên. Chức năng khởi tạo lần đầu đã được đóng vĩnh viễn.");
        }

        AccountDelegationPolicy.ValidatePasswordPolicy(password);

        var adminRole = await EnsureRoleExistsAsync(SystemRoles.SystemAdmin, cancellationToken);
        var now = clock.BusinessNow;
        var cleanUserName = userName.Trim();
        var cleanEmail = email.Trim();

        var adminUser = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = cleanUserName,
            NormalizedUserName = NormalizeKey(cleanUserName),
            Email = cleanEmail,
            NormalizedEmail = NormalizeKey(cleanEmail),
            EmailConfirmed = true,
            FullName = fullName.Trim(),
            Category = AccountCategory.Technical,
            Status = AccountStatus.Active,
            OrganizationCode = "ADMIN-001",
            UnitOrClassName = "Quản trị kỹ thuật hệ thống",
            PositionTitle = "Quản trị viên hệ thống",
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N"),
            LockoutEnabled = true,
            CreatedAt = now,
            CreatedBy = "initial-setup"
        };
        adminUser.PasswordHash = passwordHasher.HashPassword(adminUser, password);

        identityDb.Users.Add(adminUser);
        identityDb.UserRoles.Add(new IdentityUserRole<Guid>
        {
            UserId = adminUser.Id,
            RoleId = adminRole.Id
        });
        identityDb.UserDataScopes.Add(UserDataScope.Grant(
            adminUser.Id,
            DataScopeType.Institution,
            null,
            "INSTITUTION",
            "Phạm vi kỹ thuật hệ thống",
            now,
            "initial-setup"));

        await identityDb.SaveChangesAsync(cancellationToken);

        var createdAudit = Domain.Audit.AuditLog.Create(
            actorUserId: adminUser.Id,
            actorIdentifier: adminUser.UserName!,
            action: "INITIAL_ADMIN_CREATED",
            objectType: "UserAccount",
            objectId: adminUser.Id.ToString(),
            occurredAt: now,
            afterDataJson: AuditService.SerializeSanitized(new
            {
                adminUser.UserName,
                adminUser.Email,
                adminUser.FullName,
                Role = SystemRoles.SystemAdmin
            }),
            reason: "Khởi tạo Quản trị viên hệ thống lần đầu.",
            ipAddress: ipAddress,
            correlationId: correlationContext.CorrelationId);

        auditDb.AuditLogs.Add(createdAudit);
        await auditDb.SaveChangesAsync(cancellationToken);

        return adminUser.Id;
    }

    public async Task<AuthenticationOutcomeDto> AuthenticateAsync(
        string identifier,
        string password,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default)
    {
        var now = clock.BusinessNow;
        var utcNow = clock.UtcNow;
        var (maxFailedAttempts, lockoutMinutes, sessionTimeoutMinutes) = await LoadAuthPoliciesAsync(cancellationToken);

        var normalized = NormalizeKey(identifier.Trim());
        var user = await identityDb.Users
            .FirstOrDefaultAsync(
                u => u.NormalizedUserName == normalized || (u.NormalizedEmail != null && u.NormalizedEmail == normalized),
                cancellationToken);

        if (user is null)
        {
            _ = passwordHasher.VerifyHashedPassword(DummyUser, DummyPasswordHash, password);
            await RecordAuthAuditAsync(null, identifier.Trim(), "USER_LOGIN_FAILED", identifier.Trim(), "Không tìm thấy tài khoản", ipAddress, cancellationToken);
            return new AuthenticationOutcomeDto(false, "Tên đăng nhập/email hoặc mật khẩu không chính xác.");
        }

        if (user.Status == AccountStatus.Disabled)
        {
            await RecordAuthAuditAsync(user.Id, user.UserName!, "USER_LOGIN_BLOCKED_DISABLED", user.Id.ToString(), "Tài khoản ở trạng thái DISABLED", ipAddress, cancellationToken);
            return new AuthenticationOutcomeDto(false, "Tài khoản đã bị vô hiệu hóa. Vui lòng liên hệ quản trị viên đơn vị.");
        }

        if (user.LockoutEnd.HasValue && user.LockoutEnd.Value > utcNow)
        {
            var remainingMinutes = Math.Max(1, (int)Math.Ceiling((user.LockoutEnd.Value - utcNow).TotalMinutes));
            await RecordAuthAuditAsync(user.Id, user.UserName!, "USER_LOGIN_BLOCKED_LOCKED", user.Id.ToString(), $"Đang bị khóa tạm thời ({remainingMinutes} phút còn lại)", ipAddress, cancellationToken);
            return new AuthenticationOutcomeDto(
                false,
                $"Tài khoản đang bị khóa tạm thời do đăng nhập sai nhiều lần. Vui lòng thử lại sau {remainingMinutes} phút.");
        }

        if (user.Status == AccountStatus.TemporarilyLocked && (!user.LockoutEnd.HasValue || user.LockoutEnd.Value <= utcNow))
        {
            user.Status = AccountStatus.Active;
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
        }

        var verifyResult = passwordHasher.VerifyHashedPassword(user, user.PasswordHash ?? string.Empty, password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            user.AccessFailedCount++;
            if (user.AccessFailedCount >= maxFailedAttempts)
            {
                user.Status = AccountStatus.TemporarilyLocked;
                user.LockoutEnd = utcNow.AddMinutes(lockoutMinutes);
                user.AccessFailedCount = 0;
                user.UpdatedAt = now;
                await identityDb.SaveChangesAsync(cancellationToken);

                await RecordAuthAuditAsync(
                    user.Id,
                    user.UserName!,
                    "USER_ACCOUNT_TEMPORARILY_LOCKED",
                    user.Id.ToString(),
                    $"Khóa tạm thời {lockoutMinutes} phút sau {maxFailedAttempts} lần đăng nhập sai liên tiếp",
                    ipAddress,
                    cancellationToken);

                return new AuthenticationOutcomeDto(
                    false,
                    $"Bạn đã nhập sai mật khẩu {maxFailedAttempts} lần liên tiếp. Tài khoản bị khóa tạm thời trong {lockoutMinutes} phút.");
            }

            user.UpdatedAt = now;
            await identityDb.SaveChangesAsync(cancellationToken);
            await RecordAuthAuditAsync(
                user.Id,
                user.UserName!,
                "USER_LOGIN_FAILED",
                user.Id.ToString(),
                $"Sai mật khẩu (lần {user.AccessFailedCount}/{maxFailedAttempts})",
                ipAddress,
                cancellationToken);

            return new AuthenticationOutcomeDto(false, "Tên đăng nhập/email hoặc mật khẩu không chính xác.");
        }

        // Successful login
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;
        user.Status = AccountStatus.Active;
        if (string.IsNullOrWhiteSpace(user.SecurityStamp))
        {
            user.SecurityStamp = Guid.NewGuid().ToString("N");
        }

        var session = UserSession.Start(
            user.Id,
            now,
            TimeSpan.FromMinutes(sessionTimeoutMinutes),
            ipAddress,
            userAgent);

        identityDb.UserSessions.Add(session);
        await identityDb.SaveChangesAsync(cancellationToken);

        var roles = await GetUserRoleCodesAsync(user.Id, cancellationToken);

        await RecordAuthAuditAsync(
            user.Id,
            user.UserName!,
            "USER_LOGIN_SUCCEEDED",
            user.Id.ToString(),
            null,
            ipAddress,
            cancellationToken);

        return new AuthenticationOutcomeDto(
            IsSucceeded: true,
            ErrorMessage: null,
            UserId: user.Id,
            UserName: user.UserName,
            FullName: user.FullName,
            SessionKey: session.SessionKey,
            SecurityStamp: user.SecurityStamp,
            SessionTimeoutMinutes: sessionTimeoutMinutes,
            Roles: roles);
    }

    public async Task<ActiveSessionValidationDto?> ValidateAndHydrateSessionAsync(
        Guid userId,
        string sessionKey,
        string? securityStamp,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty || string.IsNullOrWhiteSpace(sessionKey))
        {
            return null;
        }

        var user = await identityDb.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || user.Status != AccountStatus.Active)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(securityStamp)
            && !string.Equals(user.SecurityStamp, securityStamp, StringComparison.Ordinal))
        {
            return null;
        }

        var now = clock.BusinessNow;
        var session = await identityDb.UserSessions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.SessionKey == sessionKey, cancellationToken);

        if (session is null || !session.IsValidAt(now))
        {
            return null;
        }

        if ((now - session.LastSeenAt) >= TimeSpan.FromMinutes(2))
        {
            var (_, _, timeoutMinutes) = await LoadAuthPoliciesAsync(cancellationToken);
            session.Touch(now, TimeSpan.FromMinutes(timeoutMinutes));
            await identityDb.SaveChangesAsync(cancellationToken);
        }

        // Load aggregated Roles and Permissions directly from SQL Server (no stale permission cache per SRS 5.3)
        var userRoles = await (
            from ur in identityDb.UserRoles.AsNoTracking()
            join r in identityDb.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where ur.UserId == userId
            select new { r.Id, Code = r.Name! })
            .ToListAsync(cancellationToken);

        var roleIds = userRoles.Select(x => x.Id).ToList();
        var roleCodes = userRoles
            .Select(x => x.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var permissionCodes = await (
            from rp in identityDb.RolePermissions.AsNoTracking()
            join p in identityDb.Permissions.AsNoTracking() on rp.PermissionId equals p.Id
            where roleIds.Contains(rp.RoleId)
            select p.Code)
            .Distinct()
            .ToListAsync(cancellationToken);

        var permissionsSet = permissionCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Every authenticated user always receives Audit.Self.View per FR-AUD-003
        permissionsSet.Add(PermissionCatalog.Audit.ViewOwnHistory);

        var activeScopes = await identityDb.UserDataScopes
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.IsActive)
            .ToListAsync(cancellationToken);

        var dataScopeContext = BuildDataScopeContext(user, roleCodes, activeScopes);

        return new ActiveSessionValidationDto(
            IsValid: true,
            UserId: user.Id,
            UserName: user.UserName!,
            FullName: user.FullName,
            Roles: roleCodes,
            Permissions: permissionsSet,
            DataScope: dataScopeContext);
    }

    public async Task LogoutSessionAsync(
        Guid? userId,
        string? sessionKey,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var now = clock.BusinessNow;

        if (!string.IsNullOrWhiteSpace(sessionKey))
        {
            var session = await identityDb.UserSessions
                .FirstOrDefaultAsync(s => s.SessionKey == sessionKey, cancellationToken);

            if (session is not null)
            {
                userId ??= session.UserId;
                session.Revoke(now, "Người dùng chủ động đăng xuất");
                await identityDb.SaveChangesAsync(cancellationToken);
            }
        }

        if (userId.HasValue)
        {
            var userName = await identityDb.Users
                .AsNoTracking()
                .Where(u => u.Id == userId.Value)
                .Select(u => u.UserName)
                .FirstOrDefaultAsync(cancellationToken) ?? userId.Value.ToString();

            await RecordAuthAuditAsync(
                userId.Value,
                userName,
                "USER_LOGOUT",
                userId.Value.ToString(),
                "Đăng xuất phiên hiện tại",
                ipAddress,
                cancellationToken);
        }
    }

    public async Task<int> RevokeAllSessionsForCurrentUserAsync(
        bool includeCurrentSession,
        CancellationToken cancellationToken = default)
    {
        var selfId = RequireAuthenticatedUserId();
        var now = clock.BusinessNow;
        var currentKey = currentUser.SessionKey;

        var sessions = await identityDb.UserSessions
            .Where(s => s.UserId == selfId && s.RevokedAt == null && s.ExpiresAt > now)
            .ToListAsync(cancellationToken);

        int count = 0;
        foreach (var session in sessions)
        {
            if (!includeCurrentSession && string.Equals(session.SessionKey, currentKey, StringComparison.Ordinal))
            {
                continue;
            }

            session.Revoke(now, includeCurrentSession ? "Đăng xuất tất cả thiết bị" : "Thu hồi các thiết bị khác");
            count++;
        }

        if (includeCurrentSession)
        {
            var user = await identityDb.Users.FirstAsync(u => u.Id == selfId, cancellationToken);
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            user.UpdatedAt = now;
            user.UpdatedBy = currentUser.UserName;
        }

        await identityDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            includeCurrentSession ? "USER_LOGOUT_ALL_DEVICES" : "USER_REVOKE_OTHER_SESSIONS",
            "UserSession",
            selfId.ToString(),
            afterState: new { RevokedSessionsCount = count, IncludeCurrentSession = includeCurrentSession },
            reason: includeCurrentSession ? "Người dùng đăng xuất tất cả thiết bị" : "Người dùng thu hồi các phiên thiết bị khác",
            cancellationToken: cancellationToken);

        return count;
    }

    public async Task RevokeSingleSessionForCurrentUserAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var selfId = RequireAuthenticatedUserId();
        var session = await identityDb.UserSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == selfId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy phiên đăng nhập cần thu hồi.");

        session.Revoke(clock.BusinessNow, "Người dùng thu hồi phiên đăng nhập từ hồ sơ cá nhân");
        await identityDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "USER_REVOKE_SINGLE_SESSION",
            "UserSession",
            session.Id.ToString(),
            reason: "Thu hồi phiên đăng nhập cá nhân",
            cancellationToken: cancellationToken);
    }

    public async Task<MyProfileDto> GetMyProfileAsync(CancellationToken cancellationToken = default)
    {
        var selfId = RequireAuthenticatedUserId();
        var now = clock.BusinessNow;

        var user = await identityDb.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == selfId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy hồ sơ tài khoản.");

        var roles = await GetUserRoleCodesAsync(selfId, cancellationToken);

        var scopes = await identityDb.UserDataScopes
            .AsNoTracking()
            .Where(s => s.UserId == selfId && s.IsActive)
            .OrderBy(s => s.ScopeType)
            .Select(s => new UserScopeItemDto(
                s.Id,
                s.ScopeType,
                s.TargetEntityId,
                s.TargetCode,
                s.TargetDisplayName,
                s.GrantedAt,
                s.GrantedBy))
            .ToListAsync(cancellationToken);

        var activeSessions = await identityDb.UserSessions
            .AsNoTracking()
            .Where(s => s.UserId == selfId && s.RevokedAt == null && s.ExpiresAt > now)
            .OrderByDescending(s => s.LastSeenAt)
            .ToListAsync(cancellationToken);

        var sessionDtos = activeSessions
            .Select(s => new UserSessionItemDto(
                s.Id,
                s.SessionKey.Length >= 8 ? $"{s.SessionKey[..8]}..." : s.SessionKey,
                string.Equals(s.SessionKey, currentUser.SessionKey, StringComparison.Ordinal),
                s.IpAddress,
                s.UserAgent,
                s.CreatedAt,
                s.LastSeenAt,
                s.ExpiresAt))
            .ToList();

        return new MyProfileDto(
            UserId: user.Id,
            UserName: user.UserName!,
            FullName: user.FullName,
            Email: user.Email,
            PhoneNumber: user.PhoneNumber,
            Category: user.Category,
            Status: user.Status,
            OrganizationCode: user.OrganizationCode,
            UnitOrClassName: user.UnitOrClassName,
            PositionTitle: user.PositionTitle,
            Roles: roles,
            Permissions: currentUser.Permissions.OrderBy(x => x).ToList(),
            DataScopes: scopes,
            ActiveSessions: sessionDtos);
    }

    public async Task UpdateMyContactInfoAsync(
        string? email,
        string? phoneNumber,
        CancellationToken cancellationToken = default)
    {
        var selfId = RequireAuthenticatedUserId();
        var user = await identityDb.Users
            .FirstOrDefaultAsync(u => u.Id == selfId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy tài khoản.");

        var cleanEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        var normalizedEmail = cleanEmail is null ? null : NormalizeKey(cleanEmail);

        if (normalizedEmail is not null)
        {
            var duplicateEmail = await identityDb.Users
                .AnyAsync(u => u.Id != selfId && u.NormalizedEmail == normalizedEmail, cancellationToken);

            Guard.Ensure(!duplicateEmail, "EMAIL_ALREADY_EXISTS", "Địa chỉ email này đã được sử dụng bởi một tài khoản khác.");
        }

        var before = new { user.Email, user.PhoneNumber };

        user.Email = cleanEmail;
        user.NormalizedEmail = normalizedEmail;
        user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
        user.UpdatedAt = clock.BusinessNow;
        user.UpdatedBy = currentUser.UserName;

        await identityDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "USER_UPDATED_OWN_CONTACT",
            "UserAccount",
            user.Id.ToString(),
            beforeState: before,
            afterState: new { user.Email, user.PhoneNumber },
            reason: "Cập nhật thông tin liên hệ cá nhân",
            cancellationToken: cancellationToken);
    }

    public async Task ChangeMyPasswordAsync(
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var selfId = RequireAuthenticatedUserId();
        AccountDelegationPolicy.ValidatePasswordPolicy(newPassword, "Mật khẩu mới");

        var user = await identityDb.Users
            .FirstOrDefaultAsync(u => u.Id == selfId, cancellationToken)
            ?? throw new NotFoundAppException("Không tìm thấy tài khoản.");

        var verified = passwordHasher.VerifyHashedPassword(user, user.PasswordHash ?? string.Empty, currentPassword);
        Guard.Ensure(
            verified != PasswordVerificationResult.Failed,
            "CURRENT_PASSWORD_INVALID",
            "Mật khẩu hiện tại không chính xác.");

        var now = clock.BusinessNow;
        user.PasswordHash = passwordHasher.HashPassword(user, newPassword);
        user.UpdatedAt = now;
        user.UpdatedBy = currentUser.UserName;

        // Revoke all OTHER sessions on password change while keeping the current session alive (FR-IAM-009)
        var otherSessions = await identityDb.UserSessions
            .Where(s => s.UserId == selfId
                        && s.RevokedAt == null
                        && s.ExpiresAt > now
                        && s.SessionKey != currentUser.SessionKey)
            .ToListAsync(cancellationToken);

        foreach (var session in otherSessions)
        {
            session.Revoke(now, "Đổi mật khẩu tài khoản");
        }

        await identityDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "USER_CHANGED_OWN_PASSWORD",
            "UserAccount",
            user.Id.ToString(),
            afterState: new { RevokedOtherSessions = otherSessions.Count },
            reason: "Người dùng tự đổi mật khẩu",
            cancellationToken: cancellationToken);
    }

    public async Task<PagedResult<UserAccountListItemDto>> GetAccountsPagedAsync(
        GetAccountsPagedQuery query,
        CancellationToken cancellationToken = default)
    {
        var actorScope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var dbQuery = ApplyActorVisibilityScopeFilter(identityDb.Users.AsNoTracking(), actorScope);

        if (query.CategoryFilter.HasValue)
        {
            dbQuery = dbQuery.Where(u => u.Category == query.CategoryFilter.Value);
        }

        if (query.StatusFilter.HasValue)
        {
            dbQuery = dbQuery.Where(u => u.Status == query.StatusFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.RoleFilter))
        {
            var normalizedRole = NormalizeKey(query.RoleFilter.Trim());
            dbQuery = dbQuery.Where(u =>
                identityDb.UserRoles.Any(ur =>
                    ur.UserId == u.Id
                    && identityDb.Roles.Any(r => r.Id == ur.RoleId && r.NormalizedName == normalizedRole)));
        }

        if (!string.IsNullOrWhiteSpace(query.SearchTerm))
        {
            var term = query.SearchTerm.Trim();
            dbQuery = dbQuery.Where(u =>
                (u.UserName != null && u.UserName.Contains(term))
                || u.FullName.Contains(term)
                || (u.Email != null && u.Email.Contains(term))
                || (u.OrganizationCode != null && u.OrganizationCode.Contains(term))
                || (u.UnitOrClassName != null && u.UnitOrClassName.Contains(term)));
        }

        var totalCount = await dbQuery.CountAsync(cancellationToken);

        var users = await dbQuery
            .OrderBy(u => u.Category)
            .ThenBy(u => u.UserName)
            .Skip(query.SkipCount)
            .Take(query.NormalizedPageSize)
            .ToListAsync(cancellationToken);

        var userIds = users.Select(u => u.Id).ToList();

        var rolesMap = await (
            from ur in identityDb.UserRoles.AsNoTracking()
            join r in identityDb.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where userIds.Contains(ur.UserId)
            select new { ur.UserId, RoleCode = r.Name! })
            .ToListAsync(cancellationToken);

        var scopesMap = await identityDb.UserDataScopes
            .AsNoTracking()
            .Where(s => userIds.Contains(s.UserId) && s.IsActive)
            .ToListAsync(cancellationToken);

        var rolesLookup = rolesMap.ToLookup(x => x.UserId, x => x.RoleCode);
        var scopesLookup = scopesMap.ToLookup(x => x.UserId);

        var dtos = users.Select(u => new UserAccountListItemDto(
            Id: u.Id,
            UserName: u.UserName!,
            FullName: u.FullName,
            Email: u.Email,
            PhoneNumber: u.PhoneNumber,
            Category: u.Category,
            Status: u.Status,
            OrganizationCode: u.OrganizationCode,
            UnitOrClassCode: u.UnitOrClassCode,
            UnitOrClassName: u.UnitOrClassName,
            PositionTitle: u.PositionTitle,
            Roles: rolesLookup[u.Id].OrderBy(x => x).ToList(),
            ActiveScopes: scopesLookup[u.Id]
                .Select(s => new UserScopeItemDto(
                    s.Id,
                    s.ScopeType,
                    s.TargetEntityId,
                    s.TargetCode,
                    s.TargetDisplayName,
                    s.GrantedAt,
                    s.GrantedBy))
                .ToList(),
            CreatedAt: u.CreatedAt)).ToList();

        return new PagedResult<UserAccountListItemDto>(
            dtos,
            totalCount,
            query.NormalizedPageIndex,
            query.NormalizedPageSize);
    }

    public async Task<Guid> CreateAccountAsync(
        CreateUserAccountCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorScope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var distinctRoles = command.RoleCodes
            .Select(r => r.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        AccountDelegationPolicy.ValidatePasswordPolicy(command.InitialPassword, "Mật khẩu khởi tạo");
        AccountDelegationPolicy.ValidateAccountCreationAuthority(
            currentUser.Permissions,
            actorScope.FacultyIds,
            actorScope.HomeroomClassIds,
            actorScope.HasInstitutionWideStudentManage,
            command.Category,
            distinctRoles,
            command.Scopes);

        var normalizedUserName = NormalizeKey(command.UserName.Trim());
        var duplicateUser = await identityDb.Users
            .AnyAsync(u => u.NormalizedUserName == normalizedUserName, cancellationToken);
        Guard.Ensure(!duplicateUser, "USERNAME_ALREADY_EXISTS", $"Tên đăng nhập '{command.UserName.Trim()}' đã tồn tại.");

        var cleanEmail = string.IsNullOrWhiteSpace(command.Email) ? null : command.Email.Trim();
        var normalizedEmail = cleanEmail is null ? null : NormalizeKey(cleanEmail);
        if (normalizedEmail is not null)
        {
            var duplicateEmail = await identityDb.Users
                .AnyAsync(u => u.NormalizedEmail == normalizedEmail, cancellationToken);
            Guard.Ensure(!duplicateEmail, "EMAIL_ALREADY_EXISTS", $"Email '{cleanEmail}' đã được sử dụng bởi tài khoản khác.");
        }

        var cleanOrgCode = string.IsNullOrWhiteSpace(command.OrganizationCode) ? null : command.OrganizationCode.Trim();
        if (cleanOrgCode is not null)
        {
            var duplicateOrgCode = await identityDb.Users
                .AnyAsync(u => u.OrganizationCode == cleanOrgCode, cancellationToken);
            Guard.Ensure(!duplicateOrgCode, "ORGCODE_ALREADY_EXISTS", $"Mã định danh '{cleanOrgCode}' đã được gắn cho một tài khoản khác.");
        }

        var now = clock.BusinessNow;
        var actorName = currentUser.UserName ?? "system";

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = command.UserName.Trim(),
            NormalizedUserName = normalizedUserName,
            Email = cleanEmail,
            NormalizedEmail = normalizedEmail,
            EmailConfirmed = cleanEmail is not null,
            PhoneNumber = string.IsNullOrWhiteSpace(command.PhoneNumber) ? null : command.PhoneNumber.Trim(),
            FullName = command.FullName.Trim(),
            Category = command.Category,
            Status = AccountStatus.Active,
            OrganizationCode = cleanOrgCode,
            UnitOrClassCode = string.IsNullOrWhiteSpace(command.UnitOrClassCode) ? null : command.UnitOrClassCode.Trim(),
            UnitOrClassName = string.IsNullOrWhiteSpace(command.UnitOrClassName) ? null : command.UnitOrClassName.Trim(),
            PositionTitle = string.IsNullOrWhiteSpace(command.PositionTitle) ? null : command.PositionTitle.Trim(),
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N"),
            LockoutEnabled = true,
            CreatedAt = now,
            CreatedBy = actorName
        };
        user.PasswordHash = passwordHasher.HashPassword(user, command.InitialPassword);

        identityDb.Users.Add(user);

        foreach (var roleCode in distinctRoles)
        {
            var role = await EnsureRoleExistsAsync(roleCode, cancellationToken);
            identityDb.UserRoles.Add(new IdentityUserRole<Guid>
            {
                UserId = user.Id,
                RoleId = role.Id
            });
        }

        foreach (var scopeSpec in command.Scopes)
        {
            identityDb.UserDataScopes.Add(UserDataScope.Grant(
                user.Id,
                scopeSpec.ScopeType,
                scopeSpec.TargetEntityId,
                scopeSpec.TargetCode,
                scopeSpec.TargetDisplayName,
                now,
                actorName));
        }

        await identityDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "USER_ACCOUNT_CREATED",
            "UserAccount",
            user.Id.ToString(),
            afterState: new
            {
                user.UserName,
                user.FullName,
                user.Email,
                Category = user.Category.ToString(),
                user.OrganizationCode,
                user.UnitOrClassName,
                Roles = distinctRoles,
                Scopes = command.Scopes
            },
            reason: "Tạo tài khoản mới theo phân quyền đơn vị",
            cancellationToken: cancellationToken);

        return user.Id;
    }

    public async Task UpdateRolesAndScopesAsync(
        UpdateUserRolesAndScopesCommand command,
        CancellationToken cancellationToken = default)
    {
        var selfId = RequireAuthenticatedUserId();
        Guard.Ensure(
            command.TargetUserId != selfId || currentUser.HasPermission(PermissionCatalog.Identity.ManageStaffAccounts),
            "ACCOUNT_CANNOT_CHANGE_OWN_ROLES_OR_SCOPES",
            "Bạn không thể tự thay đổi vai trò hoặc phạm vi dữ liệu của chính mình.");

        var actorScope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var user = await GetTargetUserWithinActorScopeAsync(command.TargetUserId, actorScope, cancellationToken);

        var existingRoleCodes = (await GetUserRoleCodesAsync(user.Id, cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var desiredRoleCodes = command.RoleCodes
            .Select(r => r.Trim().ToUpperInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingScopes = await identityDb.UserDataScopes
            .Where(s => s.UserId == user.Id && s.IsActive)
            .ToListAsync(cancellationToken);

        var existingFacultyIds = GetScopeTargetIds(existingScopes, DataScopeType.Faculty);

        AccountDelegationPolicy.ValidateRoleModificationAuthority(
            currentUser.Permissions,
            actorScope.FacultyIds,
            user.Category,
            existingFacultyIds,
            existingRoleCodes,
            desiredRoleCodes);

        // The difference checked by the policy is exactly the difference applied below
        var scopesToRevoke = existingScopes
            .Where(existing => !command.Scopes.Any(requested => IsSameScope(existing, requested)))
            .ToList();
        var scopesToGrant = command.Scopes
            .Where(requested => !existingScopes.Any(existing => IsSameScope(existing, requested)))
            .ToList();

        AccountDelegationPolicy.ValidateScopeModificationAuthority(
            currentUser.Permissions,
            actorScope.FacultyIds,
            user.Category,
            existingFacultyIds,
            existingRoleCodes,
            desiredRoleCodes,
            scopesToGrant,
            scopesToRevoke
                .Select(s => new ScopeAssignmentSpec(s.ScopeType, s.TargetEntityId, s.TargetCode, s.TargetDisplayName))
                .ToList());

        // Protect the last active ADMIN from losing ADMIN role
        if (existingRoleCodes.Contains(SystemRoles.SystemAdmin) && !desiredRoleCodes.Contains(SystemRoles.SystemAdmin))
        {
            await EnsureNotRemovingLastActiveAdminAsync(user.Id, cancellationToken);
        }

        var beforeSnapshot = new
        {
            Roles = existingRoleCodes.OrderBy(x => x).ToList(),
            Scopes = existingScopes.Select(s => new { s.ScopeType, s.TargetEntityId, s.TargetCode, s.TargetDisplayName }).ToList()
        };

        var currentUserRoles = await identityDb.UserRoles
            .Where(ur => ur.UserId == user.Id)
            .ToListAsync(cancellationToken);
        identityDb.UserRoles.RemoveRange(currentUserRoles);

        foreach (var roleCode in desiredRoleCodes)
        {
            var role = await EnsureRoleExistsAsync(roleCode, cancellationToken);
            identityDb.UserRoles.Add(new IdentityUserRole<Guid>
            {
                UserId = user.Id,
                RoleId = role.Id
            });
        }

        var now = clock.BusinessNow;
        var actorName = currentUser.UserName ?? "system";

        // Preserve historical UserDataScopes by revoking superseded ones rather than deleting them
        foreach (var oldScope in scopesToRevoke)
        {
            oldScope.Revoke(now, actorName, command.Reason);
        }

        foreach (var newScope in scopesToGrant)
        {
            identityDb.UserDataScopes.Add(UserDataScope.Grant(
                user.Id,
                newScope.ScopeType,
                newScope.TargetEntityId,
                newScope.TargetCode,
                newScope.TargetDisplayName,
                now,
                actorName));
        }

        user.UpdatedAt = now;
        user.UpdatedBy = actorName;

        await identityDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "USER_ROLES_AND_SCOPES_UPDATED",
            "UserAccount",
            user.Id.ToString(),
            beforeState: beforeSnapshot,
            afterState: new
            {
                Roles = desiredRoleCodes.OrderBy(x => x).ToList(),
                Scopes = command.Scopes
            },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    public async Task ChangeAccountStatusAsync(
        ChangeAccountStatusCommand command,
        CancellationToken cancellationToken = default)
    {
        var selfId = RequireAuthenticatedUserId();
        Guard.Ensure(
            command.TargetUserId != selfId,
            "ACCOUNT_CANNOT_CHANGE_OWN_STATUS",
            "Bạn không thể tự vô hiệu hóa tài khoản đang đăng nhập của chính mình.");

        var actorScope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var user = await GetTargetUserUnderActorManagementAsync(command.TargetUserId, actorScope, cancellationToken);

        if (command.NewStatus == AccountStatus.Disabled)
        {
            var targetRoles = await GetUserRoleCodesAsync(user.Id, cancellationToken);
            if (targetRoles.Contains(SystemRoles.SystemAdmin, StringComparer.OrdinalIgnoreCase))
            {
                await EnsureNotRemovingLastActiveAdminAsync(user.Id, cancellationToken);
            }
        }

        var oldStatus = user.Status;
        var now = clock.BusinessNow;

        user.Status = command.NewStatus;
        user.UpdatedAt = now;
        user.UpdatedBy = currentUser.UserName;

        int revokedSessionsCount = 0;
        if (command.NewStatus == AccountStatus.Active)
        {
            user.LockoutEnd = null;
            user.AccessFailedCount = 0;
        }
        else if (command.NewStatus == AccountStatus.Disabled)
        {
            // Immediate session revocation & SecurityStamp rotation per FR-IAM-009
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            var activeSessions = await identityDb.UserSessions
                .Where(s => s.UserId == user.Id && s.RevokedAt == null)
                .ToListAsync(cancellationToken);

            foreach (var session in activeSessions)
            {
                session.Revoke(now, $"Tài khoản bị vô hiệu hóa: {command.Reason}");
                revokedSessionsCount++;
            }
        }

        await identityDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            command.NewStatus == AccountStatus.Disabled ? "USER_ACCOUNT_DISABLED" : "USER_ACCOUNT_ACTIVATED",
            "UserAccount",
            user.Id.ToString(),
            beforeState: new { Status = oldStatus.ToString() },
            afterState: new { Status = user.Status.ToString(), RevokedSessionsCount = revokedSessionsCount },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    public async Task ResetPasswordByAuthorityAsync(
        ResetUserPasswordByAuthorityCommand command,
        CancellationToken cancellationToken = default)
    {
        AccountDelegationPolicy.ValidatePasswordPolicy(command.NewPassword, "Mật khẩu đặt lại");

        var actorScope = await dataScopeService.GetCurrentUserScopeAsync(cancellationToken);
        var user = await GetTargetUserUnderActorManagementAsync(command.TargetUserId, actorScope, cancellationToken);

        var now = clock.BusinessNow;
        user.PasswordHash = passwordHasher.HashPassword(user, command.NewPassword);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        if (user.Status == AccountStatus.TemporarilyLocked)
        {
            user.Status = AccountStatus.Active;
        }
        user.UpdatedAt = now;
        user.UpdatedBy = currentUser.UserName;

        var activeSessions = await identityDb.UserSessions
            .Where(s => s.UserId == user.Id && s.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var session in activeSessions)
        {
            session.Revoke(now, "Đặt lại mật khẩu bởi cán bộ có thẩm quyền");
        }

        await identityDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "USER_PASSWORD_RESET_BY_AUTHORITY",
            "UserAccount",
            user.Id.ToString(),
            afterState: new { RevokedSessionsCount = activeSessions.Count },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<RolePermissionSummaryDto>> GetRolesWithPermissionsAsync(
        CancellationToken cancellationToken = default)
    {
        var roles = await identityDb.Roles
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .ToListAsync(cancellationToken);

        var rolePermissions = await (
            from rp in identityDb.RolePermissions.AsNoTracking()
            join p in identityDb.Permissions.AsNoTracking() on rp.PermissionId equals p.Id
            select new { rp.RoleId, p.Code })
            .ToListAsync(cancellationToken);

        var userCounts = await identityDb.UserRoles
            .AsNoTracking()
            .GroupBy(ur => ur.RoleId)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count, cancellationToken);

        var permsLookup = rolePermissions.ToLookup(x => x.RoleId, x => x.Code);

        return roles.Select(r => new RolePermissionSummaryDto(
            RoleId: r.Id,
            RoleCode: r.Name!,
            DisplayName: r.DisplayName,
            DefaultScopeSummary: r.DefaultScopeSummary,
            AssignedUsersCount: userCounts.GetValueOrDefault(r.Id, 0),
            PermissionCodes: permsLookup[r.Id].OrderBy(c => c).ToList())).ToList();
    }

    public async Task UpdateRolePermissionsAsync(
        UpdateRolePermissionsCommand command,
        CancellationToken cancellationToken = default)
    {
        var normalizedRole = NormalizeKey(command.RoleCode.Trim());
        var role = await identityDb.Roles
            .FirstOrDefaultAsync(r => r.NormalizedName == normalizedRole, cancellationToken)
            ?? throw new NotFoundAppException($"Không tìm thấy vai trò '{command.RoleCode}'.");

        var requestedCodes = command.PermissionCodes
            .Select(c => c.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Enforce Domain Separation-of-Duties Guard (04_RBAC_PERMISSION_MATRIX.md Section 4)
        PermissionCatalog.ValidateRolePermissionsAssignment(role.Name!, requestedCodes);

        // Protect SystemAdmin from locking out role management itself
        if (string.Equals(role.Name, SystemRoles.SystemAdmin, StringComparison.OrdinalIgnoreCase))
        {
            Guard.Ensure(
                requestedCodes.Contains(PermissionCatalog.Identity.ManageRolesAndPermissions, StringComparer.OrdinalIgnoreCase)
                && requestedCodes.Contains(PermissionCatalog.Identity.ManageStaffAccounts, StringComparer.OrdinalIgnoreCase),
                "RBAC_ADMIN_CORE_PERMISSIONS_REQUIRED",
                "Không thể gỡ quyền quản trị tài khoản/vai trò cốt lõi khỏi vai trò ADMIN.");
        }

        var allPermissions = await identityDb.Permissions
            .Where(p => requestedCodes.Contains(p.Code))
            .ToListAsync(cancellationToken);

        Guard.Ensure(
            allPermissions.Count == requestedCodes.Count,
            "RBAC_UNKNOWN_PERMISSION_CODE",
            "Danh sách quyền cập nhật có chứa mã quyền không tồn tại trong hệ thống.");

        var existingLinks = await identityDb.RolePermissions
            .Where(rp => rp.RoleId == role.Id)
            .ToListAsync(cancellationToken);

        var existingPermIds = existingLinks.Select(x => x.PermissionId).ToHashSet();
        var oldCodes = await identityDb.Permissions
            .Where(p => existingPermIds.Contains(p.Id))
            .Select(p => p.Code)
            .OrderBy(c => c)
            .ToListAsync(cancellationToken);

        identityDb.RolePermissions.RemoveRange(existingLinks);

        var now = clock.BusinessNow;
        var actor = currentUser.UserName ?? "system";
        foreach (var perm in allPermissions)
        {
            identityDb.RolePermissions.Add(RolePermission.Create(role.Id, perm.Id, now, actor));
        }

        await identityDb.SaveChangesAsync(cancellationToken);

        await auditService.RecordAsync(
            "ROLE_PERMISSIONS_UPDATED",
            "Role",
            role.Name!,
            beforeState: new { Permissions = oldCodes },
            afterState: new { Permissions = requestedCodes.OrderBy(c => c).ToList() },
            reason: command.Reason,
            cancellationToken: cancellationToken);
    }

    private IQueryable<ApplicationUser> ApplyActorVisibilityScopeFilter(
        IQueryable<ApplicationUser> usersQuery,
        UserDataScopeContext actorScope)
    {
        var canSeeAllStaffAndTech = currentUser.HasPermission(PermissionCatalog.Identity.ManageStaffAccounts)
                                    || currentUser.HasPermission(PermissionCatalog.Identity.AssignInvigilatorRole);
        var canSeeAllStudents = currentUser.HasPermission(PermissionCatalog.Identity.CreateStudentAccounts)
                                && actorScope.HasInstitutionWideStudentManage;
        var canSeeHomeroomStaff = currentUser.HasPermission(PermissionCatalog.Identity.AssignHomeroomRole);
        var canSeeFacultyStaff = currentUser.HasPermission(PermissionCatalog.Identity.ManageFacultyAccounts)
                                 && actorScope.FacultyIds.Count > 0;
        var canSeeHomeroomStudents = currentUser.HasPermission(PermissionCatalog.Identity.CreateStudentAccounts)
                                     && !actorScope.HasInstitutionWideStudentManage
                                     && actorScope.HomeroomClassIds.Count > 0;

        if (canSeeAllStaffAndTech && canSeeAllStudents)
        {
            return usersQuery;
        }

        var facultyIds = actorScope.FacultyIds.ToList();
        var classIds = actorScope.HomeroomClassIds.ToList();

        return usersQuery.Where(u =>
            (canSeeAllStaffAndTech && (u.Category == AccountCategory.Staff || u.Category == AccountCategory.Technical))
            || (canSeeHomeroomStaff && u.Category == AccountCategory.Staff)
            || (canSeeAllStudents && u.Category == AccountCategory.Student)
            || (canSeeFacultyStaff
                && u.Category == AccountCategory.Staff
                && identityDb.UserDataScopes.Any(s =>
                    s.UserId == u.Id
                    && s.IsActive
                    && s.ScopeType == DataScopeType.Faculty
                    && s.TargetEntityId != null
                    && facultyIds.Contains(s.TargetEntityId.Value)))
            || (canSeeHomeroomStudents
                && u.Category == AccountCategory.Student
                && identityDb.UserDataScopes.Any(s =>
                    s.UserId == u.Id
                    && s.IsActive
                    && s.ScopeType == DataScopeType.Class
                    && s.TargetEntityId != null
                    && classIds.Contains(s.TargetEntityId.Value))));
    }

    private async Task<ApplicationUser> GetTargetUserWithinActorScopeAsync(
        Guid targetUserId,
        UserDataScopeContext actorScope,
        CancellationToken cancellationToken)
    {
        var exists = await identityDb.Users.AnyAsync(u => u.Id == targetUserId, cancellationToken);
        if (!exists)
        {
            throw new NotFoundAppException("Không tìm thấy tài khoản mục tiêu.");
        }

        var visibleUser = await ApplyActorVisibilityScopeFilter(identityDb.Users, actorScope)
            .FirstOrDefaultAsync(u => u.Id == targetUserId, cancellationToken);

        if (visibleUser is null)
        {
            throw new ForbiddenAccessException(
                "Tài khoản này nằm ngoài phạm vi đơn vị/lớp bạn được phép quản lý.");
        }

        return visibleUser;
    }

    /// <summary>
    /// Loads an account the actor may reset or enable/disable. List visibility alone is not enough:
    /// AccountDelegationPolicy.CanManageAccount decides.
    /// </summary>
    private async Task<ApplicationUser> GetTargetUserUnderActorManagementAsync(
        Guid targetUserId,
        UserDataScopeContext actorScope,
        CancellationToken cancellationToken)
    {
        var user = await GetTargetUserWithinActorScopeAsync(targetUserId, actorScope, cancellationToken);

        var targetRoles = (await GetUserRoleCodesAsync(user.Id, cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var targetScopes = await identityDb.UserDataScopes
            .AsNoTracking()
            .Where(s => s.UserId == user.Id && s.IsActive)
            .ToListAsync(cancellationToken);

        var canManage = AccountDelegationPolicy.CanManageAccount(
            currentUser.Permissions,
            actorScope.FacultyIds,
            actorScope.HomeroomClassIds,
            actorScope.HasInstitutionWideStudentManage,
            user.Category,
            targetRoles,
            GetScopeTargetIds(targetScopes, DataScopeType.Faculty),
            GetScopeTargetIds(targetScopes, DataScopeType.Class));

        if (!canManage)
        {
            throw new ForbiddenAccessException(
                "Bạn không có thẩm quyền đặt lại mật khẩu hoặc khóa/mở tài khoản này.");
        }

        return user;
    }

    private static bool IsSameScope(UserDataScope existing, ScopeAssignmentSpec requested)
        => existing.ScopeType == requested.ScopeType && existing.TargetEntityId == requested.TargetEntityId;

    private static HashSet<Guid> GetScopeTargetIds(IEnumerable<UserDataScope> scopes, DataScopeType scopeType)
        => scopes
            .Where(s => s.ScopeType == scopeType && s.TargetEntityId.HasValue)
            .Select(s => s.TargetEntityId!.Value)
            .ToHashSet();

    private async Task EnsureNotRemovingLastActiveAdminAsync(Guid targetAdminUserId, CancellationToken cancellationToken)
    {
        var otherActiveAdminsCount = await (
            from ur in identityDb.UserRoles.AsNoTracking()
            join r in identityDb.Roles.AsNoTracking() on ur.RoleId equals r.Id
            join u in identityDb.Users.AsNoTracking() on ur.UserId equals u.Id
            where r.NormalizedName == SystemRoles.SystemAdmin
                  && u.Status == AccountStatus.Active
                  && u.Id != targetAdminUserId
            select u.Id)
            .CountAsync(cancellationToken);

        Guard.Ensure(
            otherActiveAdminsCount > 0,
            "LAST_ACTIVE_ADMIN_PROTECTED",
            "Không thể vô hiệu hóa hoặc gỡ quyền của Quản trị viên hệ thống duy nhất đang hoạt động.");
    }

    private static UserDataScopeContext BuildDataScopeContext(
        ApplicationUser user,
        IReadOnlySet<string> roleCodes,
        IReadOnlyCollection<UserDataScope> activeScopes)
    {
        var facultyIds = activeScopes
            .Where(s => s.ScopeType == DataScopeType.Faculty && s.TargetEntityId.HasValue)
            .Select(s => s.TargetEntityId!.Value)
            .ToHashSet();

        var homeroomClassIds = activeScopes
            .Where(s => s.ScopeType == DataScopeType.Class && s.TargetEntityId.HasValue)
            .Select(s => s.TargetEntityId!.Value)
            .ToHashSet();

        var courseOfferingIds = activeScopes
            .Where(s => s.ScopeType == DataScopeType.CourseOffering && s.TargetEntityId.HasValue)
            .Select(s => s.TargetEntityId!.Value)
            .ToHashSet();

        var sessionRoomIds = activeScopes
            .Where(s => s.ScopeType == DataScopeType.SessionRoom && s.TargetEntityId.HasValue)
            .Select(s => s.TargetEntityId!.Value)
            .ToHashSet();

        var selfScopeEntityId = activeScopes
            .FirstOrDefault(s => s.ScopeType == DataScopeType.Self && s.TargetEntityId.HasValue)
            ?.TargetEntityId;

        return new UserDataScopeContext(
            HasInstitutionWideAcademicRead: roleCodes.Contains(SystemRoles.BoardOfDirectors) || roleCodes.Contains(SystemRoles.AcademicAffairs),
            HasInstitutionWideAcademicManage: roleCodes.Contains(SystemRoles.AcademicAffairs),
            HasInstitutionWideStudentManage: roleCodes.Contains(SystemRoles.StudentAffairs),
            FacultyIds: facultyIds,
            HomeroomClassIds: homeroomClassIds,
            AssignedCourseOfferingIds: courseOfferingIds,
            InvigilatorSessionRoomIds: sessionRoomIds,
            SelfStudentId: user.Category == AccountCategory.Student ? (selfScopeEntityId ?? user.Id) : null,
            SelfStaffId: user.Category == AccountCategory.Staff ? (selfScopeEntityId ?? user.Id) : null,
            SelfLecturerId: roleCodes.Contains(SystemRoles.Lecturer) ? (selfScopeEntityId ?? user.Id) : null);
    }

    private async Task<IReadOnlyList<string>> GetUserRoleCodesAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await (
            from ur in identityDb.UserRoles.AsNoTracking()
            join r in identityDb.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where ur.UserId == userId
            orderby r.Name
            select r.Name!)
            .ToListAsync(cancellationToken);
    }

    private async Task<ApplicationRole> EnsureRoleExistsAsync(string roleCode, CancellationToken cancellationToken)
    {
        var normalized = NormalizeKey(roleCode);
        var existing = await identityDb.Roles
            .FirstOrDefaultAsync(r => r.NormalizedName == normalized, cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        var meta = SystemRoles.Metadata.FirstOrDefault(m =>
                       string.Equals(m.Code, roleCode, StringComparison.OrdinalIgnoreCase))
                   ?? new RoleMetadata(normalized, normalized, "Phạm vi theo phân quyền");

        var created = new ApplicationRole
        {
            Id = Guid.NewGuid(),
            Name = meta.Code,
            NormalizedName = NormalizeKey(meta.Code),
            DisplayName = meta.DisplayName,
            DefaultScopeSummary = meta.DefaultScopeSummary,
            ConcurrencyStamp = Guid.NewGuid().ToString("N"),
            IsSystemRole = true
        };
        identityDb.Roles.Add(created);
        await identityDb.SaveChangesAsync(cancellationToken);
        return created;
    }

    private async Task<(int MaxAttempts, int LockoutMinutes, int SessionTimeoutMinutes)> LoadAuthPoliciesAsync(
        CancellationToken cancellationToken)
    {
        int maxAttempts = 5;
        int lockoutMinutes = 15;
        int sessionTimeoutMinutes = 30;

        try
        {
            var configs = await auditDb.BusinessConfigurations
                .AsNoTracking()
                .Where(c => c.Key == "Auth.LockoutPolicy" || c.Key == "Auth.SessionTimeoutMinutes")
                .ToListAsync(cancellationToken);

            var timeoutCfg = configs.FirstOrDefault(c => c.Key == "Auth.SessionTimeoutMinutes");
            if (timeoutCfg is not null && int.TryParse(timeoutCfg.ValueJson.Trim('"'), out var parsedTimeout) && parsedTimeout >= 5)
            {
                sessionTimeoutMinutes = parsedTimeout;
            }

            var lockoutCfg = configs.FirstOrDefault(c => c.Key == "Auth.LockoutPolicy");
            if (lockoutCfg is not null)
            {
                using var doc = JsonDocument.Parse(lockoutCfg.ValueJson);
                if (doc.RootElement.TryGetProperty("maxFailedAttempts", out var maxProp) && maxProp.TryGetInt32(out var m) && m >= 3)
                {
                    maxAttempts = m;
                }

                if (doc.RootElement.TryGetProperty("lockoutMinutes", out var minProp) && minProp.TryGetInt32(out var lm) && lm >= 1)
                {
                    lockoutMinutes = lm;
                }
            }
        }
        catch
        {
            // Fallback to confirmed SRS defaults (5 attempts / 15 minutes / 30 minutes)
        }

        return (maxAttempts, lockoutMinutes, sessionTimeoutMinutes);
    }

    private async Task RecordAuthAuditAsync(
        Guid? actorUserId,
        string actorIdentifier,
        string action,
        string objectId,
        string? reason,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        var entry = Domain.Audit.AuditLog.Create(
            actorUserId,
            string.IsNullOrWhiteSpace(actorIdentifier) ? "anonymous" : actorIdentifier,
            action,
            "Authentication",
            string.IsNullOrWhiteSpace(objectId) ? "unknown" : objectId,
            clock.BusinessNow,
            reason: reason,
            ipAddress: ipAddress,
            correlationId: correlationContext.CorrelationId);

        auditDb.AuditLogs.Add(entry);
        await auditDb.SaveChangesAsync(cancellationToken);
    }

    private Guid RequireAuthenticatedUserId()
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            throw new UnauthorizedAppException();
        }

        return currentUser.UserId.Value;
    }

    private static string NormalizeKey(string value) => value.Trim().ToUpperInvariant();
}
