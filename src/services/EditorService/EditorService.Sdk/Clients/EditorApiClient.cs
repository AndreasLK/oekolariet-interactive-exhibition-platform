using System.Net.Http.Json;
using System.Text.Json;
using EditorService.Sdk.EditLocks.Responses;
using EditorService.Sdk.EditLocks.Reuests;
using EditorService.Sdk.Errors;
using EditorService.Sdk.Games.Requests;
using EditorService.Sdk.Games.Responses;
using EditorService.Sdk.SortingGames.Responses;

namespace EditorService.Sdk.Clients
{
        /// <summary>
        /// Calls EditorService.Api. One method per endpoint, so pages never write URLs themselves.
        /// </summary>
        public sealed class EditorApiClient
        {
                private const string LOCK_TOKEN_HEADER = "X-Lock-Token";

                private readonly HttpClient _httpClient;

                /// <summary>
                /// Initializes a new instance of the <see cref="EditorApiClient"/> class.
                /// </summary>
                /// <param name="httpClient">The HttpClient with BaseAddress set to EditorService.Api.</param>
                public EditorApiClient(HttpClient httpClient)
                {
                        this._httpClient = httpClient;
                }

                // ---------- Games ----------

                /// <summary>Gets all games. GET api/v1/games</summary>
                public async Task<IReadOnlyList<GameResponse>> GetGamesAsync(CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this._httpClient.GetAsync(requestUri: "api/v1/games", cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);

                        List<GameResponse>? games = await response.Content.ReadFromJsonAsync<List<GameResponse>>(cancellationToken: cancellationToken);
                        return games ?? [];
                }

                /// <summary>Creates a new sorting game as a draft. POST api/v1/games/sorting</summary>
                public async Task<GameResponse> CreateSortingGameAsync(string title, CancellationToken cancellationToken = default)
                {
                        CreateSortingGameRequest request = new(Title: title);

                        HttpResponseMessage response = await this._httpClient.PostAsJsonAsync(requestUri: "api/v1/games/sorting", value: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);

                        return await ReadRequiredAsync<GameResponse>(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Gets a sorting game with all categories, items and layout. GET api/v1/sorting-games/{gameId}</summary>
                public async Task<SortingGameDetailsResponse> GetSortingGameAsync(Guid gameId, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this._httpClient.GetAsync(requestUri: $"api/v1/sorting-games/{gameId}", cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);

                        return await ReadRequiredAsync<SortingGameDetailsResponse>(response: response, cancellationToken: cancellationToken);
                }

                // ---------- Edit lock ----------

                /// <summary>Takes the edit lock, so only this employee can change the game. POST api/v1/games/{gameId}/lock</summary>
                public async Task<EditLockResponse> AcquireLockAsync(Guid gameId, string deviceName, CancellationToken cancellationToken = default)
                {
                        AcquireLockRequest request = new(DeviceName: deviceName);

                        HttpResponseMessage response = await this._httpClient.PostAsJsonAsync(requestUri: $"api/v1/games/{gameId}/lock", value: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);

                        return await ReadRequiredAsync<EditLockResponse>(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Keeps the lock alive for another 15 minutes. PUT api/v1/games/{gameId}/lock</summary>
                public async Task RenewLockAsync(Guid gameId, Guid lockToken, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/games/{gameId}/lock", lockToken: lockToken, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Gives the lock back, so others can edit the game. DELETE api/v1/games/{gameId}/lock</summary>
                public async Task ReleaseLockAsync(Guid gameId, Guid lockToken, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Delete, requestUri: $"api/v1/games/{gameId}/lock", lockToken: lockToken, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                // ---------- Helpers ----------

                /// <summary>
                /// Sends a request without a body and with the X-Lock-Token header.
                /// </summary>
                private async Task<HttpResponseMessage> SendWithLockAsync(HttpMethod method, string requestUri, Guid lockToken, CancellationToken cancellationToken)
                {
                        using HttpRequestMessage request = new(method: method, requestUri: requestUri);
                        request.Headers.Add(name: LOCK_TOKEN_HEADER, value: lockToken.ToString());

                        return await this._httpClient.SendAsync(request: request, cancellationToken: cancellationToken);
                }

                /// <summary>
                /// Sends a request with a JSON body and with the X-Lock-Token header.
                /// </summary>
                private async Task<HttpResponseMessage> SendWithLockAsync<TBody>(HttpMethod method, string requestUri, Guid lockToken, TBody body, CancellationToken cancellationToken)
                {
                        using HttpRequestMessage request = new(method: method, requestUri: requestUri);
                        request.Headers.Add(name: LOCK_TOKEN_HEADER, value: lockToken.ToString());
                        request.Content = JsonContent.Create(inputValue: body);

                        return await this._httpClient.SendAsync(request: request, cancellationToken: cancellationToken);
                }

                /// <summary>
                /// Reads the JSON body. The API always sends one on success, so a missing body is a bug.
                /// </summary>
                private static async Task<T> ReadRequiredAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
                {
                        T? value = await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken);
                        return value ?? throw new InvalidOperationException(message: $"The Editor API returned an empty {typeof(T).Name}.");
                }

                /// <summary>
                /// Does nothing on success. On an error, reads the ProblemDetails from the API and throws an EditorApiException.
                /// </summary>
                private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
                {
                        // 1. Success (200, 201, 204): nothing to do.
                        if (response.IsSuccessStatusCode)
                        {
                                return;
                        }

                        // 2. Try to read the ProblemDetails. Some errors have no body, e.g. 404 for a wrong URL.
                        ProblemDetailsResponse? problem = null;
                        try
                        {
                                problem = await response.Content.ReadFromJsonAsync<ProblemDetailsResponse>(cancellationToken: cancellationToken);
                        }
                        catch (JsonException)
                        {
                                // The body was not ProblemDetails JSON. We fall back to the status code below.
                        }

                        // 3. Throw an exception the UI can show.
                        int statusCode = (int)response.StatusCode;
                        string title = problem?.Title ?? response.ReasonPhrase ?? "Fejl";
                        string message = problem?.Detail ?? title;
                        throw new EditorApiException(statusCode: statusCode, title: title, message: message);
                }
        }
}
