using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Identity;

/// <summary>
/// Bounded DbContext for the Identity & Authorization schema ([Identity]).
/// Slice 1 populates Users, Roles, Permissions, UserRoles, RolePermissions, UserDataScopes, and UserSessions.
/// </summary>
public sealed class IdentityDbContext(
    DbContextOptions<IdentityDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Identity;
}
