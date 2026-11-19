using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Download.History
{
    public interface IDownloadHistoryRepository : IBasicRepository<DownloadHistory>
    {
        List<DownloadHistory> FindByDownloadId(string downloadId);
        List<DownloadHistory> FindBySeriesDownloadId(string downloadId);
        List<DownloadHistory> FindByMovieDownloadId(string downloadId);
        List<DownloadHistory> FindByMovieDownloadId(string downloadId, int downloadClientId);
        List<DownloadHistory> FindByMovieId(int movieId);
        void DeleteBySeriesIds(List<int> seriesIds);
        void DeleteByMovieIds(List<int> movieIds);
        void ClearMovieHistory();
    }

    public class DownloadHistoryRepository : BasicRepository<DownloadHistory>, IDownloadHistoryRepository
    {
        public DownloadHistoryRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<DownloadHistory> FindByDownloadId(string downloadId)
        {
            return Query(h => h.DownloadId == downloadId).OrderByDescending(h => h.Date).ToList();
        }

        public List<DownloadHistory> FindBySeriesDownloadId(string downloadId)
        {
            return Query(h => h.DownloadId == downloadId && h.SeriesId > 0 && h.MovieId == 0)
                .OrderByDescending(h => h.Date)
                .ToList();
        }

        public List<DownloadHistory> FindByMovieDownloadId(string downloadId)
        {
            return Query(h => h.DownloadId == downloadId && h.MovieId > 0 && h.SeriesId == 0)
                .OrderByDescending(h => h.Date)
                .ToList();
        }

        public List<DownloadHistory> FindByMovieDownloadId(string downloadId, int downloadClientId)
        {
            return Query(h => h.DownloadId == downloadId &&
                              h.DownloadClientId == downloadClientId &&
                              h.MovieId > 0 &&
                              h.SeriesId == 0)
                .OrderByDescending(h => h.Date)
                .ToList();
        }

        public List<DownloadHistory> FindByMovieId(int movieId)
        {
            return Query(h => h.MovieId == movieId)
                .OrderByDescending(h => h.Date)
                .ToList();
        }

        public void DeleteBySeriesIds(List<int> seriesIds)
        {
            Delete(r => seriesIds.Contains(r.SeriesId));
        }

        public void DeleteByMovieIds(List<int> movieIds)
        {
            Delete(r => movieIds.Contains(r.MovieId));
        }

        public void ClearMovieHistory()
        {
            // Movie history and Series download tracking coexist in this
            // table. Never purge the shared table when clearing Movies.
            Delete(r => r.MovieId > 0 && r.SeriesId == 0);
        }
    }
}
