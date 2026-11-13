using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Cache;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.CustomFormats
{
    public interface IMovieCustomFormatService
    {
        MovieCustomFormat Insert(MovieCustomFormat customFormat);
        void Update(MovieCustomFormat customFormat);
        List<MovieCustomFormat> All();
        MovieCustomFormat GetById(int id);
        List<MovieCustomFormat> GetByIds(IEnumerable<int> ids);
        void Delete(int id);
    }

    public class MovieCustomFormatService : IMovieCustomFormatService
    {
        private readonly IMovieCustomFormatRepository _repository;
        private readonly IEventAggregator _eventAggregator;
        private readonly ICached<Dictionary<int, MovieCustomFormat>> _cache;

        public MovieCustomFormatService(
            IMovieCustomFormatRepository repository,
            ICacheManager cacheManager,
            IEventAggregator eventAggregator)
        {
            _repository = repository;
            _eventAggregator = eventAggregator;
            _cache = cacheManager.GetCache<Dictionary<int, MovieCustomFormat>>(
                typeof(MovieCustomFormat),
                "movie-formats");
        }

        public MovieCustomFormat Insert(MovieCustomFormat customFormat)
        {
            var result = _repository.Insert(customFormat);
            _cache.Clear();
            _eventAggregator.PublishEvent(new MovieCustomFormatAddedEvent(result));
            return result;
        }

        public void Update(MovieCustomFormat customFormat)
        {
            _repository.Update(customFormat);
            _cache.Clear();
        }

        public List<MovieCustomFormat> All()
        {
            return AllDictionary().Values.OrderBy(format => format.Name).ToList();
        }

        public MovieCustomFormat GetById(int id)
        {
            return AllDictionary()[id];
        }

        public List<MovieCustomFormat> GetByIds(IEnumerable<int> ids)
        {
            var all = AllDictionary();

            return ids.Distinct()
                .Where(all.ContainsKey)
                .Select(id => all[id])
                .ToList();
        }

        public void Delete(int id)
        {
            var format = _repository.Get(id);
            _eventAggregator.PublishEvent(new MovieCustomFormatDeletedEvent(format));
            _repository.Delete(id);
            _cache.Clear();
        }

        private Dictionary<int, MovieCustomFormat> AllDictionary()
        {
            return _cache.Get(
                "all",
                () => _repository.All().ToDictionary(format => format.Id));
        }
    }
}
