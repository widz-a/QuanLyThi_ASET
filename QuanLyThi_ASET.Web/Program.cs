using System.Globalization;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using QuanLyThi_ASET.Application;
using QuanLyThi_ASET.Infrastructure;
using QuanLyThi_ASET.Infrastructure.Logging;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Web.Components;
using QuanLyThi_ASET.Web.Security;
using QuanLyThi_ASET.Web.Services;
using Radzen;

var builder = WebApplication.CreateBuilder(args);

// 1. Structured Application Logging (Serilog to Console + Rolling File, separated from AuditLogs)
SerilogSetup.ConfigureHostLogging(builder);

// 2. Vietnamese Culture & Formatting (dd/MM/yyyy, HH:mm, decimal comma)
var viCulture = new CultureInfo("vi-VN");
CultureInfo.DefaultThreadCurrentCulture = viCulture;
CultureInfo.DefaultThreadCurrentUICulture = viCulture;

// 3. Clean Architecture Layer Registrations
builder.Services.AddHttpContextAccessor();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalHttpExceptionHandler>();

builder.Services.AddApplicationServices();
builder.Services.AddInfrastructureServices(builder.Configuration);

// 4. Blazor Web App + Radzen UI + Per-action Scoped Dispatcher
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddRadzenComponents();
builder.Services.AddScoped<IAppDispatcher, AppDispatcher>();

// 5. Baseline HTTP Rate Limiting (SRS Section 5.2)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "local",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 200,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(1)
            }));
});

var app = builder.Build();

// 6. Apply EF Core Migrations & Seed Confirmed Baseline BusinessConfigurations on Startup when enabled
if (!Microsoft.EntityFrameworkCore.EF.IsDesignTime && app.Configuration.GetValue("Database:AutoMigrateOnStartup", true))
{
    await DatabaseInitializer.InitializeDatabaseAsync(app.Services);
}

// 7. HTTP Pipeline
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(viCulture),
    SupportedCultures = [viCulture],
    SupportedUICultures = [viCulture]
});

app.UseMiddleware<CorrelationAndSecurityHeadersMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRateLimiter();
app.UseAntiforgery();

// 8. Structured Health Check Endpoint (SQL Server, SMTP, Background Worker)
app.MapHealthChecks("/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        var payload = new
        {
            status = report.Status.ToString(),
            totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 2),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                durationMs = Math.Round(e.Value.Duration.TotalMilliseconds, 2)
            })
        };
        await JsonSerializer.SerializeAsync(context.Response.Body, payload);
    }
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program;
