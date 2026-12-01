using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Tv;

namespace MediaVision.Core.MetadataSource.Imdb
{
    public class ImdbMetadataProvider : ISeriesMetadataProvider
    {
        private readonly ISeriesImdbMetadataLookup _lookup;
        private readonly IImdbSeriesPresentationEnricher _presentationEnricher;
        private readonly IImdbEpisodeAirDateEnricher _airDateEnricher;

        public ImdbMetadataProvider(ISeriesImdbMetadataLookup lookup,
                                    IImdbSeriesPresentationEnricher presentationEnricher,
                                    IImdbEpisodeAirDateEnricher airDateEnricher)
        {
            _lookup = lookup;
            _presentationEnricher = presentationEnricher;
            _airDateEnricher = airDateEnricher;
        }

        public SeriesMetadataSource Source => SeriesMetadataSource.Imdb;

        public Tuple<Series, List<Episode>> GetSeriesInfo(Series series)
        {
            var imdbId = series.ImdbId;
            var title = _lookup.GetSeries(imdbId);

            if (title == null)
            {
                throw new ImdbSeriesNotFoundException(imdbId);
            }

            var episodeEntries = _lookup.GetEpisodes(imdbId)
                                        .Where(e => e.SeasonNumber > 0 && e.EpisodeNumber > 0)
                                        .ToList();

            var mappedSeries = MapSeries(series, title, episodeEntries);
            _presentationEnricher.Enrich(mappedSeries);
            var episodes = episodeEntries.Select(MapEpisode).ToList();
            _airDateEnricher.FillMissingAirDates(mappedSeries, episodes);
            _airDateEnricher.AppendVerifiedUpcomingEpisodes(mappedSeries, episodes);

            // The TVDb supplement may announce the first episode of a new
            // season before IMDb adds it. Let the normal Series-only season
            // monitor policy handle that season.
            mappedSeries.Seasons = episodes
                .Where(episode => episode.SeasonNumber > 0)
                .Select(episode => episode.SeasonNumber)
                .Distinct()
                .OrderBy(number => number)
                .Select(number => new Season { SeasonNumber = number })
                .ToList();

            return new Tuple<Series, List<Episode>>(mappedSeries, episodes);
        }

        private static Series MapSeries(Series existing, ImdbTitleEntry title, List<ImdbEpisodeEntry> episodes)
        {
            var imdbId = ImdbTsvReader.FormatTconst(title.Tconst);
            var displayTitle = !string.IsNullOrWhiteSpace(title.PrimaryTitle) ? title.PrimaryTitle : title.OriginalTitle;
            var year = title.StartYear > 0 ? title.StartYear : existing.Year;
            var status = MapStatus(title, existing.Status);
            var genres = title.Genres != null && title.Genres.Count > 0 ? title.Genres : existing.Genres;

            return new Series
            {
                TvdbId = existing.TvdbId,
                TvRageId = existing.TvRageId,
                TvMazeId = existing.TvMazeId,
                TmdbId = existing.TmdbId,
                ImdbId = imdbId,
                MetadataSource = SeriesMetadataSource.Imdb,
                MalIds = existing.MalIds,
                AniListIds = existing.AniListIds,
                Title = displayTitle,
                CleanTitle = Parser.Parser.CleanSeriesTitle(displayTitle),
                SortTitle = SeriesTitleNormalizer.Normalize(displayTitle, existing.TvdbId),
                Status = status,
                Overview = existing.Overview,
                AirTime = existing.AirTime,
                Monitored = existing.Monitored,
                MonitorNewItems = existing.MonitorNewItems,
                QualityProfileId = existing.QualityProfileId,
                SeasonFolder = existing.SeasonFolder,
                Runtime = title.RuntimeMinutes > 0 ? title.RuntimeMinutes : existing.Runtime,
                Images = existing.Images,
                SeriesType = existing.SeriesType,
                Network = existing.Network,
                UseSceneNumbering = existing.UseSceneNumbering,
                TitleSlug = !string.IsNullOrWhiteSpace(existing.TitleSlug) ? existing.TitleSlug : imdbId,
                Path = existing.Path,
                Year = year,
                Ratings = existing.Ratings ?? new Ratings(),
                Genres = genres ?? new List<string>(),
                Actors = existing.Actors,
                Certification = existing.Certification,
                RootFolderPath = existing.RootFolderPath,
                Added = existing.Added,
                FirstAired = existing.FirstAired,
                LastAired = existing.LastAired,
                OriginalLanguage = existing.OriginalLanguage,
                OriginalCountry = existing.OriginalCountry,
                Seasons = episodes.Select(e => e.SeasonNumber)
                                  .Distinct()
                                  .OrderBy(number => number)
                                  .Select(number => new Season { SeasonNumber = number })
                                  .ToList(),
                Tags = existing.Tags,
                AddOptions = existing.AddOptions
            };
        }

        private static Episode MapEpisode(ImdbEpisodeEntry entry)
        {
            var imdbId = ImdbTsvReader.FormatTconst(entry.Tconst);

            return new Episode
            {
                TvdbId = 0,
                ForeignId = imdbId,
                SeasonNumber = entry.SeasonNumber,
                EpisodeNumber = entry.EpisodeNumber,
                Title = entry.PrimaryTitle ?? entry.OriginalTitle,
                Runtime = entry.RuntimeMinutes,
                Ratings = new Ratings()
            };
        }

        private static SeriesStatusType MapStatus(ImdbTitleEntry title, SeriesStatusType existingStatus)
        {
            if (title.EndYear > 0)
            {
                return SeriesStatusType.Ended;
            }

            if (title.StartYear > DateTime.UtcNow.Year)
            {
                return SeriesStatusType.Upcoming;
            }

            return existingStatus == SeriesStatusType.Deleted ? SeriesStatusType.Continuing : existingStatus;
        }
    }
}
