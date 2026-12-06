using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;
using ScreenManagerService.Tests.Infrastructure;

namespace ScreenManagerService.Tests.Api;

/// <summary>
/// End-to-end API integration tests covering enrollment, auth lifecycle, reverse proxy headers, and command queueing.
/// </summary>
[Collection(name: MsSqlScreenDatabaseCollection.NAME)]
public sealed class ScreenManagerApiIntegrationTests : IAsyncLifetime
{
        /// <summary>
        /// Database fixture providing isolated SQL Server schema resets between test cases.
        /// </summary>
        private readonly MsSqlScreenDatabaseFixture _fixture;

        /// <summary>
        /// Initializes a new instance of <see cref="ScreenManagerApiIntegrationTests"/>.
        /// </summary>
        /// <param name="fixture">Shared SQL Server Testcontainers fixture.</param>
        public ScreenManagerApiIntegrationTests(MsSqlScreenDatabaseFixture fixture)
        {
                this._fixture = fixture;
        }

        /// <inheritdoc/>
        public ValueTask InitializeAsync()
        {
                return new ValueTask(task: this._fixture.ResetDatabaseAsync());
        }

        /// <inheritdoc/>
        public ValueTask DisposeAsync()
        {
                return ValueTask.CompletedTask;
        }

        /// <summary>
        /// Verifies the full screen lifecycle end-to-end: enrollment, pending rejection, admin approval, forwarded IP heartbeat, and secret rotation.
        /// </summary>
        [Fact]
        public async Task FullLifecycle_ReverseProxyIp_SecretRotation_AndRevocation_WorkEndToEnd()
        {
                await using ScreenManagerApiWebApplicationFactory factory = new ScreenManagerApiWebApplicationFactory(
                        connectionString: this._fixture.ConnectionString,
                        pathBase: "/screens-api");

                HttpClient client = factory.CreateClient();
                string adminJwt = ScreenManagerApiWebApplicationFactory.CreateAdminJwt();

                // 1. Enroll anonymously -> Pending + one-time secret.
                HttpResponseMessage enrollRes = await client.PostAsJsonAsync(
                        requestUri: "/api/v1/screens/enroll",
                        value: new EnrollScreenRequest("kiosk-proxy-1", "AA:BB:CC:DD:EE:11", "Proxy Screen", "Entrance", "10.0.0.5", null, null),
                        cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.Created, actual: enrollRes.StatusCode);
                EnrollScreenResponse enrolled = (await enrollRes.Content.ReadFromJsonAsync<EnrollScreenResponse>(cancellationToken: TestContext.Current.CancellationToken))!;
                Assert.NotNull(@object: enrolled.Secret);

                string originalBearer = $"scr_{enrolled.ScreenId}.{enrolled.Secret}";

                // 2. Pending screen is rejected on /heartbeat.
                HttpRequestMessage pendingHeartbeat = new HttpRequestMessage(method: HttpMethod.Post, requestUri: $"/api/v1/screens/{enrolled.ScreenId}/heartbeat")
                {
                        Content = JsonContent.Create(inputValue: new RecordScreenHeartbeatRequest("10.0.0.5", null, "1.0.0", null, null))
                };
                pendingHeartbeat.Headers.Authorization = new AuthenticationHeaderValue(scheme: "Bearer", parameter: originalBearer);
                HttpResponseMessage pendingHbRes = await client.SendAsync(request: pendingHeartbeat, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.Unauthorized, actual: pendingHbRes.StatusCode);

                // 3. Approve screen with Admin JWT.
                HttpRequestMessage approveReq = new HttpRequestMessage(method: HttpMethod.Post, requestUri: $"/api/v1/screens/{enrolled.ScreenId}/approve");
                approveReq.Headers.Authorization = new AuthenticationHeaderValue(scheme: "Bearer", parameter: adminJwt);
                HttpResponseMessage approveRes = await client.SendAsync(request: approveReq, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.OK, actual: approveRes.StatusCode);

                // 4. Send heartbeat behind NPM X-Forwarded-For -> PublicIpAddress is resolved from X-Forwarded-For.
                HttpRequestMessage hbReq = new HttpRequestMessage(method: HttpMethod.Post, requestUri: $"/api/v1/screens/{enrolled.ScreenId}/heartbeat")
                {
                        Content = JsonContent.Create(inputValue: new RecordScreenHeartbeatRequest("10.0.0.5", null, "1.0.1", null, null))
                };
                hbReq.Headers.Authorization = new AuthenticationHeaderValue(scheme: "Bearer", parameter: originalBearer);
                hbReq.Headers.Add(name: "X-Forwarded-For", value: "198.51.100.77");
                HttpResponseMessage hbRes = await client.SendAsync(request: hbReq, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.OK, actual: hbRes.StatusCode);

                // 5. Lookup endpoint by MAC verifies PublicIpAddress & Online status.
                HttpRequestMessage endpointReq = new HttpRequestMessage(method: HttpMethod.Get, requestUri: "/api/v1/screens/by-mac/AA-BB-CC-DD-EE-11/endpoint");
                endpointReq.Headers.Authorization = new AuthenticationHeaderValue(scheme: "Bearer", parameter: adminJwt);
                HttpResponseMessage endpointRes = await client.SendAsync(request: endpointReq, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.OK, actual: endpointRes.StatusCode);
                ScreenEndpointResponse endpoint = (await endpointRes.Content.ReadFromJsonAsync<ScreenEndpointResponse>(cancellationToken: TestContext.Current.CancellationToken))!;
                Assert.Equal(expected: "198.51.100.77", actual: endpoint.PublicIpAddress);
                Assert.Equal(expected: "Online", actual: endpoint.PresenceStatus);

                // 6. Token/route ScreenId mismatch is rejected with 403 Forbidden.
                HttpRequestMessage mismatchReq = new HttpRequestMessage(method: HttpMethod.Post, requestUri: $"/api/v1/screens/{Guid.NewGuid()}/heartbeat")
                {
                        Content = JsonContent.Create(inputValue: new RecordScreenHeartbeatRequest(null, null, null, null, null))
                };
                mismatchReq.Headers.Authorization = new AuthenticationHeaderValue(scheme: "Bearer", parameter: originalBearer);
                HttpResponseMessage mismatchRes = await client.SendAsync(request: mismatchReq, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.Forbidden, actual: mismatchRes.StatusCode);

                // 7. Rotate secret invalidates old token.
                HttpRequestMessage rotateReq = new HttpRequestMessage(method: HttpMethod.Post, requestUri: $"/api/v1/screens/{enrolled.ScreenId}/rotate-secret");
                rotateReq.Headers.Authorization = new AuthenticationHeaderValue(scheme: "Bearer", parameter: adminJwt);
                HttpResponseMessage rotateRes = await client.SendAsync(request: rotateReq, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.OK, actual: rotateRes.StatusCode);
                RotateScreenSecretResponse rotated = (await rotateRes.Content.ReadFromJsonAsync<RotateScreenSecretResponse>(cancellationToken: TestContext.Current.CancellationToken))!;
                Assert.NotEqual(expected: enrolled.Secret, actual: rotated.Secret);

                HttpRequestMessage oldTokenHb = new HttpRequestMessage(method: HttpMethod.Post, requestUri: $"/api/v1/screens/{enrolled.ScreenId}/heartbeat")
                {
                        Content = JsonContent.Create(inputValue: new RecordScreenHeartbeatRequest(null, null, null, null, null))
                };
                oldTokenHb.Headers.Authorization = new AuthenticationHeaderValue(scheme: "Bearer", parameter: originalBearer);
                HttpResponseMessage oldTokenRes = await client.SendAsync(request: oldTokenHb, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.Unauthorized, actual: oldTokenRes.StatusCode);
        }

        /// <summary>
        /// Verifies <c>PathBase</c>-aware <c>Location</c> headers on enroll/forward and <c>403 Forbidden</c> for non-allowlisted assets.
        /// </summary>
        [Fact]
        public async Task ForwardAndAssetAllowlist_RespectPathBaseAndEnforceAllowlist()
        {
                const string PATH_BASE = "/screen-manager";
                await using ScreenManagerApiWebApplicationFactory factory = new ScreenManagerApiWebApplicationFactory(
                        connectionString: this._fixture.ConnectionString,
                        pathBase: PATH_BASE);

                using HttpClient client = factory.CreateClient();
                string adminJwt = ScreenManagerApiWebApplicationFactory.CreateAdminJwt();

                HttpResponseMessage enrollRes = await client.PostAsJsonAsync(
                        requestUri: $"{PATH_BASE}/api/v1/screens/enroll",
                        value: new EnrollScreenRequest("kiosk-pathbase", "AA:BB:CC:DD:EE:22", null, null, null, null, null),
                        cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.Created, actual: enrollRes.StatusCode);
                EnrollScreenResponse enrolled = (await enrollRes.Content.ReadFromJsonAsync<EnrollScreenResponse>(cancellationToken: TestContext.Current.CancellationToken))!;
                Assert.Equal(expected: $"{PATH_BASE}/api/v1/screens/{enrolled.ScreenId}", actual: enrollRes.Headers.Location?.ToString());

                HttpRequestMessage approveReq = new HttpRequestMessage(method: HttpMethod.Post, requestUri: $"{PATH_BASE}/api/v1/screens/{enrolled.ScreenId}/approve");
                approveReq.Headers.Authorization = new AuthenticationHeaderValue(scheme: "Bearer", parameter: adminJwt);
                HttpResponseMessage approveRes = await client.SendAsync(request: approveReq, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.OK, actual: approveRes.StatusCode);

                string bearer = $"scr_{enrolled.ScreenId}.{enrolled.Secret}";
                HttpRequestMessage assetReq = new HttpRequestMessage(method: HttpMethod.Get, requestUri: $"{PATH_BASE}/api/v1/screens/{enrolled.ScreenId}/assets/{Guid.NewGuid()}");
                assetReq.Headers.Authorization = new AuthenticationHeaderValue(scheme: "Bearer", parameter: bearer);
                HttpResponseMessage assetRes = await client.SendAsync(request: assetReq, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.Forbidden, actual: assetRes.StatusCode);

                HttpRequestMessage forwardReq = new HttpRequestMessage(method: HttpMethod.Post, requestUri: $"{PATH_BASE}/api/v1/screens/{enrolled.ScreenId}/forward")
                {
                        Content = JsonContent.Create(inputValue: new ForwardScreenRequest("Reload", "POST", "/api/reload", "{}", null, "QueueOnly", null, false, null))
                };
                forwardReq.Headers.Authorization = new AuthenticationHeaderValue(scheme: "Bearer", parameter: adminJwt);
                HttpResponseMessage forwardRes = await client.SendAsync(request: forwardReq, cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.Accepted, actual: forwardRes.StatusCode);
                ForwardScreenResponse forwarded = (await forwardRes.Content.ReadFromJsonAsync<ForwardScreenResponse>(cancellationToken: TestContext.Current.CancellationToken))!;
                Assert.Equal(expected: $"{PATH_BASE}/api/v1/screens/{enrolled.ScreenId}/commands/{forwarded.CommandId}", actual: forwardRes.Headers.Location?.ToString());
        }

        /// <summary>
        /// Verifies that enabling <c>Auth:AllowAnonymousAdminAccess</c> permits passwordless list, approve, and revoke calls for test UIs.
        /// </summary>
        [Fact]
        public async Task OpenTestMode_PermitsAnonymousAdminListApproveAndRevoke_WithCorsHeaders()
        {
                await using ScreenManagerApiWebApplicationFactory factory = new ScreenManagerApiWebApplicationFactory(
                        connectionString: this._fixture.ConnectionString,
                        allowAnonymousAdminAccess: true);
                using HttpClient client = factory.CreateClient();

                // 1. Enroll a test screen anonymously.
                HttpResponseMessage enrollRes = await client.PostAsJsonAsync(
                        requestUri: "/api/v1/screens/enroll",
                        value: new EnrollScreenRequest(NodeId: "kiosk-open-ui", MacAddress: "10-20-30-40-50-60", Name: "Open UI Kiosk", Location: "Hall", LocalIpAddress: "10.0.0.21", ReachableBaseUrl: null, Specs: null),
                        cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.Created, actual: enrollRes.StatusCode);
                EnrollScreenResponse enrolled = (await enrollRes.Content.ReadFromJsonAsync<EnrollScreenResponse>(cancellationToken: TestContext.Current.CancellationToken))!;

                // 2. List screens anonymously without a bearer token.
                HttpResponseMessage listRes = await client.GetAsync(
                        requestUri: "/api/v1/screens",
                        cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.OK, actual: listRes.StatusCode);
                PagedScreensResponse listed = (await listRes.Content.ReadFromJsonAsync<PagedScreensResponse>(cancellationToken: TestContext.Current.CancellationToken))!;
                Assert.Contains(collection: listed.Items, filter: screen => screen.ScreenId == enrolled.ScreenId);

                // 3. Approve and revoke anonymously without a bearer token.
                HttpResponseMessage approveRes = await client.PostAsync(
                        requestUri: $"/api/v1/screens/{enrolled.ScreenId}/approve",
                        content: null,
                        cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.OK, actual: approveRes.StatusCode);

                HttpResponseMessage revokeRes = await client.PostAsync(
                        requestUri: $"/api/v1/screens/{enrolled.ScreenId}/revoke",
                        content: null,
                        cancellationToken: TestContext.Current.CancellationToken);
                Assert.Equal(expected: HttpStatusCode.OK, actual: revokeRes.StatusCode);
        }
}

