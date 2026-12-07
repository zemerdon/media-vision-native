using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MediaVision.Common.Http;
using MediaVision.Core.Exceptions;
using MediaVision.Core.MetadataSource.Imdb;
using MediaVision.Core.MetadataSource.SkyHook;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource
{
    public class SeriesSearchService : ISearchForNewSeries
    {
        private static readonly string[] SeriesTitleTypes = { "tvSeries", "tvMiniSeries" };

        private readonly ITvdbSeriesSearch _tvdbSearch;
        private readonly ISeriesImdbMetadataLookup _imdbLookup;
        private readonly IImdbSeriesPresentationEnricher _presentationEnricher;
        private readonly ISeriesMetadataPreferencesService _preferencesService;
        private readonly ITvMazeSeriesImdbCrosswalkLookup _tvMazeVerification;

        public SeriesSearchService(ITvdbSeriesSearch tvdbSearch,
                                   ISeriesImdbMetadataLookup imdbLookup,
                                   IImdbSeriesPresentationEnricher presentationEnricher,
                                   ISeriesMetadataPreferencesService preferencesService,
                                   ITvMazeSeriesImdbCrosswalkLookup tvMazeVerification)
        {
            _tvdbSearch = tvdbSearch;
            _imdbLookup = imdbLookup;
            _presentationEnricher = presentationEnricher;
            _preferencesService = preferencesService;
            _tvMazeVerification = tvMazeVerification;
        }

        public List<Series> SearchForNewSeries(string title) =>
            SearchForNewSeriesInternal(title, false);

        public List<Series> SearchForNewSeriesImport(string title) =>
            SearchForNewSeriesImport(title, Array.Empty<int>());

        public List<Series> SearchForNewSeriesImport(
            string title, IReadOnlyCollection<int> observedSeasons)
        {
            var results = SearchForNewSeriesInternal(title, false, true);

            // A single distinctive season directory (for example Season 05)
            // can distinguish an older short-run production from a remake.
            // Season 01 alone is rarely discriminating. Do not fetch episode
            // lists unless the observed set is useful, and then only for a
            // bounded set of IMDb-owned title identities below. A lone
            // candidate must also be checked: one known four-season result
            // cannot automatically describe a folder containing Season 08.
            var observed = observedSeasons?
                .Where(number => number > 0 && number <= 99)
                .Distinct()
                .Take(99)
                .ToArray() ?? Array.Empty<int>();
            if (observed.Length == 0 ||
                (observed.Length == 1 && observed[0] == 1))
            {
                return results;
            }

            // IMDb search results can include unrelated repeated titles.
            // Enrich only candidates matching the actual folder search term,
            // including provider labels like "Series (2020)". Six- or
            // eight-entry remake sets should not be silently ignored, but
            // never make unbounded episode metadata requests.
            const int maxAmbiguousCandidates = 8;
            var requestedTitle = SeasonLookupTitleKey(title);
            if (string.IsNullOrEmpty(requestedTitle))
            {
                return results;
            }

            var ambiguous = results
                .Where(series => series.MetadataSource == SeriesMetadataSource.Imdb &&
                                 !string.IsNullOrWhiteSpace(series.ImdbId) &&
                                 SeasonLookupTitleKey(series.Title) == requestedTitle)
                .Take(maxAmbiguousCandidates + 1)
                .ToList();
            if (ambiguous.Count == 0 || ambiguous.Count > maxAmbiguousCandidates)
            {
                return results;
            }

            foreach (var candidate in ambiguous)
            {
                try
                {
                    candidate.Seasons = (_imdbLookup.GetEpisodes(candidate.ImdbId) ??
                                         new List<ImdbEpisodeEntry>())
                        .Where(episode => episode.SeasonNumber > 0)
                        .Select(episode => episode.SeasonNumber)
                        .Distinct()
                        .OrderBy(number => number)
                        .Select(number => new Season { SeasonNumber = number })
                        .ToList();
                }
                catch (ImdbMetadataServiceException)
                {
                    // Unknown candidate season metadata is not a mismatch.
                    // Preserve normal title choices and manual review.
                }
            }

            return results;
        }

        public List<Series> SearchForNewSeriesIndependent(string title)
        {
            var preferences = GetPreferences();
            if (string.IsNullOrWhiteSpace(title))
            {
                return new List<Series>();
            }

            // Verify against a DISTINCT enabled Series metadata provider.
            // The default Series primary source is TVDb. Performing a second
            // TVDb title search is not independent evidence, and previously
            // withheld clear exact-title/year results as unverified.
            //
            // An unavailable secondary provider must fail CLOSED, never
            // borrow the Movies manager's providers or silently fall back
            // to the same source whose identity is being verified.
            if (preferences.PrimarySource == SeriesMetadataSource.Tvdb)
            {
                // Import verification must not silently treat a partial
                // local fallback as an exhaustive provider search after a
                // remote IMDb failure. Use the fail-closed import lookup.
                return preferences.ImdbEnabled
                    ? SearchImdbByTitle(title, false, true)
                    : new List<Series>();
            }

            if (preferences.PrimarySource == SeriesMetadataSource.Imdb)
            {
                return preferences.TvdbEnabled
                    ? _tvdbSearch.SearchForNewSeries(title.Trim())
                    : new List<Series>();
            }

            return new List<Series>();
        }

        public List<Series> VerifyImportDirectoryIdentity(
            string parent,
            IReadOnlyCollection<string> labels,
            IReadOnlyCollection<int> seasons,
            int datedSeasonCount)
        {
            return SeriesImportDirectoryIdentity.Verify(parent, labels, seasons, datedSeasonCount, GetPreferences(), _imdbLookup, _tvdbSearch, _tvMazeVerification);
        }

        public SeriesImportMatchDecision DecideImportMatch(SeriesImportMatchRequest request)
        {
            try
            {
                return SeriesImportDecisionEngine.Decide(request, GetPreferences(), _imdbLookup, _tvdbSearch, _tvMazeVerification);
            }
            catch (Exception ex) when (ex is ImdbMetadataServiceException || ex is SkyHookException ||
                                       ex is SeriesNotFoundException || ex is HttpException ||
                                       ex is System.Net.Http.HttpRequestException || ex is System.Net.WebException ||
                                       ex is TimeoutException)
            {
                return new SeriesImportMatchDecision { Status = "failed", Reason = "provider_unavailable" };
            }
        }

        private static string SeasonLookupTitleKey(string value)
        {
            // Keep grouping aligned with the import candidate title matcher:
            // only remove an explicit trailing premiere-year disambiguator.
            var withoutLabel = Regex.Replace(
                value ?? string.Empty,
                @"\s+[\(\[]((?:18|19|20)\d{2})[\)\]]\s*$",
                string.Empty,
                RegexOptions.CultureInvariant);
            return Parser.Parser.CleanSeriesTitle(withoutLabel.Replace("&", " and "));
        }

        private List<Series> SearchForNewSeriesInternal(
            string title, bool includePresentation, bool includeImportDetails = false)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return new List<Series>();
            }

            var preferences = GetPreferences();

            // Import-only, source-specific corroboration for SkyHook's
            // unpageable 20-result title search. This is NOT an IMDb
            // metadata lookup: it resolves the saved IMDb cross-ID
            // within the enabled Series TVDb provider itself, regardless of
            // which Series provider owns the primary candidate. No fallback or
            // cross-manager settings are permitted. Never persist this
            // verification result as a new owner identity by itself.
            const string tvdbImdbPrefix = "tvdb-imdb:";
            if (includeImportDetails &&
                title.StartsWith(tvdbImdbPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var suffix = title.Substring(tvdbImdbPrefix.Length).Trim();
                var crossId = Parser.Parser.NormalizeImdbId(suffix);
                return preferences.TvdbEnabled &&
                       preferences.ImdbEnabled &&
                       !string.IsNullOrWhiteSpace(crossId) &&
                       string.Equals(suffix, crossId, StringComparison.OrdinalIgnoreCase)
                    ? (_tvdbSearch.SearchForNewSeriesByImdbId(crossId) ?? new List<Series>())
                        .Where(candidate =>
                            candidate != null &&
                            candidate.MetadataSource == SeriesMetadataSource.Tvdb &&
                            candidate.TvdbId > 0 &&
                            string.Equals(candidate.ImdbId, crossId, StringComparison.OrdinalIgnoreCase) &&
                            _tvMazeVerification.HasMatchingTvdbIdentity(
                                candidate.TvdbId, candidate.Title, candidate.Year, crossId))
                        .ToList()
                    : new List<Series>();
            }

            var imdbId = NormalizeExplicitImdbTerm(title);
            if (imdbId != null)
            {
                return preferences.ImdbEnabled
                    ? SearchImdbById(imdbId, includePresentation)
                    : new List<Series>();
            }

            var order = preferences.GetLookupOrder();

            // Only *provider availability failures* authorize fallback.
            // Empty valid results and programmer/data errors do not.
            for (var i = 0; i < order.Count; i++)
            {
                var source = order[i];
                var hasFallback = i < order.Count - 1;

                try
                {
                    if (source == SeriesMetadataSource.Imdb)
                    {
                        return SearchImdbByTitle(title, includePresentation, includeImportDetails);
                    }

                    if (source == SeriesMetadataSource.Tvdb)
                    {
                        var tvdbResults = _tvdbSearch.SearchForNewSeries(title);
                        if (tvdbResults?.Count > 0 || !hasFallback)
                        {
                            return tvdbResults ?? new List<Series>();
                        }

                        // A *successful empty* TVDb catalogue lookup is a
                        // legitimate reason to offer IMDb-owned choices.
                        // This is a search option only; a title match never
                        // silently changes an existing Series' ownership.
                        // Transport failures still propagate for imports.
                    }
                }
                catch (ImdbMetadataServiceException) when (
                    source == SeriesMetadataSource.Imdb &&
                    hasFallback &&
                    !includeImportDetails)
                {
                    // An ordinary Series search may use the configured
                    // alternate provider. Import identity verification must
                    // never conceal an incomplete primary candidate search.
                }
                catch (SkyHookException) when (
                    source == SeriesMetadataSource.Tvdb &&
                    hasFallback &&
                    !includeImportDetails)
                {
                    // A failed primary lookup is not complete import evidence.
                }
            }

            return new List<Series>();
        }

        private List<Series> SearchImdbByTitle(
            string title, bool includePresentation, bool includeImportDetails)
        {
            var candidates = includeImportDetails
                ? _imdbLookup.SearchTitlesWithDetails(title.Trim(), null, SeriesTitleTypes, 20)
                : _imdbLookup.SearchTitles(title.Trim(), null, SeriesTitleTypes, 20);
            var results = new List<Series>();

            foreach (var candidate in candidates ?? new List<ImdbTitleEntry>())
            {
                if (candidate == null ||
                    candidate.Tconst <= 0 ||
                    (candidate.TitleType != "tvSeries" && candidate.TitleType != "tvMiniSeries") ||
                    (string.IsNullOrWhiteSpace(candidate.PrimaryTitle) && string.IsNullOrWhiteSpace(candidate.OriginalTitle)))
                {
                    continue;
                }

                var series = MapImdbSeries(ImdbTsvReader.FormatTconst(candidate.Tconst), candidate);
                if (includeImportDetails)
                {
                    // These are transient import-choice presentation values.
                    // The Series API lookup controller projects the cast to
                    // PreviewActors without adding it to the persisted resource.
                    if (candidate.Rating is >= 1 and <= 10)
                    {
                        series.Ratings = new Ratings { Value = (decimal)candidate.Rating.Value };
                    }

                    series.Actors = candidate.Actors?.Where(name => !string.IsNullOrWhiteSpace(name))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Take(3)
                        .Select(name => new Actor { Name = name })
                        .ToList() ?? new List<Actor>();
                }

                if (includePresentation)
                {
                    _presentationEnricher.Enrich(series);
                }

                results.Add(series);
            }

            return results;
        }

        private SeriesMetadataPreferences GetPreferences()
        {
            return _preferencesService.Get() ?? new SeriesMetadataPreferences();
        }

        public List<Series> SearchForNewSeriesByImdbId(string imdbId) =>
            SearchImdbById(imdbId, false);

        private List<Series> SearchImdbById(string imdbId, bool includePresentation)
        {
            if (!GetPreferences().ImdbEnabled)
            {
                return new List<Series>();
            }

            var normalized = Parser.Parser.NormalizeImdbId(imdbId?.Trim().ToLowerInvariant());
            if (normalized == null)
            {
                return new List<Series>();
            }

            var title = _imdbLookup.GetSeries(normalized);
            if (title == null)
            {
                return new List<Series>();
            }

            var series = MapImdbSeries(normalized, title);
            if (includePresentation)
            {
                _presentationEnricher.Enrich(series);
            }

            return new List<Series> { series };
        }

        public List<Series> SearchForNewSeriesByAniListId(int aniListId)
        {
            if (!GetPreferences().TvdbEnabled)
            {
                return new List<Series>();
            }

            return _tvdbSearch.SearchForNewSeriesByAniListId(aniListId);
        }

        public List<Series> SearchForNewSeriesByTmdbId(int tmdbId)
        {
            if (!GetPreferences().TvdbEnabled)
            {
                return new List<Series>();
            }

            return _tvdbSearch.SearchForNewSeriesByTmdbId(tmdbId);
        }

        public List<Series> SearchForNewSeriesByMyAnimeListId(int malId)
        {
            if (!GetPreferences().TvdbEnabled)
            {
                return new List<Series>();
            }

            return _tvdbSearch.SearchForNewSeriesByMyAnimeListId(malId);
        }

        private static string NormalizeExplicitImdbTerm(string term)
        {
            if (string.IsNullOrWhiteSpace(term))
            {
                return null;
            }

            var candidate = term.Trim();
            if (candidate.StartsWith("imdb:", StringComparison.OrdinalIgnoreCase))
            {
                candidate = candidate[5..].Trim();
            }

            if (!candidate.StartsWith("tt", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return Parser.Parser.NormalizeImdbId(candidate.ToLowerInvariant());
        }

        internal static Series MapImdbSeries(string imdbId, ImdbTitleEntry title)
        {
            var displayTitle = !string.IsNullOrWhiteSpace(title.PrimaryTitle) ? title.PrimaryTitle : title.OriginalTitle;
            var status = title.EndYear > 0
                ? SeriesStatusType.Ended
                : title.StartYear > DateTime.UtcNow.Year
                    ? SeriesStatusType.Upcoming
                    : SeriesStatusType.Continuing;

            return new Series
            {
                TvdbId = 0,
                ImdbId = imdbId,
                MetadataSource = SeriesMetadataSource.Imdb,
                Title = displayTitle,
                CleanTitle = Parser.Parser.CleanSeriesTitle(displayTitle),
                SortTitle = SeriesTitleNormalizer.Normalize(displayTitle, 0),
                TitleSlug = imdbId,
                Status = status,
                Year = title.StartYear,
                Runtime = title.RuntimeMinutes,
                Genres = title.Genres ?? new List<string>(),
                Ratings = new Ratings()
            };
        }
    }
}
