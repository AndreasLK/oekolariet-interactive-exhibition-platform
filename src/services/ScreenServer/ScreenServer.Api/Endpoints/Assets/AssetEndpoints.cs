namespace ScreenServer.Api.Endpoints.Assets;

using ScreenServer.Application.Interfaces.Packages;

/// <summary>
/// Maps local cached asset endpoints so the Kiosk UI has zero runtime dependency on Content Service.
/// </summary>
public static class AssetEndpoints
{
        private const string IMMUTABLE_CACHE_CONTROL = "public, max-age=31536000, immutable";

        /// <summary>
        /// Registers <c>GET /api/screen/assets/{imageId:guid}</c>.
        /// </summary>
        /// <param name="app">The endpoint route builder.</param>
        public static void MapAssetEndpoints(this IEndpointRouteBuilder app)
        {
                ArgumentNullException.ThrowIfNull(argument: app);

                app.MapGet(
                        pattern: "/api/screen/assets/{imageId:guid}",
                        handler: HandleGetAsset)
                        .WithName(endpointName: "GetCachedScreenAsset")
                        .Produces(statusCode: StatusCodes.Status200OK)
                        .Produces(statusCode: StatusCodes.Status404NotFound);
        }

        /// <summary>
        /// Serves a cached image binary from the active package directory on disk.
        /// </summary>
        /// <param name="imageId">Image identifier referenced by the rewritten UI JSON.</param>
        /// <param name="packageStore">Local package store holding cached assets.</param>
        /// <returns>The cached image file stream, or <c>404 Not Found</c> if absent.</returns>
        private static IResult HandleGetAsset(
                Guid imageId,
                HttpContext httpContext,
                ILocalPackageStore packageStore)
        {
                (string FilePath, string ContentType)? resolved = packageStore.TryGetActiveAssetFile(imageId: imageId);

                if (resolved is null)
                {
                        return Results.NotFound();
                }

                // Assets are immutable per imageId GUID; allow Chromium to cache them permanently across rounds.
                httpContext.Response.Headers.CacheControl = IMMUTABLE_CACHE_CONTROL;

                // Disable HTTP byte-range processing; exhibition assets are small local images served in one shot.
                return Results.File(
                        path: resolved.Value.FilePath,
                        contentType: resolved.Value.ContentType,
                        enableRangeProcessing: false);
        }
}

