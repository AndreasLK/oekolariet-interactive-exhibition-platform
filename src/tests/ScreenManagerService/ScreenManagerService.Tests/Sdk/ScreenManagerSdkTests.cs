using System.Net;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ScreenManagerService.Sdk;
using ScreenManagerService.Sdk.Clients;
using ScreenManagerService.Sdk.Exceptions;
using ScreenManagerService.Sdk.Models.Screens.Requests;
using ScreenManagerService.Sdk.Models.Screens.Responses;

namespace ScreenManagerService.Tests.Sdk;

/// <summary>
/// Unit tests for <see cref="ScreenManagerClient"/> Refit serialization, subpath handling, and ProblemDetails mapping.
/// </summary>
public sealed class ScreenManagerSdkTests
{
        [Fact]
        public async Task Client_PreservesPathBaseSubpath_AndMapsProblemDetails()
        {
                RecordingHandler handler = new RecordingHandler(responder: request =>
                {
                        if (request.RequestUri!.AbsolutePath.EndsWith(value: "/enroll", comparisonType: StringComparison.Ordinal))
                        {
                                const string JSON = """
                                        {"screenId":"11111111-1111-1111-1111-111111111111","nodeId":"kiosk-1","registrationStatus":"Pending","secret":"abc","isNewRegistration":true}
                                        """;
                                return new HttpResponseMessage(statusCode: HttpStatusCode.Created)
                                {
                                        Content = new StringContent(content: JSON, encoding: Encoding.UTF8, mediaType: "application/json")
                                };
                        }

                        const string PROBLEM = """
                                {"type":"about:blank","title":"Screen not approved","status":403,"detail":"Screen is pending approval."}
                                """;
                        return new HttpResponseMessage(statusCode: HttpStatusCode.Forbidden)
                        {
                                Content = new StringContent(content: PROBLEM, encoding: Encoding.UTF8, mediaType: "application/problem+json")
                        };
                });

                ServiceCollection services = new ServiceCollection();
                services.AddScreenManagerClient(configureOptions: options => options.BaseAddress = "https://exhibition.local/screen-manager")
                        .ConfigurePrimaryHttpMessageHandler(configureHandler: () => handler);

                await using ServiceProvider provider = services.BuildServiceProvider();
                IScreenManagerClient client = provider.GetRequiredService<IScreenManagerClient>();

                EnrollScreenResponse enrolled = await client.EnrollAsync(
                        request: new EnrollScreenRequest(
                                NodeId: "kiosk-1",
                                MacAddress: null,
                                Name: null,
                                Location: null,
                                LocalIpAddress: null,
                                ReachableBaseUrl: null,
                                Specs: null),
                        cancellationToken: TestContext.Current.CancellationToken);

                Assert.Equal(expected: "/screen-manager/api/v1/screens/enroll", actual: handler.LastRequestUri?.AbsolutePath);
                Assert.True(condition: enrolled.IsNewRegistration);

                ScreenManagerApiException ex = await Assert.ThrowsAsync<ScreenManagerApiException>(testCode: () =>
                        client.RecordHeartbeatAsync(
                                screenId: enrolled.ScreenId,
                                request: new RecordScreenHeartbeatRequest(
                                        LocalIpAddress: null,
                                        ReachableBaseUrl: null,
                                        AppVersion: null,
                                        Specs: null,
                                        AcknowledgedCommandIds: null),
                                cancellationToken: TestContext.Current.CancellationToken));

                Assert.Equal(expected: HttpStatusCode.Forbidden, actual: ex.StatusCode);
                Assert.Equal(expected: "Screen is pending approval.", actual: ex.Message);
                Assert.NotNull(@object: ex.ProblemDetails);
        }

        private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
        {
                public Uri? LastRequestUri { get; private set; }

                protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                {
                        this.LastRequestUri = request.RequestUri;
                        return Task.FromResult(result: responder(arg: request));
                }
        }
}

