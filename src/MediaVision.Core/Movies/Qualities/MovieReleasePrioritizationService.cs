using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Indexers;
using MediaVision.Core.Movies.Indexers;
using MediaVision.Core.Movies.Profiles.Delay;
using MediaVision.Core.Parser.Model;
using MediaVision.Core.Profiles.Qualities;
using MediaVision.Core.Qualities;

namespace MediaVision.Core.Movies.Qualities
{
    public interface IMovieReleasePrioritizationService
    {
        List<RemoteMovie> Prioritize(IEnumerable<RemoteMovie> releases);
    }

    public class MovieReleasePrioritizationService : IMovieReleasePrioritizationService
    {
        private readonly IMovieQualityProfileService _qualityProfileService;
        private readonly IMovieDelayProfileService _delayProfileService;
        private readonly IMovieIndexerConfigService _indexerConfigService;
        private readonly IMovieQualityConfigService _qualityConfigService;

        public MovieReleasePrioritizationService(
            IMovieQualityProfileService qualityProfileService,
            IMovieDelayProfileService delayProfileService,
            IMovieIndexerConfigService indexerConfigService,
            IMovieQualityConfigService qualityConfigService)
        {
            _qualityProfileService = qualityProfileService;
            _delayProfileService = delayProfileService;
            _indexerConfigService = indexerConfigService;
            _qualityConfigService = qualityConfigService;
        }

        public List<RemoteMovie> Prioritize(IEnumerable<RemoteMovie> releases)
        {
            var candidates = releases
                .Where(release =>
                    release?.Movie != null &&
                    release.Release != null &&
                    release.ParsedMovieInfo?.Quality != null)
                .ToList();

            return candidates
                .GroupBy(release => release.Movie.Id)
                .SelectMany(group =>
                {
                    var movie = group.First().Movie;
                    var profile = _qualityProfileService.GetForMovie(movie);
                    var delayProfile =
                        _delayProfileService.BestForTags(
                            movie.Tags ?? new HashSet<int>()) ??
                        MovieDelayProfile.Default;

                    return group.OrderByDescending(
                        release => release,
                        new MovieReleaseComparer(
                            profile,
                            delayProfile.PreferredProtocol,
                            _indexerConfigService.GetConfig().PreferIndexerFlags,
                            _qualityConfigService.GetConfig().DownloadPropersAndRepacks != ProperDownloadTypes.DoNotPrefer));
                })
                .ToList();
        }

        private sealed class MovieReleaseComparer : IComparer<RemoteMovie>
        {
            private readonly QualityProfile _profile;
            private readonly QualityModelComparer _qualityComparer;
            private readonly DownloadProtocol _preferredProtocol;
            private readonly bool _preferIndexerFlags;
            private readonly bool _preferRevisions;

            public MovieReleaseComparer(
                QualityProfile profile,
                DownloadProtocol preferredProtocol,
                bool preferIndexerFlags,
                bool preferRevisions)
            {
                _profile = profile;
                _qualityComparer = new QualityModelComparer(profile);
                _preferredProtocol = preferredProtocol;
                _preferIndexerFlags = preferIndexerFlags;
                _preferRevisions = preferRevisions;
            }

            public int Compare(RemoteMovie left, RemoteMovie right)
            {
                return CompareAll(
                    CompareQuality(left, right),
                    left.CustomFormatScore.CompareTo(right.CustomFormatScore),
                    CompareProtocol(left, right),
                    CompareIndexerPriority(left, right),
                    CompareIndexerFlags(left, right),
                    ComparePeersIfTorrent(left, right),
                    CompareAgeIfUsenet(left, right),
                    CompareSize(left, right));
            }

            private int CompareQuality(RemoteMovie left, RemoteMovie right)
            {
                return _preferRevisions
                    ? _qualityComparer.Compare(left.ParsedMovieInfo.Quality, right.ParsedMovieInfo.Quality)
                    : _qualityComparer.Compare(left.ParsedMovieInfo.Quality.Quality, right.ParsedMovieInfo.Quality.Quality);
            }

            private int CompareProtocol(
                RemoteMovie left,
                RemoteMovie right)
            {
                var leftPreferred =
                    left.Release.DownloadProtocol ==
                    _preferredProtocol;
                var rightPreferred =
                    right.Release.DownloadProtocol ==
                    _preferredProtocol;

                return leftPreferred.CompareTo(rightPreferred);
            }

            private static int CompareIndexerPriority(RemoteMovie left, RemoteMovie right)
            {
                return right.Release.IndexerPriority.CompareTo(left.Release.IndexerPriority);
            }

            private int CompareIndexerFlags(RemoteMovie left, RemoteMovie right)
            {
                if (!_preferIndexerFlags)
                {
                    return 0;
                }

                return ScoreIndexerFlags(left.Release.IndexerFlags)
                    .CompareTo(ScoreIndexerFlags(right.Release.IndexerFlags));
            }

            private static int ScoreIndexerFlags(IndexerFlags flags)
            {
                var score = 0;

                if ((flags & IndexerFlags.Freeleech) == IndexerFlags.Freeleech)
                {
                    score += 2;
                }

                if ((flags & IndexerFlags.DoubleUpload) == IndexerFlags.DoubleUpload)
                {
                    score += 2;
                }

                if ((flags & IndexerFlags.Internal) == IndexerFlags.Internal)
                {
                    score += 2;
                }

                if ((flags & IndexerFlags.Halfleech) == IndexerFlags.Halfleech)
                {
                    score += 1;
                }

                return score;
            }

            private static int ComparePeersIfTorrent(RemoteMovie left, RemoteMovie right)
            {
                if (left.Release.DownloadProtocol != DownloadProtocol.Torrent ||
                    right.Release.DownloadProtocol != DownloadProtocol.Torrent)
                {
                    return 0;
                }

                return CompareAll(
                    ScoreCount(TorrentInfo.GetSeeders(left.Release))
                        .CompareTo(ScoreCount(TorrentInfo.GetSeeders(right.Release))),
                    ScoreCount(TorrentInfo.GetPeers(left.Release))
                        .CompareTo(ScoreCount(TorrentInfo.GetPeers(right.Release))));
            }

            private static int CompareAgeIfUsenet(RemoteMovie left, RemoteMovie right)
            {
                if (left.Release.DownloadProtocol != DownloadProtocol.Usenet ||
                    right.Release.DownloadProtocol != DownloadProtocol.Usenet)
                {
                    return 0;
                }

                return ScoreAge(left.Release).CompareTo(ScoreAge(right.Release));
            }

            private int CompareSize(RemoteMovie left, RemoteMovie right)
            {
                return ScoreSize(left).CompareTo(ScoreSize(right));
            }

            private long ScoreSize(RemoteMovie remoteMovie)
            {
                var qualityIndex = _profile.GetIndex(remoteMovie.ParsedMovieInfo.Quality.Quality, true);
                var qualityOrGroup = _profile.Items[qualityIndex.Index];
                var item = qualityOrGroup.Quality == null ? qualityOrGroup.Items[qualityIndex.GroupIndex] : qualityOrGroup;
                var preferredSize = item.PreferredSize;
                var runtime = remoteMovie.Movie.Runtime;

                if (preferredSize.HasValue && runtime > 0)
                {
                    var preferredReleaseSize = runtime * preferredSize.Value.Megabytes();
                    return Math.Abs((remoteMovie.Release.Size - preferredReleaseSize).Round(200.Megabytes())) * -1;
                }

                return remoteMovie.Release.Size.Round(200.Megabytes());
            }

            private static double ScoreCount(int? count)
            {
                return count.HasValue && count.Value > 0
                    ? Math.Round(Math.Log10(count.Value))
                    : 0;
            }

            private static double ScoreAge(ReleaseInfo release)
            {
                if (release.AgeHours < 1)
                {
                    return 1000;
                }

                if (release.AgeHours <= 24)
                {
                    return 100;
                }

                if (release.Age <= 7)
                {
                    return 10;
                }

                return Math.Round(Math.Log10(Math.Max(1, release.Age))) * -1;
            }

            private static int CompareAll(params int[] comparisons)
            {
                return comparisons.FirstOrDefault(result => result != 0);
            }
        }
    }
}
