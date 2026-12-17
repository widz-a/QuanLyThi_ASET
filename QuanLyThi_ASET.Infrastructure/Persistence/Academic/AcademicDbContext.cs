using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

/// <summary>
/// Bounded DbContext for the Academic Management schema ([Academic]).
/// Slice 3 populates AcademicYears, Semesters, Subjects, CourseOfferings, CourseOfferingStudents (snapshot), and CourseOfferingLecturers.
/// </summary>
public sealed class AcademicDbContext(
    DbContextOptions<AcademicDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Academic;
}
