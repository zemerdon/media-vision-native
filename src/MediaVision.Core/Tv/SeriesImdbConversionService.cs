using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.MetadataSource;
using MediaVision.Core.MetadataSource.Imdb;

namespace MediaVision.Core.Tv
{
    public class SeriesImdbConversionPreview
    {
        public int SeriesId { get; set; }
        public string Title { get; set; }
        public string CurrentSource { get; set; }
        public string ImdbId { get; set; }
        public string ImdbTitle { get; set; }
        public int ExistingEpisodes { get; set; }
        public int MatchedEpisodes { get; set; }
        public int EpisodesWithFiles { get; set; }
        public List<string> Blockers { get; set; } = new List<string>();
        public bool CanConvert => Blockers.Count == 0;
    }

    public interface ISeriesImdbConversionService
    {
        SeriesImdbConversionPreview Preview(int seriesId, string proposedImdbId);
        Series Convert(int seriesId, string expectedImdbId);
    }

    // Explicit identity switch only. Never delete/recreate a Series or its episodes.
    // Source changes are permitted only when the existing episode numbering can
    // be covered without losing monitoring, IDs, media-file links or specials.
    public class SeriesImdbConversionService : ISeriesImdbConversionService
    {
        private readonly ISeriesRepository _seriesRepository;
        private readonly IEpisodeService _episodeService;
        private readonly ISeriesImdbMetadataLookup _imdbLookup;

        public SeriesImdbConversionService(ISeriesRepository seriesRepository,
                                           IEpisodeService episodeService,
                                           ISeriesImdbMetadataLookup imdbLookup)
        {
            _seriesRepository = seriesRepository;
            _episodeService = episodeService;
            _imdbLookup = imdbLookup;
        }

        public SeriesImdbConversionPreview Preview(int seriesId, string proposedImdbId)
        {
            var series = _seriesRepository.Get(seriesId);
            var preview = new SeriesImdbConversionPreview
            {
                SeriesId = series.Id,
                Title = series.Title,
                CurrentSource = series.MetadataSource.ToString()
            };

            if (series.MetadataSource != SeriesMetadataSource.Tvdb)
            {
                preview.Blockers.Add("Only TVDB-owned Series can use this conversion.");
                return preview;
            }

            var storedId = Parser.Parser.NormalizeImdbId(series.ImdbId?.Trim().ToLowerInvariant());
            var proposedId = Parser.Parser.NormalizeImdbId(proposedImdbId?.Trim().ToLowerInvariant());
            preview.ImdbId = proposedId ?? storedId;

            // An already mapped IMDb ID is the proof of identity. Never infer
            // identity from just a similar title or a user-entered random ID.
            if (storedId == null)
            {
                preview.Blockers.Add("This Series has no validated existing IMDb mapping. Conversion requires an independently verified mapping.");
                return preview;
            }

            if (proposedImdbId != null && proposedId != storedId)
            {
                preview.Blockers.Add("The requested IMDb ID does not match the stored external identity.");
                return preview;
            }

            var duplicate = _seriesRepository.FindByImdbId(storedId);
            if (duplicate != null && duplicate.Id != seriesId)
            {
                preview.Blockers.Add("Another Series already owns this IMDb ID.");
                return preview;
            }

            try
            {
                var imdbTitle = _imdbLookup.GetSeries(storedId);
                if (imdbTitle == null || (imdbTitle.TitleType != "tvSeries" && imdbTitle.TitleType != "tvMiniSeries"))
                {
                    preview.Blockers.Add("IMDb does not recognize the stored ID as a Series.");
                    return preview;
                }

                preview.ImdbTitle = !string.IsNullOrWhiteSpace(imdbTitle.PrimaryTitle)
                    ? imdbTitle.PrimaryTitle
                    : imdbTitle.OriginalTitle;

                if (string.IsNullOrWhiteSpace(preview.ImdbTitle) ||
                    Parser.Parser.CleanSeriesTitle(preview.ImdbTitle) != Parser.Parser.CleanSeriesTitle(series.Title) ||
                    (series.Year > 0 && imdbTitle.StartYear > 0 && series.Year != imdbTitle.StartYear))
                {
                    preview.Blockers.Add("The IMDb title/year does not match the existing Series. Manual identity review required.");
                    return preview;
                }

                var current = _episodeService.GetEpisodeBySeries(seriesId);
                var incoming = _imdbLookup.GetEpisodes(storedId)?
                    .Where(e => e.SeasonNumber > 0 && e.EpisodeNumber > 0)
                    .ToList();

                preview.ExistingEpisodes = current.Count;
                preview.EpisodesWithFiles = current.Count(e => e.HasFile);

                if (incoming == null || incoming.Count == 0)
                {
                    preview.Blockers.Add("IMDb episode data is unavailable; no conversion was made.");
                    return preview;
                }

                var episodeKeys = incoming.Select(e => (e.SeasonNumber, e.EpisodeNumber)).ToList();
                if (episodeKeys.Distinct().Count() != episodeKeys.Count)
                {
                    preview.Blockers.Add("IMDb returned duplicate season/episode numbering.");
                    return preview;
                }

                var incomingKeys = episodeKeys.ToHashSet();
                preview.MatchedEpisodes = current.Count(e => incomingKeys.Contains((e.SeasonNumber, e.EpisodeNumber)));
                if (preview.MatchedEpisodes != current.Count)
                {
                    preview.Blockers.Add("Episode numbering is incomplete or differs; existing episodes and file links must be reconciled safely before conversion.");
                }
            }
            catch (Exception)
            {
                // Provider errors never authorize a metadata-source change.
                preview.Blockers.Add("IMDb validation is unavailable; no conversion was made.");
            }

            return preview;
        }

        public Series Convert(int seriesId, string expectedImdbId)
        {
            var preview = Preview(seriesId, expectedImdbId);
            if (!preview.CanConvert)
            {
                throw new InvalidOperationException(string.Join(" ", preview.Blockers));
            }

            var series = _seriesRepository.Get(seriesId);
            if (series.MetadataSource != SeriesMetadataSource.Tvdb ||
                Parser.Parser.NormalizeImdbId(series.ImdbId?.Trim().ToLowerInvariant()) != preview.ImdbId)
            {
                throw new InvalidOperationException("Series metadata changed during conversion. Retry the preview.");
            }

            // Only identity ownership changes. Local Series ID, TVDB mapping,
            // episode rows, monitoring, quality, paths and files are untouched.
            series.ImdbId = preview.ImdbId;
            series.MetadataSource = SeriesMetadataSource.Imdb;
            return _seriesRepository.Update(series);
        }
    }
}
