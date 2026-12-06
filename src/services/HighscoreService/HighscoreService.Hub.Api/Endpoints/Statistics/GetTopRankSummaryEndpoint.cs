using HighscoreService.Application.Interfaces.Queries;
using HighscoreService.Application.Models;
using HighscoreService.Hub.Api.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace HighscoreService.Hub.Api.Endpoints.Statistics
{
        /// <summary>
        /// Maps the dynamic Top-N scoreboard percentage endpoint for customizable scoreboard cutoffs.
        /// </summary>
        /// <remarks>
        /// WHY: Keeps scoreboard cutoff <c>topN</c> caller-driven so <c>EditorService</c> can inspect Top-X
        /// inclusion and miss rates without hardcoding a single Top-10 threshold.
        /// </remarks>
        public static class GetTopRankSummaryEndpoint
        {
                /// <summary>
                /// Registers <c>GET /api/v1/highscores/games/{gameId}/statistics/top/{topN}</c>.
                /// </summary>
                /// <param name="app">The endpoint route builder.</param>
                /// <returns>The route builder.</returns>
                public static IEndpointRouteBuilder MapTopRankSummary(this IEndpointRouteBuilder app)
                {
                        app.MapGet(
                                pattern: "/api/v1/highscores/games/{gameId:guid}/statistics/top/{topN:int}",
                                handler: HandleGetAsync)
                                .RequireAuthorization(policyNames: HubAuthSetup.POLICY_GAME_STATISTICS_READ)
                                .WithName(endpointName: "HubGetGameTopRankSummary");

                        return app;
                }

                private static async Task<IResult> HandleGetAsync(
                        [FromRoute] Guid gameId,
                        [FromRoute] int topN,
                        [AsParameters] TopRankSummaryQueryParameters parameters,
                        [FromServices] ITopRankSummaryQueryHandler handler,
                        CancellationToken cancellationToken)
                {
                        TopRankSummaryQuery query = new(
                                GameId: gameId,
                                TopN: topN,
                                FromUtc: parameters.From,
                                ToUtc: parameters.To,
                                MinAge: parameters.MinAge,
                                MaxAge: parameters.MaxAge);

                        TopRankSummaryReport report = await handler.HandleAsync(
                                query: query,
                                cancellationToken: cancellationToken);

                        return Results.Ok(value: report);
                }
        }
}

