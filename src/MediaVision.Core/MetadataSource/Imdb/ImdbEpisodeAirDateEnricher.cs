using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MediaVision.Core.Tv;
using NLog;

namespace MediaVision.Core.MetadataSource.Imdb
{
    /// <summary>
    /// Supplements missing IMDb episode air dates from the existing TVDb
    /// provider, without changing the series' IMDb metadata authority.
    /// Only exact IMDb-series identities and unambiguous aired-order
    /// episode number + title matches are considered safe.
    /// </summary>
    public sealed class ImdbEpisodeAirDateEnricher : IImdbEpisodeAirDateEnricher
    {
        private readonly ITvdbSeriesSearch _tvdbSearch;
        private readonly IProvideSeriesInfo _tvdbInfo;
        private readonly ISeriesMetadataPreferencesService _preferences;
        private readonly Logger _logger;

        public ImdbEpisodeAirDateEnricher(
            ITvdbSeriesSearch tvdbSearch,
            IProvideSeriesInfo tvdbInfo,
            ISeriesMetadataPreferencesService preferences,
            Logger logger)
        {
            _tvdbSearch = tvdbSearch;
            _tvdbInfo = tvdbInfo;
            _preferences = preferences;
            _logger = logger;
        }

        public void FillMissingAirDates(Series imdbSeries, IList<Episode> imdbEpisodes)
        {
            var preview = Preview(imdbSeries, imdbEpisodes);
            if (imdbEpisodes == null || preview.Verified == 0)
            {
                return;
            }

            var accepted = preview.Episodes
                .Where(row => row.Status == "verified" && row.AirDateUtc.HasValue)
                .ToDictionary(
                    row => (row.SeasonNumber, row.EpisodeNumber),
                    row => row);

            var updated = 0;

            foreach (var episode in imdbEpisodes.Where(NeedsDate))
            {
                if (!accepted.TryGetValue((episode.SeasonNumber, episode.EpisodeNumber), out var matched))
                {
                    continue;
                }

                // The IMDb identity, title, numbering, monitoring and linked
                // file remain unchanged. Refresh already preserves this date.
                episode.AirDate = matched.AirDate;
                episode.AirDateUtc = matched.AirDateUtc;
                updated++;
            }

            if (updated > 0)
            {
                _logger.Debug("Filled {0} missing IMDb episode air dates with verified TVDb episode dates", updated);
            }
        }

        public void AppendVerifiedUpcomingEpisodes(Series imdbSeries, IList<Episode> imdbEpisodes)
        {
            if (imdbSeries == null ||
                imdbSeries.MetadataSource != SeriesMetadataSource.Imdb ||
                imdbEpisodes == null ||
                string.IsNullOrWhiteSpace(imdbSeries.ImdbId) ||
                !(_preferences.Get() ?? new SeriesMetadataPreferences()).TvdbEnabled)
            {
                return;
            }

            var imdbId = Parser.Parser.NormalizeImdbId(imdbSeries.ImdbId);
            if (imdbId == null)
            {
                return;
            }

            try
            {
                var seriesMatches = (_tvdbSearch.SearchForNewSeriesByImdbId(imdbId) ??
                    new List<Series>())
                    .Where(candidate => MatchesSeries(imdbSeries, candidate, imdbId))
                    .GroupBy(candidate => candidate.TvdbId).ToList();

                if (seriesMatches.Count != 1)
                {
                    return;
                }

                var tvdbId = seriesMatches[0].Key;
                var result = _tvdbInfo.GetSeriesInfo(tvdbId);
                if (result?.Item2 == null ||
                    !MatchesSeries(imdbSeries, result.Item1, imdbId) ||
                    result.Item1.TvdbId != tvdbId)
                {
                    return;
                }

                var local = imdbEpisodes
                    .Where(episode => episode != null &&
                        episode.SeasonNumber > 0 && episode.EpisodeNumber > 0 &&
                        Parser.Parser.NormalizeImdbId(episode.ForeignId) == episode.ForeignId)
                    .ToList();
                if (local.Count < 2 ||
                    local.GroupBy(episode => (episode.SeasonNumber, episode.EpisodeNumber))
                        .Any(group => group.Count() != 1))
                {
                    return;
                }

                var remote = result.Item2
                    .Where(episode => episode != null &&
                        episode.SeasonNumber > 0 && episode.EpisodeNumber > 0 &&
                        episode.TvdbId > 0)
                    .ToList();

                if (remote.GroupBy(episode => (episode.SeasonNumber, episode.EpisodeNumber))
                        .Any(group => group.Count() != 1) ||
                    remote.GroupBy(episode => episode.TvdbId).Any(group => group.Count() != 1))
                {
                    return;
                }

                var localBySlot = local.ToDictionary(
                    episode => (episode.SeasonNumber, episode.EpisodeNumber));
                var anchors = 0;
                foreach (var episode in remote)
                {
                    if (localBySlot.TryGetValue((episode.SeasonNumber, episode.EpisodeNumber),
                            out var sameSlot))
                    {
                        // A non-placeholder title disagreement means ordering
                        // may differ. Never fabricate downloads from the wrong
                        // numbering convention, even with an exact parent ID.
                        if (!MatchesEpisodeTitle(sameSlot.Title, episode.Title))
                        {
                            return;
                        }

                        anchors++;
                    }
                }

                if (anchors < 2)
                {
                    return;
                }

                var existingSlots = imdbEpisodes
                    .Where(episode => episode != null)
                    .Select(episode => (episode.SeasonNumber, episode.EpisodeNumber))
                    .ToHashSet();
                var maximumImdbNumber = local
                    .GroupBy(episode => episode.SeasonNumber)
                    .ToDictionary(group => group.Key,
                        group => group.Max(episode => episode.EpisodeNumber));
                var earliest = DateTime.UtcNow.AddDays(-14);
                var latest = DateTime.UtcNow.AddMonths(18);
                var added = 0;

                // Strictly append newly announced episodes, not gaps in old
                // seasons or specials. A refresh must never renumber or
                // replace existing IMDb/TVDb episode identities.
                foreach (var episode in remote.OrderBy(e => e.SeasonNumber)
                                              .ThenBy(e => e.EpisodeNumber))
                {
                    var slot = (episode.SeasonNumber, episode.EpisodeNumber);
                    if (existingSlots.Contains(slot) ||
                        episode.EpisodeNumber <= maximumImdbNumber
                            .GetValueOrDefault(episode.SeasonNumber) ||
                        !TryVerifiedDate(episode, out var airDate) ||
                        episode.AirDateUtc < earliest ||
                        episode.AirDateUtc > latest ||
                        string.IsNullOrWhiteSpace(episode.Title) ||
                        episode.Title.Equals("TBA", StringComparison.OrdinalIgnoreCase) ||
                        episode.Title.StartsWith("Episode #", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    imdbEpisodes.Add(new Episode
                    {
                        TvdbId = episode.TvdbId,
                        ForeignId = $"tvdb:{episode.TvdbId}",
                        SeasonNumber = episode.SeasonNumber,
                        EpisodeNumber = episode.EpisodeNumber,
                        Title = episode.Title,
                        AirDate = airDate,
                        AirDateUtc = episode.AirDateUtc,
                        Runtime = episode.Runtime
                    });
                    existingSlots.Add(slot);
                    added++;
                }

                if (added > 0)
                {
                    // Only fill absent scheduling information from the same
                    // independently verified provider identity.
                    if (string.IsNullOrWhiteSpace(imdbSeries.AirTime))
                    {
                        imdbSeries.AirTime = result.Item1.AirTime;
                    }

                    _logger.Info(
                        "IMDb-owned Series {0}: added {1} uniquely numbered, verified TVDb upcoming episode(s) for monitoring without transferring ownership.",
                        imdbId,
                        added);
                }
            }
            catch (Exception ex)
            {
                // IMDb stays usable through all TVDb outages. Do not turn
                // optional scheduling failures into episode deletions.
                _logger.Debug(ex,
                    "Optional TVDb upcoming-episode discovery unavailable for IMDb Series {0}.",
                    imdbId);
            }
        }

        public TvdbAirDateFallbackPreview Preview(Series imdbSeries, IList<Episode> imdbEpisodes)
        {
            var preview = new TvdbAirDateFallbackPreview
            {
                SeriesId = imdbSeries?.Id ?? 0,
                SeriesTitle = imdbSeries?.Title,
                ImdbId = imdbSeries?.ImdbId,
                TvdbId = imdbSeries?.TvdbId ?? 0
            };

            if (imdbSeries == null ||
                imdbSeries.MetadataSource != SeriesMetadataSource.Imdb)
            {
                preview.Blockers.Add("Only IMDb-owned Series can use TVDb as a date-only fallback.");
                return preview;
            }

            var missing = (imdbEpisodes ?? new List<Episode>())
                .Where(NeedsDate)
                .ToList();

            foreach (var episode in missing)
            {
                preview.Episodes.Add(new TvdbAirDateFallbackRow
                {
                    EpisodeId = episode.Id,
                    SeasonNumber = episode.SeasonNumber,
                    EpisodeNumber = episode.EpisodeNumber,
                    ImdbEpisodeId = episode.ForeignId,
                    ImdbTitle = episode.Title,
                    Reason = "No verified TVDb air date available."
                });
            }

            if (missing.Count == 0)
            {
                return preview;
            }

            if (string.IsNullOrWhiteSpace(imdbSeries.ImdbId))
            {
                preview.Blockers.Add("This IMDb-owned Series does not have a verified IMDb ID.");
                return preview;
            }

            var settings = _preferences.Get() ?? new SeriesMetadataPreferences();
            if (!settings.TvdbEnabled)
            {
                preview.Blockers.Add("TVDb is disabled in Series metadata source settings.");
                return preview;
            }

            try
            {
                var imdbId = Parser.Parser.NormalizeImdbId(imdbSeries.ImdbId);
                if (imdbId == null)
                {
                    preview.Blockers.Add("The IMDb Series ID is invalid.");
                    return preview;
                }

                // No title-based Series matching: remakes and local editions
                // make title-only resolution unsafe.
                var candidates = _tvdbSearch.SearchForNewSeriesByImdbId(imdbId)?
                    .Where(candidate => MatchesSeries(imdbSeries, candidate, imdbId))
                    .GroupBy(candidate => candidate.TvdbId)
                    .ToList();

                if (candidates?.Count != 1)
                {
                    preview.Blockers.Add("No unique TVDb Series with the exact IMDb identity was found.");
                    return preview;
                }

                var tvdbId = candidates[0].Key;
                var result = _tvdbInfo.GetSeriesInfo(tvdbId);
                var remoteSeries = result?.Item1;
                if (!MatchesSeries(imdbSeries, remoteSeries, imdbId) ||
                    remoteSeries.TvdbId != tvdbId ||
                    result.Item2 == null)
                {
                    preview.Blockers.Add("TVDb details did not verify the exact IMDb Series identity.");
                    return preview;
                }

                preview.TvdbId = tvdbId;
                var uniqueRemote = result.Item2
                    .Where(e => e != null && e.SeasonNumber > 0 && e.EpisodeNumber > 0)
                    .GroupBy(e => (e.SeasonNumber, e.EpisodeNumber))
                    .Where(group => group.Count() == 1)
                    .ToDictionary(group => group.Key, group => group.Single());

                var imdbNumbers = (imdbEpisodes ?? new List<Episode>())
                    .Where(episode => episode != null)
                    .GroupBy(episode => (episode.SeasonNumber, episode.EpisodeNumber))
                    .Where(group => group.Count() == 1)
                    .Select(group => group.Key)
                    .ToHashSet();

                foreach (var row in preview.Episodes)
                {
                    // A matched season/episode slot and title is not enough
                    // when the current row lacks a canonical IMDb episode ID.
                    // Never give a TVDb episode date to a TVDb-numbered or
                    // unknown episode masquerading as an IMDb-owned row.
                    if (string.IsNullOrWhiteSpace(row.ImdbEpisodeId) ||
                        !row.ImdbEpisodeId.StartsWith("tt", StringComparison.OrdinalIgnoreCase) ||
                        Parser.Parser.NormalizeImdbId(row.ImdbEpisodeId) != row.ImdbEpisodeId)
                    {
                        row.Reason = "No verified IMDb episode identity is stored for this row.";
                        continue;
                    }

                    if (!imdbNumbers.Contains((row.SeasonNumber, row.EpisodeNumber)) ||
                        !uniqueRemote.TryGetValue((row.SeasonNumber, row.EpisodeNumber), out var remote))
                    {
                        row.Reason = "Episode numbering is missing or ambiguous between providers.";
                        continue;
                    }

                    if (remote.TvdbId <= 0 || !TryVerifiedDate(remote, out var airDate))
                    {
                        row.Reason = "TVDb episode identity or a complete consistent air date is unavailable.";
                        continue;
                    }

                    row.TvdbTitle = remote.Title;
                    row.TvdbEpisodeId = remote.TvdbId;
                    row.AirDate = airDate;
                    row.AirDateUtc = remote.AirDateUtc;
                    var sameTitle = MatchesEpisodeTitle(row.ImdbTitle, row.TvdbTitle);
                    row.Status = sameTitle ? "verified" : "review";
                    row.Reason = sameTitle
                        ? "Exact IMDb Series identity and matching episode title and number."
                        : "Episode titles are different or generic. Confirm episode order before borrowing this date.";
                    row.VerificationToken = TvdbAirDateFallbackToken.ForRow(
                        imdbId, tvdbId, row);
                }

                // Only ambiguous episodes need a dropdown. Offer the
                // independently identified, uniquely numbered, date-valid
                // TVDb episodes in the SAME season, with the S/E proposal
                // first. The server will re-fetch every offered choice and
                // verify its own fresh proof when the operator selects it.
                // Never allow a manual selection to reuse a date already
                // automatically verified for another IMDb episode.
                var verifiedTvdbIds = preview.Episodes
                    .Where(row => row.Status == "verified")
                    .Select(row => row.TvdbEpisodeId)
                    .ToHashSet();
                foreach (var row in preview.Episodes.Where(row => row.Status != "verified" &&
                    !string.IsNullOrWhiteSpace(row.ImdbEpisodeId) &&
                    Parser.Parser.NormalizeImdbId(row.ImdbEpisodeId) == row.ImdbEpisodeId &&
                    imdbNumbers.Contains((row.SeasonNumber, row.EpisodeNumber))))
                {
                    var alternatives = uniqueRemote.Values
                        .GroupBy(episode => episode.TvdbId)
                        .Where(group => group.Key > 0 && group.Count() == 1)
                        .Select(group => group.Single())
                        .Where(episode => episode.SeasonNumber == row.SeasonNumber &&
                            episode.TvdbId > 0 &&
                            !verifiedTvdbIds.Contains(episode.TvdbId) &&
                            !string.IsNullOrWhiteSpace(episode.Title) &&
                            TryVerifiedDate(episode, out _))
                        .OrderByDescending(episode => episode.EpisodeNumber == row.EpisodeNumber)
                        .ThenBy(episode => episode.EpisodeNumber)
                        .Take(100);
                    foreach (var remote in alternatives)
                    {
                        var candidate = new TvdbAirDateFallbackRow
                        {
                            EpisodeId = row.EpisodeId,
                            SeasonNumber = row.SeasonNumber,
                            EpisodeNumber = row.EpisodeNumber,
                            ImdbEpisodeId = row.ImdbEpisodeId,
                            ImdbTitle = row.ImdbTitle,
                            TvdbTitle = remote.Title,
                            TvdbEpisodeId = remote.TvdbId,
                            AirDate = remote.AirDate,
                            AirDateUtc = remote.AirDateUtc
                        };
                        row.Candidates.Add(new TvdbAirDateFallbackCandidate
                        {
                            TvdbEpisodeId = remote.TvdbId,
                            SeasonNumber = remote.SeasonNumber,
                            EpisodeNumber = remote.EpisodeNumber,
                            Title = remote.Title,
                            AirDate = remote.AirDate,
                            AirDateUtc = remote.AirDateUtc,
                            VerificationToken = TvdbAirDateFallbackToken.ForRow(
                                imdbId, tvdbId, candidate)
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                // Optional provider failures cannot block IMDb metadata.
                preview.Blockers.Add("TVDb lookup is temporarily unavailable. Retry the review.");
                _logger.Warn(ex, "TVDb date fallback lookup failed for IMDb Series {0}", imdbSeries.ImdbId);
            }

            return preview;
        }

        private static bool NeedsDate(Episode episode)
        {
            return episode != null && !episode.AirDateUtc.HasValue &&
                   string.IsNullOrWhiteSpace(episode.AirDate);
        }

        private static bool MatchesSeries(Series owner, Series candidate, string imdbId)
        {
            return candidate != null &&
                   candidate.TvdbId > 0 &&
                   Parser.Parser.NormalizeImdbId(candidate.ImdbId) == imdbId &&
                   (owner.TvdbId <= 0 || owner.TvdbId == candidate.TvdbId) &&
                   (owner.TmdbId <= 0 || candidate.TmdbId <= 0 || owner.TmdbId == candidate.TmdbId);
        }

        private static bool MatchesEpisodeTitle(string imdbTitle, string tvdbTitle)
        {
            // A placeholder episode name or TBA cannot authenticate a
            // cross-provider S/E mapping. Skip rather than guess.
            if (string.IsNullOrWhiteSpace(imdbTitle) ||
                string.IsNullOrWhiteSpace(tvdbTitle) ||
                imdbTitle.Equals("TBA", StringComparison.OrdinalIgnoreCase) ||
                tvdbTitle.Equals("TBA", StringComparison.OrdinalIgnoreCase) ||
                imdbTitle.StartsWith("Episode #", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var left = Parser.Parser.CleanSeriesTitle(imdbTitle);
            var right = Parser.Parser.CleanSeriesTitle(tvdbTitle);
            return !string.IsNullOrWhiteSpace(left) &&
                   string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryVerifiedDate(Episode remote, out string airDate)
        {
            airDate = null;
            if (!remote.AirDateUtc.HasValue ||
                string.IsNullOrWhiteSpace(remote.AirDate) ||
                !DateTime.TryParseExact(
                    remote.AirDate,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var date) ||
                date.Year < 1900 ||
                date > DateTime.UtcNow.AddYears(25))
            {
                return false;
            }

            // TVDb sometimes supplies UTC times on the adjacent calendar
            // date; accept only a bounded, internally consistent pair.
            var offset = Math.Abs((remote.AirDateUtc.Value.Date - date.Date).TotalDays);
            if (offset > 1)
            {
                return false;
            }

            airDate = remote.AirDate;
            return true;
        }
    }
}
