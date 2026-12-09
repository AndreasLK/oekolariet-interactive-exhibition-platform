using ScreenServer.Api.Endpoints.Assets;
using ScreenServer.Api.Endpoints.Commands;
using ScreenServer.Api.Endpoints.Health;
using ScreenServer.Api.Endpoints.Packages;
using ScreenServer.Api.Endpoints.Status;
using ScreenServer.Application.DependencyInjection;
using ScreenServer.Application.Options;
using ScreenServer.Domain.Common;
using ScreenServer.Infrastructure.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

// NON-STANDARD DECISION: ScreenServer.Api hosts ScreenServer.Kiosk (Blazor WASM) AND acts as its same-origin API BFF.
// Gain: Single container/port deployment on exhibition screens with zero CORS or secret leakage to the browser.
// Loss: Kiosk UI updates require restarting or redeploying the ScreenServer.Api host container.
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

// Bind and validate ScreenServerOptions at startup so missing/malformed proxy URLs fail fast before serving traffic.
builder.Services.AddOptions<ScreenServerOptions>()
        .Bind(config: builder.Configuration.GetSection(key: ScreenServerConstants.CONFIG_SECTION_NAME))
        .ValidateOnStart();

// Read an eager options snapshot before builder.Build() because AddScreenServerInfrastructure configures typed HttpClients using these URLs.
ScreenServerOptions boundOptions = builder.Configuration
        .GetSection(key: ScreenServerConstants.CONFIG_SECTION_NAME)
        .Get<ScreenServerOptions>() ?? new ScreenServerOptions();

builder.Services.AddScreenServerApplication();
builder.Services.AddScreenServerInfrastructure(options: boundOptions);

WebApplication app = builder.Build();

// Serve the hosted ScreenServer.Kiosk Blazor WebAssembly static assets from the same origin as the local API endpoints.
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.MapHealthEndpoints();
app.MapPackageEndpoints();
app.MapAssetEndpoints();
app.MapCommandEndpoints();
app.MapStatusEndpoints();

// Fall back non-API routes to index.html so Blazor WebAssembly client-side routing works on browser refresh.
app.MapFallbackToFile(filePath: "index.html");

app.Lifetime.ApplicationStarted.Register(callback: () =>
{
        // Rewrite wildcard bind hosts (0.0.0.0, [::], +) to localhost so console/Docker logs print a clickable URL for local testing.
        ICollection<string> urls = app.Urls;
        string primaryUrl = urls.Count > 0
                ? urls.First().Replace(oldValue: "0.0.0.0", newValue: "localhost", StringComparison.Ordinal)
                             .Replace(oldValue: "[::]", newValue: "localhost", StringComparison.Ordinal)
                             .Replace(oldValue: "+", newValue: "localhost", StringComparison.Ordinal)
                : "http://localhost:8080";

        app.Logger.LogInformation(
                message: "Kiosk UI available at {KioskUrl} (or http://{HostName}.local:<port> from a separate media player).",
                primaryUrl,
                Environment.MachineName.ToLowerInvariant());
});

await app.RunAsync();

/// <summary>
/// Assembly marker type enabling <c>WebApplicationFactory&lt;ScreenServerApiMarker&gt;</c> in integration tests.
/// </summary>
public sealed class ScreenServerApiMarker;

