using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Indexers;
using MediaVision.Core.Movies.Qualities;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Qualities;
using MediaVision.Http.REST;

namespace MediaVision.Api.V3.Movies
{
    public class MovieReleaseResource : RestResource
    {
        public string Guid { get; set; }
        public string Title { get; set; }
        public long Size { get; set; }
        public int IndexerId { get; set; }
        public string Indexer { get; set; }
        public string ImdbId { get; set; }
        public DateTime PublishDate { get; set; }
        public string DownloadUrl { get; set; }
        public string InfoUrl { get; set; }
        public DownloadProtocol Protocol { get; set; }
        public string ParsedMovieTitle { get; set; }
        public int ParsedYear { get; set; }
        public QualityModel Quality { get; set; }
        public string ReleaseGroup { get; set; }
        public MovieMatchType MatchType { get; set; }
        public int MappedMovieId { get; set; }
        public int? DownloadClientId { get; set; }
        public bool DownloadAllowed { get; set; }
        public bool OverrideAllowed { get; set; }
        public string OverrideBlockReason { get; set; }
        public int CustomFormatScore { get; set; }
        public List<int> CustomFormatIds { get; set; } = new List<int>();
        public List<string> Rejections { get; set; } = new List<string>();

        public static MovieReleaseResource FromRemoteMovie(RemoteMovie remoteMovie)
        {
            var release = remoteMovie.Release;
            var parsed = remoteMovie.ParsedMovieInfo;

            var overrideBlockReason = MovieManualGrabOverridePolicy.GetUnsafeReason(remoteMovie);

            return new MovieReleaseResource
            {
                Guid = release.Guid,
                Title = release.Title,
                Size = release.Size,
                IndexerId = release.IndexerId,
                Indexer = release.Indexer,
                ImdbId = release.ImdbId,
                PublishDate = release.PublishDate,
                DownloadUrl = release.DownloadUrl,
                InfoUrl = release.InfoUrl,
                Protocol = release.DownloadProtocol,
                ParsedMovieTitle = parsed.MovieTitle,
                ParsedYear = parsed.Year,
                Quality = parsed.Quality,
                ReleaseGroup = parsed.ReleaseGroup,
                MatchType = remoteMovie.MatchType,
                MappedMovieId = remoteMovie.Movie.Id,
                DownloadAllowed = remoteMovie.DownloadAllowed,
                OverrideAllowed = overrideBlockReason == null,
                OverrideBlockReason = overrideBlockReason,
                CustomFormatScore = remoteMovie.CustomFormatScore,
                CustomFormatIds = remoteMovie.CustomFormats.Select(format => format.Id).ToList(),
                Rejections = remoteMovie.Rejections.Select(rejection => rejection.Message).ToList()
            };
        }
    }
}
