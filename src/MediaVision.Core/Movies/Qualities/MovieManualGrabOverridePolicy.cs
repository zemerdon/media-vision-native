using System;
using System.Collections.Generic;
using MediaVision.Core.DecisionEngine;
using MediaVision.Core.Optimization;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Movies.Qualities
{
    /// <summary>
    /// A deliberate interactive grab can waive preferences such as quality,
    /// size, custom formats, seeders and release terms. It cannot override
    /// identity, explicit blocklisting, unparseable releases, a saved Optimize
    /// contract or a broken decision engine. Post-download import remains
    /// independently validated under the normal manager's rules.
    /// </summary>
    public static class MovieManualGrabOverridePolicy
    {
        private static readonly HashSet<DownloadRejectionReason> NonOverridableReasons = new()
        {
            DownloadRejectionReason.Unknown,
            DownloadRejectionReason.UnableToParse,
            DownloadRejectionReason.Error,
            DownloadRejectionReason.DecisionError,
            DownloadRejectionReason.Blocklisted,
            DownloadRejectionReason.UnknownSeries,
            DownloadRejectionReason.UnknownEpisode,
            DownloadRejectionReason.MatchesAnotherSeries,
            DownloadRejectionReason.WrongSeries,
            DownloadRejectionReason.WrongEpisode,
            DownloadRejectionReason.WrongSeason
        };

        public static string GetUnsafeReason(RemoteMovie movie)
        {
            if (movie?.Movie == null || movie.Release == null)
            {
                return "Movie and release identity are required for an interactive override";
            }

            if (!movie.UserInvokedSearch ||
                movie.ReleaseSource != ReleaseSourceType.InteractiveSearch)
            {
                return "Only an explicit Movie interactive search can override release preferences";
            }

            if (movie.OptimizationMinimumSavingsPercent.HasValue)
            {
                return "A Movie Optimize download cannot override its saved savings contract";
            }

            var issue = MovieOptimizationSafetyPolicy.GetReleaseIssue(
                movie.Movie, movie.Release.Title, movie.ParsedMovieInfo);
            if (issue != null)
            {
                return issue;
            }

            var movieImdb = movie.Movie.ImdbId;
            var indexerIdentityConflicts = !string.IsNullOrWhiteSpace(movie.Release.ImdbId) &&
                !string.Equals(movieImdb, movie.Release.ImdbId, StringComparison.OrdinalIgnoreCase);
            var parsedIdentityConflicts = !string.IsNullOrWhiteSpace(movie.ParsedMovieInfo?.ImdbId) &&
                !string.Equals(movieImdb, movie.ParsedMovieInfo.ImdbId, StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(movieImdb) &&
                (indexerIdentityConflicts || parsedIdentityConflicts))
            {
                return "The indexer or parsed IMDb identity conflicts with the requested Movie";
            }

            if (!movie.DownloadAllowed &&
                (movie.Rejections == null || movie.Rejections.Count == 0))
            {
                return "Rejected release has no verified policy reason to override";
            }

            if (movie.Rejections != null)
            {
                foreach (var rejection in movie.Rejections)
                {
                    if (rejection == null ||
                        NonOverridableReasons.Contains(rejection.Reason))
                    {
                        return "Interactive override cannot bypass a blocked, unidentifiable or unsafe Movie release";
                    }
                }
            }

            return null;
        }
    }
}
