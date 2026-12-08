using Asp.Versioning;
using Asp.Versioning.Builder;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using ScreenManagerService.Api.Authentication;
using ScreenManagerService.Api.Common;
using ScreenManagerService.Api.Endpoints;
using ScreenManagerService.Api.Endpoints.Assets;
using ScreenManagerService.Api.Endpoints.Commands;
using ScreenManagerService.Api.Endpoints.Heartbeat;
using ScreenManagerService.Api.Endpoints.Screens;
using ScreenManagerService.Api.ExceptionHandling;
using ScreenManagerService.Api.Extensions;
using ScreenManagerService.Application.DependencyInjection;
using ScreenManagerService.Infrastructure.DependencyInjection;
using ScreenManagerService.Infrastructure.Persistence;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args: args);

// OpenTelemetry: sends logs, traces and metrics to an Aspire dashboard.
// Only switched on when OTEL_EXPORTER_OTLP_ENDPOINT is set, so nothing changes where it is not set.
// The service name comes from OTEL_SERVICE_NAME.
bool hasOtlpEndpoint = !string.IsNullOrWhiteSpace(value: builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

if (hasOtlpEndpoint)
{
        builder.Logging.AddOpenTelemetry(configure: logging =>
        {
                // Shows the finished log text, not only the template.
                logging.IncludeFormattedMessage = true;
                logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
                // Traces: one per incoming request, plus the calls we make to other services.
                .WithTracing(configure: tracing => tracing
                        .AddAspNetCoreInstrumentation()
                        .AddHttpClientInstrumentation())
                // Metrics: request counts, durations and so on.
                .WithMetrics(configure: metrics => metrics
                        .AddAspNetCoreInstrumentation()
                        .AddHttpClientInstrumentation())
                // Sends everything to the address in OTEL_EXPORTER_OTLP_ENDPOINT.
                .UseOtlpExporter();
}

// Register RFC 7807 ProblemDetails serialization and our custom IExceptionHandler before endpoint/middleware setup
// so every downstream failure (domain, validation, or unhandled) produces a uniform ProblemDetails payload.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Configure URL-segment API versioning (/api/v1/...) with OpenAPI explorer integration.
// GroupNameFormat = "'v'VVV" formats v1.0 as "v1" and SubstituteApiVersionInUrl replaces {version:apiVersion} in Swagger/OpenAPI paths.
// Pros: AssumeDefaultVersionWhenUnspecified = true prevents unversioned tooling or legacy callers from failing immediately.
// Cons: Unversioned route drift silently falls back to v1 instead of failing fast with an explicit version error.
builder.Services.AddApiVersioning(setupAction: options =>
{
        options.DefaultApiVersion = new ApiVersion(majorVersion: 1);
        options.AssumeDefaultVersionWhenUnspecified = true;
        options.ReportApiVersions = true;
}).AddApiExplorer(setupAction: options =>
{
        options.GroupNameFormat = "'v'VVV";
        options.SubstituteApiVersionInUrl = true;
}).AddOpenApi();

// Wire reverse-proxy forwarded headers, fail-closed CORS, dual JWT/ScreenToken auth, Application use cases, and EF Core persistence.
builder.Services.AddScreenManagerReverseProxyAndCors(configuration: builder.Configuration);
builder.Services.AddScreenManagerAuth(configuration: builder.Configuration);
builder.Services.AddScreenManagerApplication(configuration: builder.Configuration);
builder.Services.AddScreenManagerInfrastructure(configuration: builder.Configuration);

WebApplication app = builder.Build();

// Optionally run pending EF Core migrations at startup when Database:AutoMigrate=true (typically Docker Compose).
if (app.Configuration.GetValue<bool>(key: ApiConstants.AUTO_MIGRATE_KEY))
{
        await ApplyMigrationsWithRetryAsync(app: app);
}

// Middleware pipeline order is security- and routing-critical:
// 1. ForwardedHeaders + PathBase + CORS must run first so UseRateLimiter/ClientIpResolver, routing, and browser
//    preflight/responses see the true client IP (not the reverse-proxy bridge IP), mounted sub-path, and CORS headers.
// 2. UseExceptionHandler wraps rate limiting, authentication, authorization, and endpoints so any thrown exception
//    is converted to RFC 7807 ProblemDetails (GlobalExceptionHandler re-applies CORS headers because ExceptionHandlerMiddleware clears them).
// 3. UseRateLimiter executes before authentication/endpoints to shed anonymous enrollment floods (429) before DB or crypto work.
// 4. UseAuthentication populates HttpContext.User (via JWT or ScreenToken) before UseAuthorization evaluates policies.
app.UseScreenManagerReverseProxyAndCors(configuration: builder.Configuration);
app.UseExceptionHandler();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Expose OpenAPI JSON and interactive Swagger UI in Development, Staging, or when explicitly enabled via Swagger:Enabled.
bool enableSwagger = app.Environment.IsDevelopment()
        || app.Environment.IsStaging()
        || app.Configuration.GetValue<bool>("Swagger:Enabled");

if (enableSwagger)
{
        app.MapOpenApi().WithDocumentPerVersion();
        app.UseSwaggerUI(setupAction: options => options.SwaggerEndpoint(url: "../openapi/v1.json", name: "ScreenManagerService v1"));
}

// Build the shared v1 version set used across every Minimal API endpoint group.
ApiVersionSet versionSet = app.NewApiVersionSet()
        .HasApiVersion(apiVersion: new ApiVersion(majorVersion: 1))
        .ReportApiVersions()
        .Build();

// Map all feature endpoint groups under their versioned route prefixes.
app.MapHealthEndpoints(versionSet: versionSet);
app.MapScreenEndpoints(versionSet: versionSet);
app.MapHeartbeatEndpoints(versionSet: versionSet);
app.MapCommandEndpoints(versionSet: versionSet);
app.MapAssetEndpoints(versionSet: versionSet);

app.Run();

// Non-standard startup migration pattern: applies EF Core Database.MigrateAsync() in-app with a 5-attempt retry loop
// (3-second delay between attempts) when Database:AutoMigrate is enabled.
// What we gain (Pros): Self-healing Docker Compose startup when SQL Server finishes booting after the API container, without external init-container orchestration.
// What we lose (Cons): Multiple API replicas starting simultaneously can race on schema migrations unless Database:AutoMigrate is disabled in scaled environments.
static async Task ApplyMigrationsWithRetryAsync(WebApplication app)
{
        const int MAX_ATTEMPTS = 5;
        for (int attempt = 1; attempt <= MAX_ATTEMPTS; attempt++)
        {
                try
                {
                        // Create a fresh async scope per attempt so a transient connection failure does not leave a poisoned DbContext.
                        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
                        ScreenManagerDbContext dbContext = scope.ServiceProvider.GetRequiredService<ScreenManagerDbContext>();
                        await dbContext.Database.MigrateAsync();
                        return;
                }
                catch (Exception ex) when (attempt < MAX_ATTEMPTS)
                {
                        // Log and back off before the next attempt; the final attempt (attempt == MAX_ATTEMPTS) lets the exception propagate and fail fast.
                        app.Logger.LogWarning(
                                exception: ex,
                                message: "Database migration attempt {Attempt}/{MaxAttempts} failed; retrying.",
                                attempt,
                                MAX_ATTEMPTS);
                        await Task.Delay(delay: TimeSpan.FromSeconds(seconds: 3));
                }
        }
}

/// <summary>
/// Public marker type exposing the top-level <c>Program</c> assembly to integration tests via
/// <c>WebApplicationFactory&lt;ScreenManagerApiMarker&gt;</c>.
/// </summary>
/// <remarks>
/// Non-standard testability marker: Uses an explicit <c>public partial class ScreenManagerApiMarker</c> instead of
/// relying on <c>InternalsVisibleTo</c> for the compiler-generated internal <c>Program</c> class.
/// <para>What we gain (Pros): Integration test projects can reference the host entry point cleanly with zero <c>AssemblyInfo</c> or <c>.csproj</c> internals exposure. What we lose (Cons): Adds an empty public marker type solely for test-host discovery.</para>
/// </remarks>
public partial class ScreenManagerApiMarker;
