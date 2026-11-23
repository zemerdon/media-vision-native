using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Blocklisting
{
    public interface IMovieBlocklistRepository : IBasicRepository<MovieBlocklist>
    {
        List<MovieBlocklist> BlocklistedByTitle(int movieId, string sourceTitle);
        List<MovieBlocklist> BlocklistedByTorrentInfoHash(int movieId, string torrentInfoHash);
        List<MovieBlocklist> BlocklistedByMovie(int movieId);
        void DeleteForMovies(List<int> movieIds);
    }

    public class MovieBlocklistRepository : BasicRepository<MovieBlocklist>, IMovieBlocklistRepository
    {
        public MovieBlocklistRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<MovieBlocklist> BlocklistedByTitle(int movieId, string sourceTitle)
        {
            return Query(item => item.MovieId == movieId && item.SourceTitle.Contains(sourceTitle));
        }

        public List<MovieBlocklist> BlocklistedByTorrentInfoHash(int movieId, string torrentInfoHash)
        {
            return Query(item => item.MovieId == movieId && item.TorrentInfoHash.Contains(torrentInfoHash));
        }

        public List<MovieBlocklist> BlocklistedByMovie(int movieId)
        {
            return Query(item => item.MovieId == movieId)
                .OrderByDescending(item => item.Date)
                .ToList();
        }

        public void DeleteForMovies(List<int> movieIds)
        {
            Delete(item => movieIds.Contains(item.MovieId));
        }
    }
}
