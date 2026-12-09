namespace ScreenServer.Tests.Api;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ALKsPersonalUI.Json;
using HighscoreService.Sdk.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;
using ScreenServer.Application.Interfaces.CommandHandlers.ScreenManager;
using ScreenServer.Application.Interfaces.Packages;
using ScreenServer.Application.Interfaces.ScreenManager;
using ScreenServer.Application.Services;
using ScreenServer.Domain.Common;
using ScreenServer.Domain.Entities;
using ScreenServer.Facade.Dtos;
using ScreenServer.Tests.TestDoubles;

/// <summary>
/// End-to-end tests verifying forced Screen Manager UI deployments parsed through <c>ALKsPersonalUI</c>
/// and exercising every Kiosk host command against the deployed package.
/// </summary>
public sealed class ScreenManagerForceUiPushTests : IDisposable
{
        private const int POLL_MAX_ATTEMPTS = 30;
        private const int POLL_DELAY_MS = 50;
        private const int ACK_TIMEOUT_SECONDS = 5;
        private const long FORCED_DIRECT_VERSION = 2;
        private const long FORCED_QUEUED_VERSION = 3;
        private const int SAMPLE_PLAYER_AGE = 14;
        private const int SAMPLE_PLAYER_SCORE = 150;

        private readonly string _tempDataDir = Path.Combine(
                path1: Path.GetTempPath(),
                path2: $"screen-server-force-ui-{Guid.NewGuid():N}");

        private readonly Guid _screenId = Guid.CreateVersion7();
        private readonly RecordingScreenManagerClient _screenManagerClient = new();
        private readonly StubHighscoreServiceClient _highscoreClient = new();
        private readonly WebApplicationFactory<ScreenServerApiMarker> _factory;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenManagerForceUiPushTests"/>.
        /// </summary>
        public ScreenManagerForceUiPushTests()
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
                                                ["ScreenServer:SeedSamplePackageOnStartup"] = "false",
                                                ["ScreenServer:HeartbeatIntervalSeconds"] = "60"
                                        });
                                });
                                builder.ConfigureServices(services =>
                                {
                                        services.RemoveAll<IScreenManagerClient>();
                                        services.AddSingleton<IScreenManagerClient>(implementationInstance: this._screenManagerClient);

                                        services.RemoveAll<IHighscoreServiceClient>();
                                        services.AddSingleton<IHighscoreServiceClient>(implementationInstance: this._highscoreClient);
                                });
                        });
        }

        /// <summary>
        /// Forces a <c>JsonUiDocument</c>-round-tripped UI bundle through <c>deploy-direct?force=true</c>,
        /// confirms receipt, asset rewriting, Screen Manager acknowledgement, and executes all Kiosk host commands.
        /// </summary>
        [Fact]
        public async Task ForceDirectPushUi_RoundTrippedThroughAlksPersonalUi_DeploysAndSupportsAllHostCommandsAsync()
        {
                // Re-seed an approved screen identity directly on disk so direct-push tests bypass initial enrollment.
                CancellationToken ct = TestContext.Current.CancellationToken;
                using HttpClient client = this._factory.CreateClient();
                await this.SeedIdentityAsync(cancellationToken: ct);

                // Round-trip the UI document through ALKsPersonalUI's own parser/serializer before force-pushing.
                ScreenBundlePackage forcedPackage = BuildRoundTrippedPackage(sequenceVersion: FORCED_DIRECT_VERSION);
                Guid commandId = Guid.CreateVersion7();

                using HttpRequestMessage pushRequest = new(
                        method: HttpMethod.Post,
                        requestUri: "/api/screen/package/deploy-direct?force=true")
                {
                        Content = JsonContent.Create(inputValue: forcedPackage)
                };
                pushRequest.Headers.Add(name: "X-Command-Id", value: commandId.ToString(format: "D"));

                HttpResponseMessage pushResponse = await client.SendAsync(request: pushRequest, cancellationToken: ct);
                Assert.Equal(expected: HttpStatusCode.Accepted, actual: pushResponse.StatusCode);

                // Wait for the background direct-push task to deploy the bundle and acknowledge ScreenManagerService.
                AcknowledgeScreenCommandRequest ack = await this._screenManagerClient.WaitForAcknowledgementAsync(
                        commandId: commandId,
                        timeout: TimeSpan.FromSeconds(seconds: ACK_TIMEOUT_SECONDS),
                        cancellationToken: ct);
                Assert.True(condition: ack.Succeeded, userMessage: ack.ResultMessage);

                ActivePackageSnapshot active = await this.WaitForActiveVersionAsync(
                        client: client,
                        expectedVersion: FORCED_DIRECT_VERSION,
                        cancellationToken: ct);
                Assert.Equal(expected: forcedPackage.BundleChecksum, actual: active.Package.BundleChecksum);

                // Re-parse the deployed UI JSON with ALKsPersonalUI to verify asset links and ActionButton structure survived.
                // Rewriting picture.* -> /api/screen/assets/* must preserve valid ALKsPersonalUI schema nodes.
                JsonUiDocument? deployedDoc = JsonUiDocument.FromJson(json: active.ResolvedImplementationJson);
                Assert.NotNull(@object: deployedDoc);
                Assert.Equal(expected: "welcome", actual: deployedDoc!.InitialView);
                Assert.NotNull(@object: deployedDoc.Views);
                Assert.True(condition: deployedDoc.Views!.ContainsKey(key: "welcome"));
                Assert.True(condition: deployedDoc.Views.ContainsKey(key: "play"));
                Assert.True(condition: deployedDoc.Views.ContainsKey(key: "results"));

                JsonUiNode welcomeView = deployedDoc.Views["welcome"];
                Assert.NotNull(@object: welcomeView.Children);
                Assert.Contains(collection: welcomeView.Children!, filter: static node => node.Type == "ActionButton");

                Guid assetId = active.Package.Assets[0].ImageId;
                JsonUiNode imageNode = Assert.Single(collection: welcomeView.Children!, predicate: static node => node.Type == "Image");
                Assert.Equal(expected: $"/api/screen/assets/{assetId:D}", actual: imageNode.Props!["Src"]);

                HttpResponseMessage assetResponse = await client.GetAsync(
                        requestUri: $"/api/screen/assets/{assetId:D}",
                        cancellationToken: ct);
                Assert.Equal(expected: HttpStatusCode.OK, actual: assetResponse.StatusCode);
                Assert.Equal(expected: "image/png", actual: assetResponse.Content.Headers.ContentType?.MediaType);

                // Exercise every Kiosk host command exposed by the deployed UI bundle.
                await AssertHostCommandsWorkAsync(client: client, cancellationToken: ct);

                ScreenRuntimeStatus? status = await client.GetFromJsonAsync<ScreenRuntimeStatus>(
                        requestUri: "/api/screen/status",
                        cancellationToken: ct);
                Assert.NotNull(@object: status);
                Assert.Equal(expected: FORCED_DIRECT_VERSION, actual: status!.PackageVersion);
                Assert.Equal(expected: forcedPackage.BundleChecksum, actual: status.ActiveBundleChecksum);
        }

        /// <summary>
        /// Verifies that a forced queued <c>UpdateUi</c> command applies even while a guest session is active
        /// and deduplicates repeat delivery of the same <c>CommandId</c>.
        /// </summary>
        [Fact]
        public async Task ForceQueuedUpdateUiCommand_RoundTrippedThroughAlksPersonalUi_AppliesAndDeduplicatesAsync()
        {
                CancellationToken ct = TestContext.Current.CancellationToken;
                using HttpClient _ = this._factory.CreateClient();
                await this.SeedIdentityAsync(cancellationToken: ct);

                ScreenBundlePackage forcedPackage = BuildRoundTrippedPackage(sequenceVersion: FORCED_QUEUED_VERSION);
                string payloadJson = JsonSerializer.Serialize(value: forcedPackage);
                Guid commandId = Guid.CreateVersion7();

                using IServiceScope scope = this._factory.Services.CreateScope();
                ILocalPackageStore packageStore = scope.ServiceProvider.GetRequiredService<ILocalPackageStore>();
                await packageStore.SetGuestActiveAsync(isGuestActive: true, cancellationToken: ct);

                IScreenCommandProcessor processor = scope.ServiceProvider.GetRequiredService<IScreenCommandProcessor>();
                ScreenCommandResponse queuedCommand = new(
                        CommandId: commandId,
                        ScreenId: this._screenId,
                        CommandType: ScreenServerConstants.COMMAND_UPDATE_UI,
                        HttpMethod: HttpMethod.Post.Method,
                        TargetPath: "/api/screen/package/deploy-direct",
                        PayloadJson: payloadJson,
                        HeadersJson: null,
                        Status: "Dispatched",
                        ResultMessage: null,
                        CreatedAtUtc: DateTimeOffset.UtcNow,
                        ExpiresAtUtc: DateTimeOffset.UtcNow.AddMinutes(minutes: 5),
                        DispatchedAtUtc: DateTimeOffset.UtcNow,
                        AcknowledgedAtUtc: null,
                        IsForced: true);

                await processor.ExecuteAndAcknowledgeAsync(
                        screenId: this._screenId,
                        command: queuedCommand,
                        cancellationToken: ct);

                Assert.NotNull(@object: packageStore.CurrentPackage);
                Assert.Equal(expected: forcedPackage.BundleChecksum, actual: packageStore.CurrentPackage!.Package.BundleChecksum);
                Assert.True(condition: this._screenManagerClient.Acknowledgements[commandId].Succeeded);

                // Re-running the same CommandId must be treated as an idempotent duplicate without failing.
                await processor.ExecuteAndAcknowledgeAsync(
                        screenId: this._screenId,
                        command: queuedCommand,
                        cancellationToken: ct);
                Assert.True(condition: this._screenManagerClient.Acknowledgements[commandId].Succeeded);
        }

        /// <summary>
        /// Verifies that the JSON <c>SetGuestSession</c> host command defers non-forced UI updates during active gameplay
        /// and activates them automatically once the guest session ends.
        /// </summary>
        [Fact]
        public async Task SetGuestSessionHostCommand_DefersNonForcedUpdateUntilSessionEnds_WhileForcedAppliesImmediatelyAsync()
        {
                // Re-seed an approved screen identity directly on disk so direct-push tests bypass initial enrollment.
                CancellationToken ct = TestContext.Current.CancellationToken;
                using HttpClient client = this._factory.CreateClient();
                await this.SeedIdentityAsync(cancellationToken: ct);

                ScreenBundlePackage initialPackage = BuildRoundTrippedPackage(sequenceVersion: 1);
                HttpResponseMessage deployV1 = await client.PostAsJsonAsync(
                        requestUri: "/api/screen/package/deploy?force=true",
                        value: initialPackage,
                        cancellationToken: ct);
                Assert.Equal(expected: HttpStatusCode.OK, actual: deployV1.StatusCode);

                // Start a guest session from the JSON layout; ScreenServer must report busy and defer non-forced updates.
                HostCommandResponse? startSession = await DispatchCommandAsync(
                        client: client,
                        command: "SetGuestSession",
                        payload: new Dictionary<string, object?>(comparer: StringComparer.Ordinal) { ["isGuestActive"] = true },
                        cancellationToken: ct);
                Assert.True(condition: startSession!.Succeeded);

                ScreenRuntimeStatus? busyStatus = await client.GetFromJsonAsync<ScreenRuntimeStatus>(
                        requestUri: "/api/screen/status",
                        cancellationToken: ct);
                Assert.False(condition: busyStatus!.CanAcceptChanges);

                ScreenBundlePackage deferredPackage = BuildRoundTrippedPackage(sequenceVersion: FORCED_DIRECT_VERSION);
                HttpResponseMessage deployV2 = await client.PostAsJsonAsync(
                        requestUri: "/api/screen/package/deploy?force=false",
                        value: deferredPackage,
                        cancellationToken: ct);
                Assert.Equal(expected: HttpStatusCode.OK, actual: deployV2.StatusCode);

                ScreenRuntimeStatus? deferredStatus = await client.GetFromJsonAsync<ScreenRuntimeStatus>(
                        requestUri: "/api/screen/status",
                        cancellationToken: ct);
                Assert.Equal(expected: 1, actual: deferredStatus!.PackageVersion);
                Assert.True(condition: deferredStatus.HasPendingActivation);

                // Ending the guest session must flip CanAcceptChanges back to true and promote the deferred package.
                HostCommandResponse? endSession = await DispatchCommandAsync(
                        client: client,
                        command: "SetGuestSession",
                        payload: new Dictionary<string, object?>(comparer: StringComparer.Ordinal) { ["isGuestActive"] = false },
                        cancellationToken: ct);
                Assert.True(condition: endSession!.Succeeded);

                ScreenRuntimeStatus? idleStatus = await client.GetFromJsonAsync<ScreenRuntimeStatus>(
                        requestUri: "/api/screen/status",
                        cancellationToken: ct);
                Assert.True(condition: idleStatus!.CanAcceptChanges);
                Assert.False(condition: idleStatus.HasPendingActivation);
                Assert.Equal(expected: FORCED_DIRECT_VERSION, actual: idleStatus.PackageVersion);
        }

        /// <summary>
        /// Disposes the test host and removes temporary package storage.
        /// </summary>
        public void Dispose()
        {
                this._factory.Dispose();

                if (Directory.Exists(path: this._tempDataDir))
                {
                        Directory.Delete(path: this._tempDataDir, recursive: true);
                }
        }

        /// <summary>
        /// Seeds an approved screen identity file on disk so tests can send heartbeats and direct-push acks without enrolling.
        /// </summary>
        /// <param name="cancellationToken">Cancellation token.</param>
        private async Task SeedIdentityAsync(CancellationToken cancellationToken)
        {
                using IServiceScope scope = this._factory.Services.CreateScope();
                IScreenIdentityStore identityStore = scope.ServiceProvider.GetRequiredService<IScreenIdentityStore>();
                await identityStore.SaveAsync(
                        identity: new ScreenManagerIdentity(
                                ScreenId: this._screenId,
                                NodeId: "oekolariet-screen-test",
                                Secret: "test-secret",
                                RegistrationStatus: "Approved"),
                        cancellationToken: cancellationToken);
        }

        /// <summary>
        /// Round-trips the seed JSON through <see cref="JsonUiDocument"/> and re-signs the resulting <see cref="ScreenBundlePackage"/>
        /// so tests prove real <c>ALKsPersonalUI</c> documents deploy and pass checksum verification.
        /// </summary>
        /// <param name="sequenceVersion">Target monotonic sequence version for the test package.</param>
        /// <returns>A checksum-valid <see cref="ScreenBundlePackage"/>.</returns>
        private static ScreenBundlePackage BuildRoundTrippedPackage(long sequenceVersion)
        {
                PackageIntegrityVerifier verifier = new();
                DevSeedPackageLoader loader = new(verifier: verifier);
                ScreenBundlePackage seeded = loader.CreateSamplePackage();

                JsonUiDocument? parsedDoc = JsonUiDocument.FromJson(json: seeded.ImplementationJson);
                Assert.NotNull(@object: parsedDoc);
                Assert.Equal(expected: "welcome", actual: parsedDoc!.InitialView);

                string roundTrippedJson = parsedDoc.ToJson();
                ScreenBundlePackage updated = seeded with
                {
                        ImplementationJson = roundTrippedJson,
                        SequenceVersion = sequenceVersion,
                        BundleChecksum = string.Empty
                };

                return updated with { BundleChecksum = verifier.ComputeBundleChecksum(package: updated) };
        }

        /// <summary>
        /// Polls <c>/api/screen/package/active</c> until the background direct-push task activates <paramref name="expectedVersion"/>.
        /// </summary>
        /// <param name="client">Test HTTP client.</param>
        /// <param name="expectedVersion">Expected monotonic package version.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The activated package snapshot.</returns>
        private async Task<ActivePackageSnapshot> WaitForActiveVersionAsync(
                HttpClient client,
                long expectedVersion,
                CancellationToken cancellationToken)
        {
                for (int attempt = 0; attempt < POLL_MAX_ATTEMPTS; attempt++)
                {
                        HttpResponseMessage response = await client.GetAsync(
                                requestUri: "/api/screen/package/active",
                                cancellationToken: cancellationToken);

                        if (response.StatusCode == HttpStatusCode.OK)
                        {
                                ActivePackageSnapshot? snapshot = await response.Content.ReadFromJsonAsync<ActivePackageSnapshot>(
                                        cancellationToken: cancellationToken);

                                if (snapshot is not null && snapshot.Package.SequenceVersion == expectedVersion)
                                {
                                        return snapshot;
                                }
                        }

                        await Task.Delay(millisecondsDelay: POLL_DELAY_MS, cancellationToken: cancellationToken);
                }

                throw new TimeoutException(message: $"Timed out waiting for active package version {expectedVersion}.");
        }

        /// <summary>
        /// Exercises <c>FetchLeaderboard</c>, <c>SubmitScore</c>, and <c>FetchStats</c> through the real HTTP dispatch endpoint.
        /// </summary>
        /// <param name="client">Test HTTP client.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        private static async Task AssertHostCommandsWorkAsync(HttpClient client, CancellationToken cancellationToken)
        {
                HostCommandResponse? fetchBeforeSubmit = await DispatchCommandAsync(
                        client: client,
                        command: "FetchLeaderboard",
                        payload: null,
                        cancellationToken: cancellationToken);
                Assert.True(condition: fetchBeforeSubmit!.Succeeded);
                Assert.True(condition: fetchBeforeSubmit.DataSources.ContainsKey(key: "leaderboard"));

                Dictionary<string, object?> submitPayload = new(comparer: StringComparer.Ordinal)
                {
                        ["playerName"] = "Alice",
                        ["playerAge"] = SAMPLE_PLAYER_AGE,
                        ["score"] = SAMPLE_PLAYER_SCORE
                };

                HostCommandResponse? submitResult = await DispatchCommandAsync(
                        client: client,
                        command: "SubmitScore",
                        payload: submitPayload,
                        cancellationToken: cancellationToken);
                Assert.True(condition: submitResult!.Succeeded);
                Assert.Equal(expected: "Alice", actual: submitResult.StateUpdates["sanitizedPlayerName"]?.ToString());
                Assert.True(condition: submitResult.StateUpdates.ContainsKey(key: "playerRank"));
                Assert.NotEmpty(collection: submitResult.DataSources["leaderboard"]);

                HostCommandResponse? statsResult = await DispatchCommandAsync(
                        client: client,
                        command: "FetchStats",
                        payload: null,
                        cancellationToken: cancellationToken);
                Assert.True(condition: statsResult!.Succeeded);
                Assert.True(condition: statsResult.StateUpdates.ContainsKey(key: "bestAgeGroup"));
                Assert.True(condition: statsResult.StateUpdates.ContainsKey(key: "statsAvailable"));
                Assert.True(condition: statsResult.StateUpdates.ContainsKey(key: "isOffline"));
        }

        /// <summary>
        /// Sends a host command to <c>POST /api/screen/commands/dispatch</c> and deserializes the response.
        /// </summary>
        /// <param name="client">Test HTTP client.</param>
        /// <param name="command">Logical command name.</param>
        /// <param name="payload">Optional command payload.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>The deserialized <see cref="HostCommandResponse"/>.</returns>
        private static async Task<HostCommandResponse?> DispatchCommandAsync(
                HttpClient client,
                string command,
                IReadOnlyDictionary<string, object?>? payload,
                CancellationToken cancellationToken)
        {
                HttpResponseMessage response = await client.PostAsJsonAsync(
                        requestUri: "/api/screen/commands/dispatch",
                        value: new HostCommandRequest(Command: command, Payload: payload),
                        cancellationToken: cancellationToken);
                Assert.Equal(expected: HttpStatusCode.OK, actual: response.StatusCode);

                return await response.Content.ReadFromJsonAsync<HostCommandResponse>(cancellationToken: cancellationToken);
        }
}

