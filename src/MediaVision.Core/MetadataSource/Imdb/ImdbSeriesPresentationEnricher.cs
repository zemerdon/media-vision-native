using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MediaCover;
using MediaVision.Core.Tv;
using NLog;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public class ImdbSeriesPresentationEnricher : IImdbSeriesPresentationEnricher
    {
        private readonly ITvdbSeriesSearch _compatibilitySearch;
        private readonly ISeriesMetadataPreferencesService _preferences;
        private readonly Logger _logger;

        public ImdbSeriesPresentationEnricher(ITvdbSeriesSearch compatibilitySearch,
                                               ISeriesMetadataPreferencesService preferences,
                                               Logger logger)
        {
            _compatibilitySearch = compatibilitySearch;
            _preferences = preferences;
            _logger = logger;
        }

        public void Enrich(Series series)
        {
            if (series == null ||
                series.MetadataSource != SeriesMetadataSource.Imdb ||
                string.IsNullOrWhiteSpace(series.ImdbId))
            {
                return;
            }

            // Optional presentation enrichment must honor the Series-only
            // provider disable control, even when IMDb owns the record.
            var settings = _preferences.Get() ?? new SeriesMetadataPreferences();
            var artworkEnabled = settings.ImdbArtworkSource is "tvdb" or "mvartwork";
            if (!settings.TvdbEnabled && !artworkEnabled)
            {
                return;
            }

            // Artwork is independent of Series metadata ownership and
            // provider fallback. Existing fanart does not hide a missing poster.
            var needsPoster = artworkEnabled &&
                              (series.Images == null ||
                               !series.Images.Any(image =>
                                   image.CoverType == MediaCoverTypes.Poster &&
                                   !string.IsNullOrWhiteSpace(image.RemoteUrl ?? image.Url)));
            var needsOverview = settings.TvdbEnabled && string.IsNullOrWhiteSpace(series.Overview);
            var needsNetwork = settings.TvdbEnabled && string.IsNullOrWhiteSpace(series.Network);

            if (!needsPoster && !needsOverview && !needsNetwork)
            {
                return;
            }

            try
            {
                var results = _compatibilitySearch.SearchForNewSeriesByImdbId(series.ImdbId);
                var enrichment = VerifiedUniqueSeries(results, series, false);

                // TVDB's indexed IMDb-ID search can be incomplete, especially
                // for older punctuation-heavy titles. A title query is a
                // presentation-only fallback, never an identity guess:
                // reject candidates without the exact IMDb ID, identical
                // normalized title or a unique TVDB Series identity.
                if (needsPoster && !HasPoster(enrichment))
                {
                    var fallback = VerifiedUniqueSeries(
                        _compatibilitySearch.SearchForNewSeries(series.Title),
                        series,
                        true);
                    if (fallback != null)
                    {
                        enrichment = fallback;
                    }
                }

                if (enrichment == null)
                {
                    return;
                }

                if (needsPoster && enrichment.Images?.Count > 0)
                {
                    var existing = series.Images?.ToList() ?? new List<MediaCover.MediaCover>();
                    var types = existing
                        .Where(image => !string.IsNullOrWhiteSpace(image.RemoteUrl ?? image.Url))
                        .Select(image => image.CoverType)
                        .ToHashSet();
                    foreach (var image in enrichment.Images)
                    {
                        if (image.CoverType != MediaCoverTypes.Unknown &&
                            !types.Contains(image.CoverType) &&
                            !string.IsNullOrWhiteSpace(image.RemoteUrl ?? image.Url))
                        {
                            existing.Add(new MediaCover.MediaCover
                            {
                                CoverType = image.CoverType,
                                RemoteUrl = image.RemoteUrl ?? image.Url
                            });
                            types.Add(image.CoverType);
                        }
                    }

                    series.Images = existing;
                }

                if (needsOverview && !string.IsNullOrWhiteSpace(enrichment.Overview))
                {
                    series.Overview = enrichment.Overview;
                }

                if (needsNetwork && !string.IsNullOrWhiteSpace(enrichment.Network))
                {
                    series.Network = enrichment.Network;
                }
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Unable to enrich IMDb series {0} with optional presentation metadata", series.ImdbId);
            }
        }

        private static bool HasPoster(Series value)
        {
            return value?.Images?.Any(image =>
                image.CoverType == MediaCoverTypes.Poster &&
                !string.IsNullOrWhiteSpace(image.RemoteUrl ?? image.Url)) == true;
        }

        private static Series VerifiedUniqueSeries(
            IEnumerable<Series> results, Series owner, bool requireTitleMatch)
        {
            if (results == null || owner == null)
            {
                return null;
            }

            var titleKey = Parser.Parser.CleanSeriesTitle(owner.Title);
            var imdbId = Parser.Parser.NormalizeImdbId(owner.ImdbId);
            if (imdbId == null || (requireTitleMatch && string.IsNullOrWhiteSpace(titleKey)))
            {
                return null;
            }

            var matching = results
                .Where(candidate => candidate != null &&
                    candidate.TvdbId > 0 &&
                    (owner.TvdbId <= 0 || candidate.TvdbId == owner.TvdbId) &&
                    Parser.Parser.NormalizeImdbId(candidate.ImdbId) == imdbId &&
                    (!requireTitleMatch ||
                     Parser.Parser.CleanSeriesTitle(candidate.Title) == titleKey))
                .GroupBy(candidate => candidate.TvdbId)
                .ToList();

            return matching.Count == 1 ? matching[0].FirstOrDefault() : null;
        }
    }
}
