using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.LibraryOptimization
{
    // Separate types and tables guarantee independent operational persistence.
    // No Series-as-Movie or Movie-as-Series profile fallback is permitted.
    public sealed class SeriesLibraryOptimizerProfile : LibraryOptimizerProfile
    {
        public SeriesLibraryOptimizerProfile()
        {
            Manager = OptimizerManager.Series;
        }
    }

    public sealed class MovieLibraryOptimizerProfile : LibraryOptimizerProfile
    {
        public MovieLibraryOptimizerProfile()
        {
            Manager = OptimizerManager.Movies;
        }
    }

    public interface ISeriesLibraryOptimizerProfileRepository : IBasicRepository<SeriesLibraryOptimizerProfile>
    {
    }

    public sealed class SeriesLibraryOptimizerProfileRepository :
        BasicRepository<SeriesLibraryOptimizerProfile>, ISeriesLibraryOptimizerProfileRepository
    {
        public SeriesLibraryOptimizerProfileRepository(IMainDatabase database, IEventAggregator events)
            : base(database, events)
        {
        }
    }

    public interface IMovieLibraryOptimizerProfileRepository : IBasicRepository<MovieLibraryOptimizerProfile>
    {
    }

    public sealed class MovieLibraryOptimizerProfileRepository :
        BasicRepository<MovieLibraryOptimizerProfile>, IMovieLibraryOptimizerProfileRepository
    {
        public MovieLibraryOptimizerProfileRepository(IMainDatabase database, IEventAggregator events)
            : base(database, events)
        {
        }
    }

    public interface ISeriesLibraryOptimizerProfileService
    {
        List<SeriesLibraryOptimizerProfile> All();
        SeriesLibraryOptimizerProfile Get(int id);
        SeriesLibraryOptimizerProfile Add(SeriesLibraryOptimizerProfile profile);
        void Update(SeriesLibraryOptimizerProfile profile);
        void Delete(int id);
    }

    public class SeriesLibraryOptimizerProfileService : ISeriesLibraryOptimizerProfileService
    {
        private readonly ISeriesLibraryOptimizerProfileRepository _repository;

        public SeriesLibraryOptimizerProfileService(ISeriesLibraryOptimizerProfileRepository repository)
        {
            _repository = repository;
        }

        public List<SeriesLibraryOptimizerProfile> All()
        {
            return _repository.All().ToList();
        }

        public SeriesLibraryOptimizerProfile Get(int id)
        {
            return _repository.Get(id);
        }

        public SeriesLibraryOptimizerProfile Add(SeriesLibraryOptimizerProfile profile)
        {
            // The submitted domain is never allowed to choose the destination.
            profile.Manager = OptimizerManager.Series;
            profile.Validate();
            return _repository.Insert(profile);
        }

        public void Update(SeriesLibraryOptimizerProfile profile)
        {
            profile.Manager = OptimizerManager.Series;
            profile.Validate();
            _repository.Update(profile);
        }

        public void Delete(int id)
        {
            _repository.Delete(id);
        }
    }

    public interface IMovieLibraryOptimizerProfileService
    {
        List<MovieLibraryOptimizerProfile> All();
        MovieLibraryOptimizerProfile Get(int id);
        MovieLibraryOptimizerProfile Add(MovieLibraryOptimizerProfile profile);
        void Update(MovieLibraryOptimizerProfile profile);
        void Delete(int id);
    }

    public class MovieLibraryOptimizerProfileService : IMovieLibraryOptimizerProfileService
    {
        private readonly IMovieLibraryOptimizerProfileRepository _repository;

        public MovieLibraryOptimizerProfileService(IMovieLibraryOptimizerProfileRepository repository)
        {
            _repository = repository;
        }

        public List<MovieLibraryOptimizerProfile> All()
        {
            return _repository.All().ToList();
        }

        public MovieLibraryOptimizerProfile Get(int id)
        {
            return _repository.Get(id);
        }

        public MovieLibraryOptimizerProfile Add(MovieLibraryOptimizerProfile profile)
        {
            profile.Manager = OptimizerManager.Movies;
            profile.Validate();
            return _repository.Insert(profile);
        }

        public void Update(MovieLibraryOptimizerProfile profile)
        {
            profile.Manager = OptimizerManager.Movies;
            profile.Validate();
            _repository.Update(profile);
        }

        public void Delete(int id)
        {
            _repository.Delete(id);
        }
    }
}
