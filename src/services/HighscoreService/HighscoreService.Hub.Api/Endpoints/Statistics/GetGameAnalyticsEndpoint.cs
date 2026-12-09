using HighscoreService.Application.Interfaces.Queries;
using HighscoreService.Application.Models;
using HighscoreService.Hub.Api.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace HighscoreService.Hub.Api.Endpoints.Statistics
{
        /// <summary>
        /// Maps the per-game numeric analytics endpoint for EditorService and authorized callers.
        /// </summary>
        /// <remarks>
        /// WHY: Returns strictly numeric aggregates (no player names, MAC addresses, or individual highscore rows)
        /// using <c>EditorService</c>'s supplied <c>maxScore</c> so difficulty tuning stays privacy-safe.
        /// </remarks>
        public static class GetGameAnalyticsEndpoint
        {
                /// <summary>
                /// Registers <c>GET /api/v1/highscores/games/{gameId}/statistics</c>.
                /// </summary>
                /// <param name="app">The endpoint route builder.</param>
                /// <returns>The route builder.</returns>
                public static IEndpointRouteBuilder MapGameAnalytics(this IEndpointRouteBuilder app)
                {
                        app.MapGet(pattern: "/api/v1/highscores/games/{gameId:guid}/statistics", handler: HandleGetAsync)
                                .RequireAuthorization(policyNames: HubAuthSetup.POLICY_GAME_STATISTICS_READ)
                                .WithName(endpointName: "HubGetGameAnalytics");

                        return app;
                }

                private static async Task<IResult> HandleGetAsync(
                        [FromRoute] Guid gameId,
                        [AsParameters] GameAnalyticsQueryParameters parameters,
                        [FromServices] IGameAnalyticsQueryHandler handler,
                        CancellationToken cancellationToken)
                {
                        GameAnalyticsQuery query = new(
                                GameId: gameId,
                                FromUtc: parameters.From,
                                ToUtc: parameters.To,
                                MinAge: parameters.MinAge,
                                MaxAge: parameters.MaxAge,
                                MaxScore: parameters.MaxScore ?? 0);

                        GameAnalyticsReport report = await handler.HandleAsync(
                                query: query,
                                cancellationToken: cancellationToken);

                        return Results.Ok(value: report);
                }
        }
}

