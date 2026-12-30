using Microsoft.EntityFrameworkCore;
using QuanLyThi_ASET.Application.Abstractions;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Grade;

/// <summary>
/// Production cross-module adapter connecting Slice 4 ([Grade].[GradeSheets] &amp; [Grade].[GradeEntries])
/// directly into Slice 3D Exam Eligibility Assessment (FR-ELG-001, FR-ELG-003, DEC-ADR-016 PROP-1.3, DEC-ADR-020 #1).
/// Seamless drop-in replacement for <c>PreGradeModuleComponentGradeReadProvider</c> requiring zero changes to Slice 3D.
/// </summary>
public sealed class GradeModuleComponentGradeReadProvider(GradeDbContext gradeDb) : IComponentGradeReadProvider
{
    public async Task<IReadOnlyDictionary<Guid, StudentComponentGradeSnapshotDto>> GetComponentGradesForCourseOfferingAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default)
    {
        var rows = await (
            from sheet in gradeDb.GradeSheets.AsNoTracking()
            join entry in gradeDb.GradeEntries.AsNoTracking() on sheet.Id equals entry.GradeSheetId
            where sheet.CourseOfferingId == courseOfferingId
                  && entry.CourseOfferingId == courseOfferingId
                  && entry.IsActiveInRoster
            select new StudentComponentGradeSnapshotDto(
                entry.StudentId,
                entry.RoundedBp,
                entry.IsFacultyConfirmed,
                false))
            .ToListAsync(cancellationToken);

        var result = new Dictionary<Guid, StudentComponentGradeSnapshotDto>(rows.Count);
        foreach (var row in rows)
        {
            result[row.StudentId] = row;
        }

        return result;
    }
}
