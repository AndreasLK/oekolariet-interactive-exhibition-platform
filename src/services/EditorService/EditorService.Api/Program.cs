using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using EditorService.Api.Authentication;
using EditorService.Api.ExceptionHandling;
using EditorService.Api.Middleware;
using EditorService.Application.DependencyInjection;
using EditorService.Infrastructure.DependencyInjection;
using EditorService.Infrastructure.Persistence;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

const string CORS_POLICY_NAME = "EditorUi";

var builder = WebApplication.CreateBuilder(args: args);

// Add services to the container.
string connectionString = builder.Configuration.GetConnectionString(name: "EditorDb")
        ?? throw new InvalidOperationException(message: "Connection string 'EditorDb' is missing.");

// Resolve the current authenticated request for downstream API calls.
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<ScreenManagerBearerHandler>();

builder.Services
        .AddApplication()
        .AddInfrastructure(
                connectionString: connectionString,
                configuration: builder.Configuration,
                configureScreenManagerClient: client => client
                        .AddHttpMessageHandler<ScreenManagerBearerHandler>()
                        .ConfigurePrimaryHttpMessageHandler(
                                () => new HttpClientHandler
                                {
                                        AllowAutoRedirect = false,
                                        UseCookies = false
                                }));


// FRA ERIK's AuthService: AddEditorAuthentication reads the JWT configuration from appsettings.json
// or environment variables, and configures JWT authentication for the API.
builder.Services.AddEditorAuthentication(configuration: builder.Configuration);


builder.Services.AddControllers(configure: options =>
{
        // Keep "Async" in action names, so nameof(GetGameAsync) works in CreatedAtAction.
        options.SuppressAsyncSuffixInActionNames = false;
});

// API versioning: which version is used, and where it is read from.
builder.Services
        .AddApiVersioning(setupAction: options =>
        {
                // Version 1.0 is used when nothing else is specified.
                options.DefaultApiVersion = new ApiVersion(majorVersion: 1, minorVersion: 0);

                // Every response gets the header "api-supported-versions", e.g. "1.0".
                options.ReportApiVersions = true;

                // The version is read from the URL, e.g. "v1" in /api/v1/games.
                options.ApiVersionReader = new UrlSegmentApiVersionReader();
        })
        // Makes [ApiVersion] and {version:apiVersion} work on the controllers.
        .AddMvc()
        // Lets OpenAPI and Swagger show the versions correctly.
        .AddApiExplorer(setupAction: options =>
        {
                // Groups the endpoints as "v1", "v2", ... based on [ApiVersion] on the controllers.
                options.GroupNameFormat = "'v'VVV";

                // Shows /api/v1/games in Swagger instead of /api/v{version}/games.
                options.SubstituteApiVersionInUrl = true;
        })
        // Creates one OpenAPI document per API version, e.g. /openapi/v1.json.
        // The versions are found automatically from [ApiVersion], so a new V2 controller
        // gets its own document without changing anything here.
        // Title and description come from <AssemblyTitle> and <Description> in EditorService.Api.csproj.
        .AddOpenApi(configureOptions: options =>
        {
                // Format of the documentation file (the OpenAPI standard), not the API version.
                options.Document.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_0;
        });

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// Health check: lets Docker ask "are you alive?" on /health.
builder.Services.AddHealthChecks();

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

// Trust X-Forwarded-* headers from reverse proxies (e.g. Nginx Proxy Manager) on Docker networks.
builder.Services.Configure<ForwardedHeadersOptions>(configureOptions: options =>
{
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto
                | ForwardedHeaders.XForwardedHost
                | ForwardedHeaders.XForwardedPrefix;
        options.ForwardLimit = null;
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
});

// CORS: lets the editor UI, which runs in the browser on another origin, call this API.
// Origins come from appsettings or environment variables, and fail closed when unconfigured.
bool allowAnyOrigin = builder.Configuration.GetValue<bool>(key: "Cors:AllowAnyOrigin");
string[] allowedOrigins = (builder.Configuration.GetSection(key: "Cors:AllowedOrigins").Get<string[]>() ?? [])
        .Where(predicate: origin => !string.IsNullOrWhiteSpace(value: origin))
        .Select(selector: origin => origin.Trim().TrimEnd(trimChar: '/'))
        .Distinct(comparer: StringComparer.OrdinalIgnoreCase)
        .ToArray();
bool hasWildcardOrigin = allowedOrigins.Contains(value: "*", comparer: StringComparer.Ordinal);

builder.Services.AddCors(setupAction: options =>
{
        options.AddPolicy(name: CORS_POLICY_NAME, configurePolicy: policy =>
        {
                if (allowAnyOrigin || hasWildcardOrigin)
                {
                        policy.AllowAnyOrigin();
                }
                else if (allowedOrigins.Length > 0)
                {
                        policy.WithOrigins(origins: allowedOrigins);
                }

                policy.AllowAnyHeader()                                 // Needed for the X-Lock-Token header.
                        .AllowAnyMethod()                               // GET, POST, PUT and DELETE.
                        .WithExposedHeaders(exposedHeaders: "Location"); // So the UI can read the Location header after 201 Created.
        });
});

var app = builder.Build();

// Optionally run pending EF Core migrations at startup when Database:AutoMigrate=true (e.g. Docker Compose).
if (app.Configuration.GetValue<bool>(key: "Database:AutoMigrate"))
{
        await ApplyMigrationsWithRetryAsync(app: app);
}

app.UseForwardedHeaders();

string? pathBase = NormalizePathBase(rawPathBase: builder.Configuration["PathBase"]);
if (!string.IsNullOrEmpty(value: pathBase))
{
        app.UsePathBase(pathBase: pathBase);
}

// Run CORS before exception handling so preflight requests short-circuit and errors keep CORS headers.
app.UseCors(policyName: CORS_POLICY_NAME);

app.UseExceptionHandler();

// Skip HTTPS redirection behind reverse proxies (NPM terminates TLS and forwards plain HTTP on port 8080).
if (app.Environment.IsDevelopment())
{
        app.UseHttpsRedirection();
}

app.UseBlazorFrameworkFiles();

// Must run before UseStaticFiles so /appsettings.json resolves from server config or appsettings.{Environment}.json.
app.UseMiddleware<BlazorClientSettingsMiddleware>();
app.UseStaticFiles();


// FRA ERIK's AuthService: UseAuthentication and UseAuthorization are required for JWT authentication to work.
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Answers 200 "Healthy" when the service is running.
app.MapHealthChecks(pattern: "/health");

// Expose OpenAPI and Swagger UI in Development, Staging, or when explicitly enabled via Swagger:Enabled.
bool enableSwagger = app.Environment.IsDevelopment()
        || app.Environment.IsStaging()
        || app.Configuration.GetValue<bool>(key: "Swagger:Enabled");

if (enableSwagger)
{
        // One OpenAPI document per API version: /openapi/v1.json, /openapi/v2.json, ...
        app.MapOpenApi().WithDocumentPerVersion();

        // Swagger UI at /swagger with one entry in the dropdown per API version.
        app.UseSwaggerUI(setupAction: options =>
        {
                // Text shown in the browser tab.
                options.DocumentTitle = "Editor Service API";

                foreach (ApiVersionDescription description in app.DescribeApiVersions())
                {
                        options.SwaggerEndpoint(url: $"../openapi/{description.GroupName}.json", name: $"Editor Service {description.GroupName}");
                }
        });
}

// Serve the Blazor WebAssembly UI for client-side routes (e.g. /, /games/{id}/edit).
app.MapFallbackToFile(filePath: "index.html");

app.Run();

static string? NormalizePathBase(string? rawPathBase)
{
        if (string.IsNullOrWhiteSpace(value: rawPathBase))
        {
                return null;
        }

        string trimmed = rawPathBase.Trim().TrimEnd(trimChar: '/');
        if (string.IsNullOrEmpty(value: trimmed))
        {
                return null;
        }

        return trimmed.StartsWith(value: "/", comparisonType: StringComparison.Ordinal)
                ? trimmed
                : "/" + trimmed;
}

static async Task ApplyMigrationsWithRetryAsync(WebApplication app)
{
        const int MAX_ATTEMPTS = 5;
        for (int attempt = 1; attempt <= MAX_ATTEMPTS; attempt++)
        {
                try
                {
                        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
                        EditorDbContext dbContext = scope.ServiceProvider.GetRequiredService<EditorDbContext>();
                        await dbContext.Database.MigrateAsync();
                        return;
                }
                catch (Exception ex) when (attempt < MAX_ATTEMPTS)
                {
                        app.Logger.LogWarning(
                                exception: ex,
                                message: "Database migration attempt {Attempt}/{MaxAttempts} failed; retrying.",
                                args: [attempt, MAX_ATTEMPTS]);
                        await Task.Delay(delay: TimeSpan.FromSeconds(seconds: 3));
                }
        }
}
