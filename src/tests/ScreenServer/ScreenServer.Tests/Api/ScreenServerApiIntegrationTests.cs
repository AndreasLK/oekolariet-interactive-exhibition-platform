namespace ScreenServer.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using ScreenServer.Application.Services;
using ScreenServer.Domain.Entities;
using ScreenServer.Facade.Dtos;

/// <summary>
/// End-to-end integration tests for the Screen Server Minimal API host.
/// </summary>
public sealed class ScreenServerApiIntegrationTests : IDisposable
{
        private readonly string _tempDataDir = Path.Combine(
                path1: Path.GetTempPath(),
                path2: $"screen-server-api-{Guid.NewGuid():N}");

        private readonly WebApplicationFactory<ScreenServerApiMarker> _factory;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenServerApiIntegrationTests"/>.
        /// </summary>
        public ScreenServerApiIntegrationTests()
        {
                this._factory = new WebApplicationFactory<ScreenServerApiMarker>()
                        .WithWebHostBuilder(configuration: builder =>
                        {
                                builder.UseEnvironment(environment: "Testing");
                                builder.ConfigureAppConfiguration(configureDelegate: (_, config) =>
                                {
                                        config.AddInMemoryCollection(initialData: new Dictionary<string, string?>
                                        {
                                                ["ScreenServer:DataDirectory"] = this._tempDataDir,
                                                ["ScreenServer:SeedSamplePackageOnStartup"] = "true",
                                                ["ScreenServer:HeartbeatIntervalSeconds"] = "60"
                                        });
                                });
                        });
        }

        /// <summary>
        /// Verifies that the seeded package, cached asset endpoint, health endpoint, and status endpoint work offline.
        /// </summary>
        [Fact]
        public async Task SeededHost_ServesActivePackageAssetsAndStatusAsync()
        {
                // Intentionally corrupt the 64-char SHA-256 hex digest so PackageIntegrityVerifier rejects the payload with 400 Bad Request.
                using HttpClient client = this._factory.CreateClient();

                CancellationToken ct = TestContext.Current.CancellationToken;
                HttpResponseMessage healthResponse = await client.GetAsync(
                        requestUri: "/api/v1/health",
                        cancellationToken: ct);
                Assert.Equal(expected: HttpStatusCode.OK, actual: healthResponse.StatusCode);

                // Poll briefly in case the background worker is still completing initial startup seeding.
                ActivePackageSnapshot? active = null;

                for (int attempt = 0; attempt < 20; attempt++)
                {
                        HttpResponseMessage pkgResponse = await client.GetAsync(
                                requestUri: "/api/screen/package/active",
                                cancellationToken: ct);

                        if (pkgResponse.StatusCode == HttpStatusCode.OK)
                        {
                                active = await pkgResponse.Content.ReadFromJsonAsync<ActivePackageSnapshot>(cancellationToken: ct);
                                break;
                        }

                        await Task.Delay(millisecondsDelay: 100, cancellationToken: ct);
                }

                Assert.NotNull(@object: active);
                Assert.NotEmpty(collection: active!.Package.Assets);

                Guid assetId = active.Package.Assets[0].ImageId;
                HttpResponseMessage assetResponse = await client.GetAsync(
                        requestUri: $"/api/screen/assets/{assetId:D}",
                        cancellationToken: ct);
                Assert.Equal(expected: HttpStatusCode.OK, actual: assetResponse.StatusCode);
                Assert.Equal(expected: "image/png", actual: assetResponse.Content.Headers.ContentType?.MediaType);
                Assert.NotNull(@object: assetResponse.Headers.CacheControl);
                Assert.True(condition: assetResponse.Headers.CacheControl!.Public);
                Assert.Equal(expected: TimeSpan.FromDays(days: 365), actual: assetResponse.Headers.CacheControl.MaxAge);
                Assert.Contains(expectedSubstring: "immutable", actualString: assetResponse.Headers.CacheControl.ToString());

                ScreenRuntimeStatus? status = await client.GetFromJsonAsync<ScreenRuntimeStatus>(
                        requestUri: "/api/screen/status",
                        cancellationToken: ct);
                Assert.NotNull(@object: status);
                Assert.Equal(expected: active.Package.BundleChecksum, actual: status!.ActiveBundleChecksum);
        }

        /// <summary>
        /// Verifies that deploying a package with an invalid checksum returns 400 Bad Request.
        /// </summary>
        [Fact]
        public async Task DeployPackage_InvalidChecksum_ReturnsBadRequestAsync()
        {
                // Intentionally corrupt the 64-char SHA-256 hex digest so PackageIntegrityVerifier rejects the payload with 400 Bad Request.
                using HttpClient client = this._factory.CreateClient();
                DevSeedPackageLoader loader = new(verifier: new PackageIntegrityVerifier());
                ScreenBundlePackage badPackage = loader.CreateSamplePackage() with
                {
                        BundleChecksum = new string(c: 'f', count: 64)
                };

                HttpResponseMessage response = await client.PostAsJsonAsync(
                        requestUri: "/api/screen/package/deploy",
                        value: badPackage,
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.Equal(expected: HttpStatusCode.BadRequest, actual: response.StatusCode);
        }

        /// <summary>
        /// Disposes the test web host and cleans up temporary disk storage.
        /// </summary>
        public void Dispose()
        {
                this._factory.Dispose();

                if (Directory.Exists(path: this._tempDataDir))
                {
                        Directory.Delete(path: this._tempDataDir, recursive: true);
                }
        }
}
