using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Download;
using MediaVision.Core.Indexers;
using MediaVision.Core.Movies.Download.Pending;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Movies.Blocklisting
{
    public interface IMovieBlocklistService
    {
        bool Blocklisted(int movieId, ReleaseInfo release);
        void BlockPendingRelease(MoviePendingRelease pending);
        List<MovieBlocklist> GetAll();
        List<MovieBlocklist> GetByMovieId(int movieId);
        void Delete(int id);
    }

    public class MovieBlocklistService : IMovieBlocklistService,
                                         MediaVision.Core.Messaging.Events.IHandle<MovieDownloadFailedEvent>
    {
        private readonly IMovieBlocklistRepository _repository;

        public MovieBlocklistService(IMovieBlocklistRepository repository)
        {
            _repository = repository;
        }

        public bool Blocklisted(int movieId, ReleaseInfo release)
        {
            if (release == null || release.Title.IsNullOrWhiteSpace())
            {
                return false;
            }

            if (release.DownloadProtocol == DownloadProtocol.Torrent)
            {
                if (release is not TorrentInfo torrentInfo)
                {
                    return false;
                }

                if (torrentInfo.InfoHash.IsNotNullOrWhiteSpace())
                {
                    return _repository
                        .BlocklistedByTorrentInfoHash(movieId, torrentInfo.InfoHash)
                        .Any(item => SameTorrent(item, torrentInfo));
                }

                return _repository
                    .BlocklistedByTitle(movieId, release.Title)
                    .Where(item => item.Protocol == DownloadProtocol.Torrent)
                    .Any(item => SameTorrent(item, torrentInfo));
            }

            return _repository
                .BlocklistedByTitle(movieId, release.Title)
                .Where(item => item.Protocol == DownloadProtocol.Usenet)
                .Any(item => SameNzb(item, release));
        }

        public void BlockPendingRelease(MoviePendingRelease pending)
        {
            if (pending == null || pending.MovieId <= 0 ||
                pending.Release == null || pending.Release.Title.IsNullOrWhiteSpace())
            {
                throw new ArgumentException("A valid Movie pending release is required", nameof(pending));
            }

            var release = pending.Release;

            _repository.Insert(new MovieBlocklist
            {
                MovieId = pending.MovieId,
                SourceTitle = release.Title,
                Date = DateTime.UtcNow,
                PublishedDate = release.PublishDate,
                Size = release.Size,
                Protocol = release.DownloadProtocol,
                Indexer = release.Indexer,
                Message = "Pending Movie release manually blocklisted",
                Source = release.Source,
                TorrentInfoHash = (release as TorrentInfo)?.InfoHash,
                ReleaseSource = ReleaseSourceType.Unknown
            });
        }

        public List<MovieBlocklist> GetAll()
        {
            return _repository.All()
                .OrderByDescending(item => item.Date)
                .ToList();
        }

        public List<MovieBlocklist> GetByMovieId(int movieId)
        {
            return _repository.BlocklistedByMovie(movieId);
        }

        public void Delete(int id)
        {
            _repository.Delete(id);
        }

        public void Handle(MovieDownloadFailedEvent message)
        {
            var release = message.Release ?? message.TrackedDownload?.RemoteMovie?.Release;
            var torrentHash = release is TorrentInfo torrent && torrent.InfoHash.IsNotNullOrWhiteSpace()
                ? torrent.InfoHash
                : message.Protocol == DownloadProtocol.Torrent
                    ? message.DownloadId
                    : null;

            var item = new MovieBlocklist
            {
                MovieId = message.MovieId,
                DownloadId = message.DownloadId,
                SourceTitle = release?.Title ?? message.SourceTitle,
                Quality = message.Quality,
                Date = DateTime.UtcNow,
                PublishedDate = release?.PublishDate,
                Size = release?.Size,
                Protocol = release?.DownloadProtocol ?? message.Protocol,
                Indexer = release?.Indexer ?? GetData(message.Data, "Indexer"),
                Message = message.Message,
                Source = message.Source,
                TorrentInfoHash = torrentHash,
                ReleaseSource = message.ReleaseSource
            };

            _repository.Insert(item);
        }

        private static bool SameNzb(MovieBlocklist item, ReleaseInfo release)
        {
            if (item.PublishedDate == release.PublishDate)
            {
                return true;
            }

            if (!HasSameIndexer(item, release.Indexer) &&
                HasSamePublishedDate(item, release.PublishDate) &&
                HasSameSize(item, release.Size))
            {
                return true;
            }

            return item.SourceTitle.Equals(release.Title, StringComparison.InvariantCultureIgnoreCase) &&
                   HasSameIndexer(item, release.Indexer);
        }

        private static bool SameTorrent(MovieBlocklist item, TorrentInfo release)
        {
            if (release.InfoHash.IsNotNullOrWhiteSpace())
            {
                return release.InfoHash.Equals(item.TorrentInfoHash, StringComparison.InvariantCultureIgnoreCase);
            }

            return item.SourceTitle.Equals(release.Title, StringComparison.InvariantCultureIgnoreCase) &&
                   HasSameIndexer(item, release.Indexer);
        }

        private static bool HasSameIndexer(MovieBlocklist item, string indexer)
        {
            if (item.Indexer.IsNullOrWhiteSpace())
            {
                return true;
            }

            return item.Indexer.Equals(indexer, StringComparison.InvariantCultureIgnoreCase);
        }

        private static bool HasSamePublishedDate(MovieBlocklist item, DateTime publishedDate)
        {
            if (!item.PublishedDate.HasValue)
            {
                return true;
            }

            return item.PublishedDate.Value.AddMinutes(-2) <= publishedDate &&
                   item.PublishedDate.Value.AddMinutes(2) >= publishedDate;
        }

        private static bool HasSameSize(MovieBlocklist item, long size)
        {
            if (!item.Size.HasValue)
            {
                return true;
            }

            return Math.Abs(item.Size.Value - size) <= 2.Megabytes();
        }

        private static string GetData(Dictionary<string, string> data, string key)
        {
            return data != null && data.TryGetValue(key, out var value) ? value : null;
        }
    }
}
