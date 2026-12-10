using EditorService.Sdk.EditLocks.Responses;
using EditorService.Sdk.EditLocks.Reuests;
using EditorService.Sdk.Errors;
using EditorService.Sdk.Games.Requests;
using EditorService.Sdk.Games.Responses;
using EditorService.Sdk.Screens.Responses;
using EditorService.Sdk.SortingGames.Requests;
using EditorService.Sdk.SortingGames.Requests.CategoryItems;
using EditorService.Sdk.SortingGames.Requests.CategoryRecievers;
using EditorService.Sdk.SortingGames.Responses;
using EditorService.Sdk.SortingGames.Responses.CategoryItems;
using EditorService.Sdk.SortingGames.Responses.CategoryRecievers;
using EditorService.Sdk.Statistics.Responses;
using System.Net.Http.Json;
using System.Text.Json;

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

                /// <summary>Chooses the template (the stage's look) for a game. PUT api/v1/games/{gameId}/template</summary>
                public async Task UpdateGameTemplateAsync(Guid gameId, Guid lockToken, Guid templateId, CancellationToken cancellationToken = default)
                {
                        UpdateGameTemplateRequest request = new(TemplateId: templateId);

                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/games/{gameId}/template", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Changes the shape of the screen the game is made for. PUT api/v1/games/{gameId}/screen-format</summary>
                public async Task ChangeScreenFormatAsync(Guid gameId, Guid lockToken, string screenFormat, CancellationToken cancellationToken = default)
                {
                        ChangeScreenFormatRequest request = new(ScreenFormat: screenFormat);

                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/games/{gameId}/screen-format", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Sets or clears the optional background image for a game. PUT api/v1/games/{gameId}/background-image</summary>
                public async Task ChangeBackgroundImageAsync(Guid gameId, Guid lockToken, Guid? backgroundImageId, CancellationToken cancellationToken = default)
                {
                        ChangeBackgroundImageRequest request = new(BackgroundImageId: backgroundImageId);

                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/games/{gameId}/background-image", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>
                /// Deletes the game with all its content, and its highscores in HighscoreService. DELETE api/v1/games/{gameId}
                /// Needs the edit lock. Throws EditorApiException with status 503 when HighscoreService cannot be reached;
                /// then nothing is deleted.
                /// </summary>
                public async Task DeleteGameAsync(Guid gameId, Guid lockToken, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Delete, requestUri: $"api/v1/games/{gameId}", lockToken: lockToken, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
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


                // ---------- Category receivers ----------

                /// <summary>Adds a category to a sorting game. POST api/v1/sorting-games/{gameId}/receivers</summary>
                public async Task<CategoryReceiverResponse> AddCategoryReceiverAsync(Guid gameId, Guid lockToken, AddCategoryReceiverRequest request, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Post, requestUri: $"api/v1/sorting-games/{gameId}/receivers", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);

                        return await ReadRequiredAsync<CategoryReceiverResponse>(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Changes the name, color and image of a category. PUT api/v1/sorting-games/{gameId}/receivers/{receiverId}</summary>
                public async Task UpdateCategoryReceiverAsync(Guid gameId, Guid receiverId, Guid lockToken, UpdateCategoryReceiverRequest request, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/sorting-games/{gameId}/receivers/{receiverId}", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Removes a category and all its items. DELETE api/v1/sorting-games/{gameId}/receivers/{receiverId}</summary>
                public async Task RemoveCategoryReceiverAsync(Guid gameId, Guid receiverId, Guid lockToken, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Delete, requestUri: $"api/v1/sorting-games/{gameId}/receivers/{receiverId}", lockToken: lockToken, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }


                // ---------- Category items ----------

                /// <summary>Adds an item to a category. POST api/v1/sorting-games/{gameId}/items</summary>
                public async Task<CategoryItemResponse> AddCategoryItemAsync(Guid gameId, Guid lockToken, AddCategoryItemRequest request, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Post, requestUri: $"api/v1/sorting-games/{gameId}/items", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);

                        return await ReadRequiredAsync<CategoryItemResponse>(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Changes the name, explanation and image of an item. PUT api/v1/sorting-games/{gameId}/items/{itemId}</summary>
                public async Task UpdateCategoryItemAsync(Guid gameId, Guid itemId, Guid lockToken, UpdateCategoryItemRequest request, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/sorting-games/{gameId}/items/{itemId}", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Removes an item. DELETE api/v1/sorting-games/{gameId}/items/{itemId}</summary>
                public async Task RemoveCategoryItemAsync(Guid gameId, Guid itemId, Guid lockToken, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Delete, requestUri: $"api/v1/sorting-games/{gameId}/items/{itemId}", lockToken: lockToken, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }


                // ---------- Layout ----------

                /// <summary>Changes how long one round of the game lasts. PUT api/v1/sorting-games/{gameId}/duration</summary>
                public async Task ChangeDurationAsync(Guid gameId, Guid lockToken, ChangeDurationRequest request, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/sorting-games/{gameId}/duration", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Moves a category to a new place on the stage. PUT api/v1/sorting-games/{gameId}/receivers/{receiverId}/position</summary>
                public async Task MoveCategoryReceiverAsync(Guid gameId, Guid receiverId, Guid lockToken, MoveCategoryReceiverRequest request, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/sorting-games/{gameId}/receivers/{receiverId}/position", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Makes a category larger or smaller. PUT api/v1/sorting-games/{gameId}/receivers/{receiverId}/scale</summary>
                public async Task ResizeCategoryReceiverAsync(Guid gameId, Guid receiverId, Guid lockToken, ResizeCategoryReceiverRequest request, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/sorting-games/{gameId}/receivers/{receiverId}/scale", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Makes an item larger or smaller. PUT api/v1/sorting-games/{gameId}/items/{itemId}/scale</summary>
                public async Task ResizeCategoryItemAsync(Guid gameId, Guid itemId, Guid lockToken, ResizeCategoryItemRequest request, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/sorting-games/{gameId}/items/{itemId}/scale", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Moves or resizes the area where an item appears. PUT api/v1/sorting-games/{gameId}/items/{itemId}/spawn-area</summary>
                public async Task ChangeSpawnAreaAsync(Guid gameId, Guid itemId, Guid lockToken, ChangeSpawnAreaRequest request, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/sorting-games/{gameId}/items/{itemId}/spawn-area", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>Changes how often an item appears, e.g. 3 times every 10 seconds. PUT api/v1/sorting-games/{gameId}/items/{itemId}/spawn-rate</summary>
                public async Task ChangeSpawnRateAsync(Guid gameId, Guid itemId, Guid lockToken, ChangeSpawnRateRequest request, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Put, requestUri: $"api/v1/sorting-games/{gameId}/items/{itemId}/spawn-rate", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                }

                // ---------- Publishing ----------

                /// <summary>
                /// Gets the approved exhibition screens the game can be published to. GET api/v1/screens
                /// Throws EditorApiException with status 503 when the screens cannot be fetched right now.
                /// </summary>
                public async Task<IReadOnlyList<ScreenResponse>> GetScreensAsync(CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this._httpClient.GetAsync(requestUri: "api/v1/screens", cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);

                        List<ScreenResponse>? screens = await response.Content.ReadFromJsonAsync<List<ScreenResponse>>(cancellationToken: cancellationToken);
                        return screens ?? [];
                }

                /// <summary>
                /// Publishes the game and sends it to the chosen screens. POST api/v1/games/{gameId}/publish
                /// Returns 200 even if some screens did not get it; the outcome for each screen is in the response.
                /// </summary>
                /// <param name="gameId">Identifier of the game to publish.</param>
                /// <param name="lockToken">Active edit lock token held by the current editor session.</param>
                /// <param name="screenIds">Target screen identifiers to receive the published package.</param>
                /// <param name="force">
                /// When <see langword="true"/>, instructs ScreenManager and the target screens to activate the new UI
                /// immediately even if a guest session is active. Defaults to <see langword="false"/>.
                /// </param>
                /// <param name="cancellationToken">Token used to cancel the HTTP request.</param>
                /// <returns>The updated game summary and per-screen delivery outcome.</returns>
                public async Task<PublishResultResponse> PublishGameAsync(
                        Guid gameId,
                        Guid lockToken,
                        IReadOnlyList<Guid> screenIds,
                        bool force = false,
                        CancellationToken cancellationToken = default)
                {
                        PublishGameRequest request = new(ScreenIds: screenIds, Force: force);

                        HttpResponseMessage response = await this.SendWithLockAsync(method: HttpMethod.Post, requestUri: $"api/v1/games/{gameId}/publish", lockToken: lockToken, body: request, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);

                        return await ReadRequiredAsync<PublishResultResponse>(response: response, cancellationToken: cancellationToken);
                }


                // ---------- Statistics ----------

                /// <summary>
                /// Gets the statistics of one game. GET api/v1/games/{gameId}/statistics
                /// Every filter is optional; leaving one out means "no limit".
                /// Throws EditorApiException with status 503 when HighscoreService cannot be reached right now.
                /// </summary>
                public async Task<GameStatisticsResponse> GetGameStatisticsAsync(
                        Guid gameId,
                        DateTimeOffset? fromUtc = null,
                        DateTimeOffset? toUtc = null,
                        int? minAge = null,
                        int? maxAge = null,
                        CancellationToken cancellationToken = default)
                {
                        // 1. Only the filters that are set go into the address.
                        //    Times are sent in ISO format and escaped, because "+01:00" would otherwise be read as a space.
                        List<string> filters = [];
                        if (fromUtc is not null)
                        {
                                filters.Add(item: $"fromUtc={Uri.EscapeDataString(stringToEscape: fromUtc.Value.ToString(format: "O"))}");
                        }
                        if (toUtc is not null)
                        {
                                filters.Add(item: $"toUtc={Uri.EscapeDataString(stringToEscape: toUtc.Value.ToString(format: "O"))}");
                        }
                        if (minAge is not null)
                        {
                                filters.Add(item: $"minAge={minAge.Value}");
                        }
                        if (maxAge is not null)
                        {
                                filters.Add(item: $"maxAge={maxAge.Value}");
                        }

                        // 2. Build the address, e.g. api/v1/games/{id}/statistics?minAge=10&maxAge=12
                        string requestUri = $"api/v1/games/{gameId}/statistics";
                        if (filters.Count > 0)
                        {
                                requestUri = requestUri + "?" + string.Join(separator: "&", values: filters);
                        }

                        // 3. Call the Api.
                        HttpResponseMessage response = await this._httpClient.GetAsync(requestUri: requestUri, cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);

                        return await ReadRequiredAsync<GameStatisticsResponse>(response: response, cancellationToken: cancellationToken);
                }

                /// <summary>
                /// Gets the screen document of a game, exactly as a screen would get it, for the editor's preview.
                /// </summary>
                /// <param name="gameId">The game.</param>
                /// <param name="cancellationToken">A token that cancels the operation.</param>
                /// <returns>The screen document as JSON.</returns>
                public async Task<GamePreviewResponse> GetGamePreviewAsync(Guid gameId, CancellationToken cancellationToken = default)
                {
                        HttpResponseMessage response = await this._httpClient.GetAsync(requestUri: $"api/v1/games/{gameId}/preview", cancellationToken: cancellationToken);
                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);

                        return await ReadRequiredAsync<GamePreviewResponse>(response: response, cancellationToken: cancellationToken);
                }
        }
}
