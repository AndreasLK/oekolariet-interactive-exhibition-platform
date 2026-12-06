using System.Globalization;
using System.Net.Http.Json;
using HighscoreService.Sdk.Exceptions;
using HighscoreService.Sdk.Models.Highscores.Requests;
using HighscoreService.Sdk.Models.Highscores.Responses;
using HighscoreService.Sdk.Models.Statistics.Requests;
using HighscoreService.Sdk.Models.Statistics.Responses;

namespace HighscoreService.Sdk.Client
{
        /// <summary>
        /// Low-level HTTP client targeting a single Highscore Service endpoint (Hub or Screen).
        /// </summary>
        /// <param name="httpClient">Configured HTTP client.</param>
        internal sealed class HttpHighscoreEndpointClient(HttpClient httpClient)
        {
                private const string BASE_ROUTE = "api/v1/highscores";

                private readonly HttpClient _httpClient = httpClient;

                public async Task<HighscoreResponse> RecordAsync(
                        RecordHighscoreRequest request,
                        CancellationToken cancellationToken)
                {
                        using HttpResponseMessage response = await this._httpClient.PostAsJsonAsync(
                                requestUri: BASE_ROUTE,
                                value: request,
                                cancellationToken: cancellationToken);

                        await EnsureSuccessAsync(response, cancellationToken);
                        HighscoreResponse? result = await response.Content.ReadFromJsonAsync<HighscoreResponse>(
                                cancellationToken: cancellationToken);

                        return result ?? throw new HighscoreServiceApiException(
                                statusCode: response.StatusCode,
                                problemDetails: null,
                                message: "Highscore API returned an empty response body.");
                }

                public async Task<PagedHighscoreResponse> QueryAsync(
                        HighscoreQueryRequest query,
                        CancellationToken cancellationToken)
                {
                        using HttpResponseMessage response = await this._httpClient.PostAsJsonAsync(
                                requestUri: $"{BASE_ROUTE}/query",
                                value: query,
                                cancellationToken: cancellationToken);

                        await EnsureSuccessAsync(response, cancellationToken);
                        PagedHighscoreResponse? result = await response.Content.ReadFromJsonAsync<PagedHighscoreResponse>(
                                cancellationToken: cancellationToken);

                        return result ?? new PagedHighscoreResponse(
                                Items: [],
                                TotalCount: 0,
                                Page: query.Page,
                                PageSize: query.PageSize);
                }

                public async Task<HighscoreStatisticsResponse> GetStatisticsAsync(
                        HighscoreQueryRequest query,
                        CancellationToken cancellationToken)
                {
                        using HttpResponseMessage response = await this._httpClient.PostAsJsonAsync(
                                requestUri: $"{BASE_ROUTE}/statistics",
                                value: query,
                                cancellationToken: cancellationToken);

                        await EnsureSuccessAsync(response, cancellationToken);
                        HighscoreStatisticsResponse? result = await response.Content.ReadFromJsonAsync<HighscoreStatisticsResponse>(
                                cancellationToken: cancellationToken);

                        return result ?? throw new HighscoreServiceApiException(
                                statusCode: response.StatusCode,
                                problemDetails: null,
                                message: "Statistics API returned an empty response body.");
                }

                public async Task<GameAnalyticsResponse> GetGameAnalyticsAsync(
                        Guid gameId,
                        GameAnalyticsQueryRequest query,
                        CancellationToken cancellationToken)
                {
                        string requestUri = BuildGameAnalyticsUri(gameId: gameId, query: query);
                        using HttpResponseMessage response = await this._httpClient.GetAsync(
                                requestUri: requestUri,
                                cancellationToken: cancellationToken);

                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                        GameAnalyticsResponse? result = await response.Content.ReadFromJsonAsync<GameAnalyticsResponse>(
                                cancellationToken: cancellationToken);

                        return result ?? throw new HighscoreServiceApiException(
                                statusCode: response.StatusCode,
                                problemDetails: null,
                                message: "Game analytics API returned an empty response body.");
                }

                public async Task<TopRankSummaryResponse> GetTopRankSummaryAsync(
                        Guid gameId,
                        int topN,
                        TopRankSummaryQueryRequest query,
                        CancellationToken cancellationToken)
                {
                        string requestUri = BuildTopRankSummaryUri(gameId: gameId, topN: topN, query: query);
                        using HttpResponseMessage response = await this._httpClient.GetAsync(
                                requestUri: requestUri,
                                cancellationToken: cancellationToken);

                        await EnsureSuccessAsync(response: response, cancellationToken: cancellationToken);
                        TopRankSummaryResponse? result = await response.Content.ReadFromJsonAsync<TopRankSummaryResponse>(
                                cancellationToken: cancellationToken);

                        return result ?? throw new HighscoreServiceApiException(
                                statusCode: response.StatusCode,
                                problemDetails: null,
                                message: "Top-rank summary API returned an empty response body.");
                }

                private static string BuildGameAnalyticsUri(
                        Guid gameId,
                        GameAnalyticsQueryRequest query)
                {
                        List<string> queryParts =
                        [
                                $"maxScore={query.MaxScore.ToString(provider: CultureInfo.InvariantCulture)}"
                        ];

                        AppendFilterQueryParts(
                                queryParts: queryParts,
                                from: query.From,
                                to: query.To,
                                minAge: query.MinAge,
                                maxAge: query.MaxAge);

                        return $"{BASE_ROUTE}/games/{gameId}/statistics?{string.Join(separator: "&", values: queryParts)}";
                }

                private static string BuildTopRankSummaryUri(
                        Guid gameId,
                        int topN,
                        TopRankSummaryQueryRequest query)
                {
                        List<string> queryParts = [];
                        AppendFilterQueryParts(
                                queryParts: queryParts,
                                from: query.From,
                                to: query.To,
                                minAge: query.MinAge,
                                maxAge: query.MaxAge);

                        string route = $"{BASE_ROUTE}/games/{gameId}/statistics/top/{topN.ToString(provider: CultureInfo.InvariantCulture)}";
                        return queryParts.Count == 0
                                ? route
                                : $"{route}?{string.Join(separator: "&", values: queryParts)}";
                }

                private static void AppendFilterQueryParts(
                        List<string> queryParts,
                        DateTimeOffset? from,
                        DateTimeOffset? to,
                        int? minAge,
                        int? maxAge)
                {
                        if (from.HasValue)
                        {
                                queryParts.Add(item: $"from={Uri.EscapeDataString(stringToEscape: from.Value.ToString(format: "O", formatProvider: CultureInfo.InvariantCulture))}");
                        }

                        if (to.HasValue)
                        {
                                queryParts.Add(item: $"to={Uri.EscapeDataString(stringToEscape: to.Value.ToString(format: "O", formatProvider: CultureInfo.InvariantCulture))}");
                        }

                        if (minAge.HasValue)
                        {
                                queryParts.Add(item: $"minAge={minAge.Value.ToString(provider: CultureInfo.InvariantCulture)}");
                        }

                        if (maxAge.HasValue)
                        {
                                queryParts.Add(item: $"maxAge={maxAge.Value.ToString(provider: CultureInfo.InvariantCulture)}");
                        }
                }

                public async Task DeleteByIdAsync(
                        Guid id,
                        CancellationToken cancellationToken)
                {
                        using HttpResponseMessage response = await this._httpClient.DeleteAsync(
                                requestUri: $"{BASE_ROUTE}/{id}",
                                cancellationToken: cancellationToken);

                        await EnsureSuccessAsync(response, cancellationToken);
                }

                public async Task DeleteByGameIdAsync(
                        Guid gameId,
                        CancellationToken cancellationToken)
                {
                        using HttpResponseMessage response = await this._httpClient.DeleteAsync(
                                requestUri: $"{BASE_ROUTE}/games/{gameId}",
                                cancellationToken: cancellationToken);

                        await EnsureSuccessAsync(response, cancellationToken);
                }

                private static async Task EnsureSuccessAsync(
                        HttpResponseMessage response,
                        CancellationToken cancellationToken)
                {
                        if (response.IsSuccessStatusCode)
                        {
                                return;
                        }

                        HighscoreProblemDetails? problem = null;
                        try
                        {
                                problem = await response.Content.ReadFromJsonAsync<HighscoreProblemDetails>(
                                        cancellationToken: cancellationToken);
                        }
                        catch
                        {
                                // Ignore non-JSON error bodies and surface the HTTP status code.
                        }

                        string detail = problem?.Detail ?? problem?.Title ?? response.ReasonPhrase ?? "Request failed.";
                        throw new HighscoreServiceApiException(
                                statusCode: response.StatusCode,
                                problemDetails: problem,
                                message: $"HighscoreService request failed ({(int)response.StatusCode}): {detail}");
                }
        }
}

