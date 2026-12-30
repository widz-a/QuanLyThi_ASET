using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using QuanLyThi_ASET.Application.Abstractions;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Infrastructure.Persistence.Seed;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

/// <summary>
/// Stage-1 adapter for <see cref="IComponentGradeReadProvider"/> prior to Slice 4 ([Grade] module) (DEC-ADR-016 PROP-1.3):
/// - In Production (or whenever demo seed is disabled): strictly returns empty (i.e., <c>(null, false)</c>) so missing
///   component grades are 100% honestly classified as <see cref="EligibilityClassification.NeedsData"/>.
/// - In Development (with <c>Seed:EnableDevelopmentDemoAccounts = true</c>): provides deterministic read-only sample BP scores
///   ONLY for the single demo Course Offering <c>HP-CTDL-261-B8</c> (clearly tagged with <c>IsDevelopmentDemoSample = true</c>)
///   so reviewers can test Homeroom final approval &amp; Excel/PDF snapshot export, while <c>HP-PTTKHT-261-B7</c> remains empty to
///   showcase <c>NeedsData</c> blocking.
/// - Replaced seamlessly by <c>GradeModuleComponentGradeReadProvider</c> in Slice 4 with zero changes to Slice 3D code.
/// </summary>
public sealed class PreGradeModuleComponentGradeReadProvider(
    AcademicDbContext academicDb,
    IHostEnvironment environment,
    IConfiguration configuration) : IComponentGradeReadProvider
{
    private static readonly decimal[] DemoSampleBpCycle = [8.5m, 7.0m, 6.5m, 4.5m];

    public async Task<IReadOnlyDictionary<Guid, StudentComponentGradeSnapshotDto>> GetComponentGradesForCourseOfferingAsync(
        Guid courseOfferingId,
        CancellationToken cancellationToken = default)
    {
        if (!environment.IsDevelopment()
            || environment.IsProduction()
            || !configuration.GetValue("Seed:EnableDevelopmentDemoAccounts", false)
            || courseOfferingId != IdentityCatalogAndDemoSeeder.DemoCourseOfferingId)
        {
            return new Dictionary<Guid, StudentComponentGradeSnapshotDto>();
        }

        var roster = await academicDb.CourseOfferingStudents
            .AsNoTracking()
            .Where(s => s.CourseOfferingId == courseOfferingId && s.EnrollmentStatus == RosterEnrollmentStatus.Active)
            .OrderBy(s => s.RosterOrderNumber)
            .ToListAsync(cancellationToken);

        var result = new Dictionary<Guid, StudentComponentGradeSnapshotDto>(roster.Count);
        for (int i = 0; i < roster.Count; i++)
        {
            var student = roster[i];
            var sampleBp = DemoSampleBpCycle[i % DemoSampleBpCycle.Length];
            result[student.StudentId] = new StudentComponentGradeSnapshotDto(
                StudentId: student.StudentId,
                RoundedBp: sampleBp,
                IsFacultyConfirmed: true,
                IsDevelopmentDemoSample: true);
        }

        return result;
    }
}
