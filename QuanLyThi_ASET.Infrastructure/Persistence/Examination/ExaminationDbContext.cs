using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Infrastructure.Persistence.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Examination;

/// <summary>
/// Bounded DbContext for the Examination & Registration schema ([Examination]).
/// Slices 5 & 6 populate Exams, SubjectExams, ExamSessions, ExamRooms, SessionRooms, ExamCandidates, InvigilatorAssignments, AttendanceRecords, IncidentReports, and Registration tables.
/// </summary>
public sealed class ExaminationDbContext(
    DbContextOptions<ExaminationDbContext> options,
    SharedSqlConnectionHolder? connectionHolder = null)
    : BoundedDbContextBase(options, connectionHolder)
{
    public override string SchemaName => DatabaseSchemas.Examination;
}
