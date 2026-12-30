using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Examination;

/// <summary>
/// Design-time factory for EF Core CLI migrations on <see cref="ExaminationDbContext"/> ([Examination] schema).
/// </summary>
public sealed class ExaminationDbContextDesignTimeFactory : IDesignTimeDbContextFactory<ExaminationDbContext>
{
    public ExaminationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ASET_DESIGNTIME_SQL")
            ?? "Server=localhost;Database=QuanLyThi_ASET;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        var optionsBuilder = new DbContextOptionsBuilder<ExaminationDbContext>();
        optionsBuilder.UseSqlServer(
            connectionString,
            sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Examination);
                sql.MigrationsAssembly(typeof(DependencyInjection).Assembly.FullName);
            });

        return new ExaminationDbContext(optionsBuilder.Options);
    }
}
