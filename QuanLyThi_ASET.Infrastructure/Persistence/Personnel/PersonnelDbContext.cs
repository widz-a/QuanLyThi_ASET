using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

/// <summary>
/// Bounded DbContext for the Personnel & Student Organization schema ([Personnel]) (ADR-009).
/// Slice 2 populates Faculties, Staff, Lecturers, Students, StudentStatusHistories, Classes, ClassMemberships, and HomeroomAssignments.
/// </summary>
public sealed class PersonnelDbContext(
    DbContextOptions<PersonnelDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Personnel;
}
