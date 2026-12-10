using System.Text.Json;
using Microsoft.Extensions.FileProviders;

namespace EditorService.Api.Middleware
{
        /// <summary>
        /// Serves environment-appropriate client configuration at <c>/appsettings.json</c> for the hosted Blazor WebAssembly UI.
        /// </summary>
        /// <remarks>
        /// .NET 11 Blazor WebAssembly inlines boot configuration into <c>dotnet.js</c> and no longer reads the
        /// <c>Blazor-Environment</c> response header, causing hosted clients to fall back to <c>appsettings.json</c>.
        /// This middleware resolves <c>ContentService:BaseAddress</c> from server configuration first, then falls back
        /// to <c>wwwroot/appsettings.{Environment}.json</c>, and finally to the default static <c>appsettings.json</c>.
        /// </remarks>
        public sealed class BlazorClientSettingsMiddleware
        {
                /// <summary>
                /// Root request path fetched by Blazor WebAssembly during startup to load client configuration.
                /// </summary>
                private const string APPSETTINGS_REQUEST_PATH = "/appsettings.json";

                /// <summary>
                /// Browser-facing ContentService URL override (<c>ContentService__PublicBaseAddress</c>) for container networks
                /// where server-to-server calls use an internal Docker hostname while the browser calls <c>localhost</c>.
                /// </summary>
                private const string CONTENT_SERVICE_PUBLIC_BASE_ADDRESS_KEY = "ContentService:PublicBaseAddress";

                /// <summary>
                /// Configuration key read from server settings or environment variables (<c>ContentService__BaseAddress</c>).
                /// </summary>
                private const string CONTENT_SERVICE_BASE_ADDRESS_KEY = "ContentService:BaseAddress";

                /// <summary>
                /// Content-Type header applied to dynamically served client configuration responses.
                /// </summary>
                private const string JSON_CONTENT_TYPE = "application/json; charset=utf-8";

                /// <summary>
                /// Cache-Control directive preventing browsers or reverse proxies from serving stale environment URLs after deploys.
                /// </summary>
                private const string NO_STORE_CACHE_CONTROL = "no-store";

                private readonly RequestDelegate _next;
                private readonly IConfiguration _configuration;
                private readonly IWebHostEnvironment _environment;

                /// <summary>
                /// Initializes a new instance of the <see cref="BlazorClientSettingsMiddleware"/> class.
                /// </summary>
                /// <param name="next">The next middleware delegate in the ASP.NET Core request pipeline.</param>
                /// <param name="configuration">Server configuration providing optional runtime overrides.</param>
                /// <param name="environment">Hosting environment supplying the active environment name and <c>wwwroot</c> file provider.</param>
                public BlazorClientSettingsMiddleware(
                        RequestDelegate next,
                        IConfiguration configuration,
                        IWebHostEnvironment environment)
                {
                        this._next = next;
                        this._configuration = configuration;
                        this._environment = environment;
                }

                /// <summary>
                /// Intercepts <c>GET</c> and <c>HEAD</c> requests to <c>/appsettings.json</c> and returns the active environment's client settings.
                /// </summary>
                /// <param name="context">The current HTTP request context.</param>
                /// <returns>A task representing the asynchronous middleware execution.</returns>
                public async Task InvokeAsync(HttpContext context)
                {
                        // Pass all non-appsettings requests straight through with zero overhead.
                        if (!this.IsClientAppSettingsRequest(request: context.Request))
                        {
                                await this._next(context: context);
                                return;
                        }

                        // Priority 1: Explicit browser-facing override (e.g. ContentService__PublicBaseAddress=http://localhost:5101/ in local Docker Compose).
                        // Priority 2: General server configuration override (e.g. ContentService__BaseAddress=https://content.vm2.maleneogandreas.dk/).
                        string? configuredBaseAddress = this._configuration[key: CONTENT_SERVICE_PUBLIC_BASE_ADDRESS_KEY];
                        if (string.IsNullOrWhiteSpace(value: configuredBaseAddress))
                        {
                                configuredBaseAddress = this._configuration[key: CONTENT_SERVICE_BASE_ADDRESS_KEY];
                        }

                        if (!string.IsNullOrWhiteSpace(value: configuredBaseAddress))
                        {
                                await this.WriteConfiguredSettingsAsync(context: context, contentServiceBaseAddress: configuredBaseAddress);
                                return;
                        }

                        // Priority 2: Environment-specific wwwroot file (e.g. appsettings.Staging.json when ASPNETCORE_ENVIRONMENT=Staging).
                        string environmentFileName = $"appsettings.{this._environment.EnvironmentName}.json";
                        IFileInfo environmentFile = this._environment.WebRootFileProvider.GetFileInfo(subpath: environmentFileName);
                        if (environmentFile.Exists)
                        {
                                await this.WriteStaticSettingsFileAsync(context: context, file: environmentFile);
                                return;
                        }

                        // Priority 3: Fall through to UseStaticFiles for the default wwwroot/appsettings.json (Production).
                        await this._next(context: context);
                }

                /// <summary>
                /// Determines whether the incoming request is a <c>GET</c> or <c>HEAD</c> for <c>/appsettings.json</c>.
                /// </summary>
                /// <param name="request">The incoming HTTP request.</param>
                /// <returns><see langword="true"/> if this middleware should handle the request; otherwise <see langword="false"/>.</returns>
                private bool IsClientAppSettingsRequest(HttpRequest request)
                {
                        // Allow HEAD in addition to GET so health/curl header probes see the same metadata as browser fetches.
                        bool isReadMethod = HttpMethods.IsGet(method: request.Method) || HttpMethods.IsHead(method: request.Method);
                        return isReadMethod && request.Path.Equals(other: APPSETTINGS_REQUEST_PATH, comparisonType: StringComparison.OrdinalIgnoreCase);
                }

                /// <summary>
                /// Serializes server-configured client settings as JSON with <c>no-store</c> caching.
                /// </summary>
                /// <param name="context">The current HTTP context.</param>
                /// <param name="contentServiceBaseAddress">The configured ContentService base URL.</param>
                /// <returns>A task representing the asynchronous response write.</returns>
                private async Task WriteConfiguredSettingsAsync(HttpContext context, string contentServiceBaseAddress)
                {
                        // Disable caching so browser clients immediately pick up updated base addresses after container restarts.
                        context.Response.ContentType = JSON_CONTENT_TYPE;
                        context.Response.Headers.CacheControl = NO_STORE_CACHE_CONTROL;

                        var payload = new
                        {
                                ContentService = new
                                {
                                        BaseAddress = contentServiceBaseAddress.Trim()
                                }
                        };

                        // Respect HTTP semantics by omitting the response body on HEAD requests.
                        if (HttpMethods.IsHead(method: context.Request.Method))
                        {
                                return;
                        }

                        await JsonSerializer.SerializeAsync(
                                utf8Json: context.Response.Body,
                                value: payload,
                                cancellationToken: context.RequestAborted);
                }

                /// <summary>
                /// Streams an environment-specific <c>appsettings.{Environment}.json</c> file from <c>wwwroot</c> with <c>no-store</c> caching.
                /// </summary>
                /// <param name="context">The current HTTP context.</param>
                /// <param name="file">The resolved static file metadata from <c>wwwroot</c>.</param>
                /// <returns>A task representing the asynchronous file stream copy.</returns>
                private async Task WriteStaticSettingsFileAsync(HttpContext context, IFileInfo file)
                {
                        // Disable caching so switching ASPNETCORE_ENVIRONMENT never serves a cached file from another environment.
                        context.Response.ContentType = JSON_CONTENT_TYPE;
                        context.Response.Headers.CacheControl = NO_STORE_CACHE_CONTROL;

                        // Respect HTTP semantics by omitting the response body on HEAD requests.
                        if (HttpMethods.IsHead(method: context.Request.Method))
                        {
                                return;
                        }

                        await using Stream fileStream = file.CreateReadStream();
                        await fileStream.CopyToAsync(destination: context.Response.Body, cancellationToken: context.RequestAborted);
                }
        }
}
