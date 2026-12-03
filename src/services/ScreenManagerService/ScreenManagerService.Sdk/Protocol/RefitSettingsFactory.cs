using Refit;
using ScreenManagerService.Sdk.Common;

namespace ScreenManagerService.Sdk.Protocol;

/// <summary>
/// Creates shared <see cref="RefitSettings"/> for <c>ScreenManagerService.Sdk</c> HTTP clients.
/// </summary>
/// <remarks>
/// Non-standard Refit configuration: Default Refit buffers HTTP response content in memory and reads full error
/// bodies into <see cref="ApiException.Content"/>. Here we set <c>Buffered = false</c> and install
/// <see cref="HttpResponseErrorMapper.CreateExceptionOrNullAsync"/> as <see cref="RefitSettings.ExceptionFactory"/>.
/// <para>
/// What we gain (Pros): Lower memory pressure without eager response buffering and a hard 16 KiB UTF-8 cap on error
/// bodies that prevents LOH allocations on large reverse-proxy HTML error pages. What we lose (Cons): Refit does not
/// populate <see cref="ApiException"/> for HTTP failures, and response streams cannot be re-read by logging middleware.
/// </para>
/// </remarks>
public static class RefitSettingsFactory
{
        /// <summary>
        /// Builds <see cref="RefitSettings"/> configured with Web camelCase JSON options, unbuffered streaming, and
        /// bounded <see cref="Exceptions.ScreenManagerApiException"/> error mapping.
        /// </summary>
        /// <returns>A configured <see cref="RefitSettings"/> instance ready for <c>AddRefitClient</c>.</returns>
        public static RefitSettings Create()
        {
                // Align serialization with ScreenManagerService.Api (Web camelCase + WhenWritingNull instead of Refit's
                // default serializer options), disable eager response buffering, and intercept non-2xx responses with
                // our bounded 16 KiB error mapper before Refit constructs an unbounded ApiException.
                return new RefitSettings
                {
                        ContentSerializer = new SystemTextJsonContentSerializer(jsonSerializerOptions: SdkConstants.JSON_SERIALIZER_OPTIONS),
                        Buffered = false,
                        ExceptionFactory = HttpResponseErrorMapper.CreateExceptionOrNullAsync
                };
        }
}

