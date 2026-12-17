using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.RateLimiting;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Localization;
using QuanLyThi_ASET.Application;
using QuanLyThi_ASET.Application.Features.Identity;
using QuanLyThi_ASET.Infrastructure;
using QuanLyThi_ASET.Infrastructure.Logging;
using QuanLyThi_ASET.Infrastructure.Persistence;
using QuanLyThi_ASET.Infrastructure.Security;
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

// 4. Cookie Authentication + Live Session & Revocation Validation (FR-IAM-001, FR-IAM-009)
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.Cookie.Name = "ASET.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/dang-nhap";
        options.AccessDeniedPath = "/truy-cap-bi-tu-choi";
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);

        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = async context =>
            {
                var principal = context.Principal;
                var rawId = principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var sessionKey = principal?.FindFirst(ScopedCurrentUserContext.SessionKeyClaimType)?.Value;
                var securityStamp = principal?.FindFirst(ScopedCurrentUserContext.SecurityStampClaimType)?.Value;

                if (!Guid.TryParse(rawId, out var userId) || string.IsNullOrWhiteSpace(sessionKey))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                var identityService = context.HttpContext.RequestServices.GetRequiredService<IIdentityAccountService>();
                var validated = await identityService.ValidateAndHydrateSessionAsync(
                    userId,
                    sessionKey,
                    securityStamp,
                    context.HttpContext.RequestAborted);

                if (validated is null || !validated.IsValid)
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    return;
                }

                context.HttpContext.Items[CorrelationAndSecurityHeadersMiddleware.ValidatedSessionItemKey] = validated;
            }
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, SessionRevalidatingAuthStateProvider>();

// 5. Blazor Web App + Radzen UI + Per-action Scoped Dispatcher
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddRadzenComponents();
builder.Services.AddScoped<IAppDispatcher, AppDispatcher>();

// 6. Baseline HTTP Rate Limiting (SRS Section 5.2)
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

// 7. Apply EF Core Migrations & Seed Confirmed Baseline Metadata / Dev Demo Accounts on Startup when enabled
if (!Microsoft.EntityFrameworkCore.EF.IsDesignTime && app.Configuration.GetValue("Database:AutoMigrateOnStartup", true))
{
    await DatabaseInitializer.InitializeDatabaseAsync(app.Services);
}

// 8. HTTP Pipeline
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(viCulture),
    SupportedCultures = [viCulture],
    SupportedUICultures = [viCulture]
});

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

app.UseAuthentication();
app.UseMiddleware<CorrelationAndSecurityHeadersMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();

// 9. Static POST Logout Endpoint (revokes [Identity].[UserSessions], writes AuditLog, clears cookie)
app.MapPost("/tai-khoan/dang-xuat", async (HttpContext httpContext, IMediator mediator) =>
{
    var rawId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    Guid? userId = Guid.TryParse(rawId, out var parsed) ? parsed : null;
    var sessionKey = httpContext.User.FindFirst(ScopedCurrentUserContext.SessionKeyClaimType)?.Value;
    var ip = httpContext.Connection.RemoteIpAddress?.ToString();

    await mediator.Send(new LogoutSessionCommand(userId, sessionKey, ip), httpContext.RequestAborted);
    await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("/dang-nhap?logout=1");
});

// 10. Structured Health Check Endpoint (SQL Server, SMTP, Background Worker)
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
