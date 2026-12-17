using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Grade;

/// <summary>
/// Bounded DbContext for the Grade & Appeal Management schema ([Grade]).
/// Slices 4, 6 & 7 populate GradeSheets, GradeEntries, GradeChangeHistories, GradeAttempts, StudentCourseResults, GradeAppeals, and GradeCorrectionRequests.
/// </summary>
public sealed class GradeDbContext(
    DbContextOptions<GradeDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Grade;
}
