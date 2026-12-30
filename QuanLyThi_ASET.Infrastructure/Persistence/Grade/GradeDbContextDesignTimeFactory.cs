using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Grade;

/// <summary>
/// Design-time factory for EF Core CLI migrations on <see cref="GradeDbContext"/> ([Grade] schema).
/// </summary>
public sealed class GradeDbContextDesignTimeFactory : IDesignTimeDbContextFactory<GradeDbContext>
{
    public GradeDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ASET_DESIGNTIME_SQL")
            ?? "Server=localhost;Database=QuanLyThi_ASET;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        var optionsBuilder = new DbContextOptionsBuilder<GradeDbContext>();
        optionsBuilder.UseSqlServer(
            connectionString,
            sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Grade);
                sql.MigrationsAssembly(typeof(DependencyInjection).Assembly.FullName);
            });

        return new GradeDbContext(optionsBuilder.Options);
    }
}
