using Microsoft.AspNetCore.Builder;
using Serilog;
using Serilog.Events;

namespace QuanLyThi_ASET.Infrastructure.Logging;

/// <summary>
/// Configures structured Serilog application logging to Console and rolling File (05_TECHNICAL_ARCHITECTURE.md Section 9).
/// Kept strictly separate from business [Audit].[AuditLogs].
/// </summary>
public static class SerilogSetup
{
    public static void ConfigureHostLogging(WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((context, services, loggerConfiguration) =>
        {
            loggerConfiguration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Warning)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Application", "QuanLyThi_ASET")
                .Enrich.WithProperty("Environment", context.HostingEnvironment.EnvironmentName)
                .WriteTo.Console(
                    outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] [{CorrelationId}] {Message:lj}{NewLine}{Exception}")
                .WriteTo.File(
                    path: Path.Combine(context.HostingEnvironment.ContentRootPath, "logs", "quanlythi-aset-.log"),
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: 14,
                    shared: true,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] [{CorrelationId}] {SourceContext} {Message:lj}{NewLine}{Exception}");
        });
    }
}
