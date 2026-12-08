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
                private const string APPSETTINGS_REQUEST_PATH = "/appsettings.json";
                private const string CONTENT_SERVICE_BASE_ADDRESS_KEY = "ContentService:BaseAddress";
                private const string JSON_CONTENT_TYPE = "application/json; charset=utf-8";
                private const string NO_STORE_CACHE_CONTROL = "no-store";

                private readonly RequestDelegate _next;
                private readonly IConfiguration _configuration;
                private readonly IWebHostEnvironment _environment;

                /// <summary>
                /// Initializes a new instance of the <see cref="BlazorClientSettingsMiddleware"/> class.
                /// </summary>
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
                /// Intercepts <c>GET /appsettings.json</c> to return the active environment's client settings.
                /// </summary>
                public async Task InvokeAsync(HttpContext context)
                {
                        // Only intercept GET/HEAD requests for the Blazor client's root appsettings.json.
                        if (!this.IsClientAppSettingsRequest(request: context.Request))
                        {
                                await this._next(context: context);
                                return;
                        }

                        // Priority 1: Explicit server configuration override (e.g. ContentService__BaseAddress in Docker).
                        string? configuredBaseAddress = this._configuration[key: CONTENT_SERVICE_BASE_ADDRESS_KEY];
                        if (!string.IsNullOrWhiteSpace(value: configuredBaseAddress))
                        {
                                await this.WriteConfiguredSettingsAsync(context: context, contentServiceBaseAddress: configuredBaseAddress);
                                return;
                        }

                        // Priority 2: Environment-specific wwwroot file (e.g. appsettings.Staging.json).
                        string environmentFileName = $"appsettings.{this._environment.EnvironmentName}.json";
                        IFileInfo environmentFile = this._environment.WebRootFileProvider.GetFileInfo(subpath: environmentFileName);
                        if (environmentFile.Exists)
                        {
                                await this.WriteStaticSettingsFileAsync(context: context, file: environmentFile);
                                return;
                        }

                        // Priority 3: Fall through to UseStaticFiles for the default wwwroot/appsettings.json.
                        await this._next(context: context);
                }

                /// <summary>
                /// Returns true when the incoming request is a GET or HEAD for <c>/appsettings.json</c>.
                /// </summary>
                private bool IsClientAppSettingsRequest(HttpRequest request)
                {
                        bool isReadMethod = HttpMethods.IsGet(method: request.Method) || HttpMethods.IsHead(method: request.Method);
                        return isReadMethod && request.Path.Equals(other: APPSETTINGS_REQUEST_PATH, comparisonType: StringComparison.OrdinalIgnoreCase);
                }

                /// <summary>
                /// Serializes server-configured client settings as JSON with no-store caching.
                /// </summary>
                private async Task WriteConfiguredSettingsAsync(HttpContext context, string contentServiceBaseAddress)
                {
                        context.Response.ContentType = JSON_CONTENT_TYPE;
                        context.Response.Headers.CacheControl = NO_STORE_CACHE_CONTROL;

                        var payload = new
                        {
                                ContentService = new
                                {
                                        BaseAddress = contentServiceBaseAddress.Trim()
                                }
                        };

                        // Avoid writing a body on HEAD requests.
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
                /// Streams an environment-specific appsettings file from <c>wwwroot</c> with no-store caching.
                /// </summary>
                private async Task WriteStaticSettingsFileAsync(HttpContext context, IFileInfo file)
                {
                        context.Response.ContentType = JSON_CONTENT_TYPE;
                        context.Response.Headers.CacheControl = NO_STORE_CACHE_CONTROL;

                        if (HttpMethods.IsHead(method: context.Request.Method))
                        {
                                return;
                        }

                        await using Stream fileStream = file.CreateReadStream();
                        await fileStream.CopyToAsync(destination: context.Response.Body, cancellationToken: context.RequestAborted);
                }
        }
}
