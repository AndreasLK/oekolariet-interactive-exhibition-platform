using HighscoreService.Domain.Entities;

namespace HighscoreService.Application.Models
{
        /// <summary>
        /// Lightweight PII-free projection of a single play used for single-game analytics aggregation.
        /// </summary>
        /// <param name="Score">Score achieved in the round.</param>
        /// <param name="Age">Optional player age.</param>
        /// <param name="RankingAtTimeOfScoring">Optional 1-based rank within the rolling window when scored.</param>
        /// <param name="ItemThrows">Per-item throw counts recorded during the round.</param>
        public sealed record GamePlayAnalyticsProjection(
                int Score,
                int? Age,
                int? RankingAtTimeOfScoring,
                IReadOnlyList<HighscoreItemThrow> ItemThrows);
}

