using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.LibraryOptimization
{
    // Persisted work states are observational only. There is intentionally no
    // Downloading, Approved, Replacing, or Completed transition.
    public enum OptimizerJobState
    {
        AwaitingEvidence = 0,
        NeedsReview = 1,
        Skipped = 2,
        Rejected = 3
    }

    public enum OptimizerExceptionDisposition
    {
        NeedsReview = 0,
        Skipped = 1
    }

    public class LibraryOptimizerJob : ModelBase
    {
        public OptimizerManager Manager { get; set; }
        public int ProfileId { get; set; }
        public int LocalMediaId { get; set; }
        public OptimizerJobState State { get; set; } = OptimizerJobState.AwaitingEvidence;
        public string OriginalFingerprint { get; set; }
        public string CandidateFingerprint { get; set; }
        public string Reason { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public void Validate()
        {
            if (ProfileId <= 0 || LocalMediaId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(LocalMediaId), "Persisted local media and profile identity must be positive.");
            }

            if (!Enum.IsDefined(typeof(OptimizerJobState), State))
            {
                throw new ArgumentException("Unknown optimizer job state");
            }
        }
    }

    public class LibraryOptimizerException : ModelBase
    {
        public OptimizerManager Manager { get; set; }
        public int JobId { get; set; }
        public int ProfileId { get; set; }
        public int LocalMediaId { get; set; }
        public OptimizerExceptionDisposition Disposition { get; set; }
        public string Reason { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public void Validate()
        {
            if (JobId <= 0 || ProfileId <= 0 || LocalMediaId <= 0 || string.IsNullOrWhiteSpace(Reason))
            {
                throw new ArgumentException("Exception requires a persisted job, profile, local identity, and reason");
            }

            if (!Enum.IsDefined(typeof(OptimizerExceptionDisposition), Disposition))
            {
                throw new ArgumentException("Unknown optimizer exception disposition");
            }
        }
    }

    public sealed class SeriesLibraryOptimizerJob : LibraryOptimizerJob
    {
        public SeriesLibraryOptimizerJob()
        {
            Manager = OptimizerManager.Series;
        }
    }

    public sealed class MovieLibraryOptimizerJob : LibraryOptimizerJob
    {
        public MovieLibraryOptimizerJob()
        {
            Manager = OptimizerManager.Movies;
        }
    }

    public sealed class SeriesLibraryOptimizerException : LibraryOptimizerException
    {
        public SeriesLibraryOptimizerException()
        {
            Manager = OptimizerManager.Series;
        }
    }

    public sealed class MovieLibraryOptimizerException : LibraryOptimizerException
    {
        public MovieLibraryOptimizerException()
        {
            Manager = OptimizerManager.Movies;
        }
    }

    public interface ISeriesLibraryOptimizerJobRepository : IBasicRepository<SeriesLibraryOptimizerJob>
    {
    }

    public sealed class SeriesLibraryOptimizerJobRepository : BasicRepository<SeriesLibraryOptimizerJob>, ISeriesLibraryOptimizerJobRepository
    {
        public SeriesLibraryOptimizerJobRepository(IMainDatabase database, IEventAggregator events)
            : base(database, events)
        {
        }
    }

    public interface IMovieLibraryOptimizerJobRepository : IBasicRepository<MovieLibraryOptimizerJob>
    {
    }

    public sealed class MovieLibraryOptimizerJobRepository : BasicRepository<MovieLibraryOptimizerJob>, IMovieLibraryOptimizerJobRepository
    {
        public MovieLibraryOptimizerJobRepository(IMainDatabase database, IEventAggregator events)
            : base(database, events)
        {
        }
    }

    public interface ISeriesLibraryOptimizerExceptionRepository : IBasicRepository<SeriesLibraryOptimizerException>
    {
    }

    public sealed class SeriesLibraryOptimizerExceptionRepository : BasicRepository<SeriesLibraryOptimizerException>, ISeriesLibraryOptimizerExceptionRepository
    {
        public SeriesLibraryOptimizerExceptionRepository(IMainDatabase database, IEventAggregator events)
            : base(database, events)
        {
        }
    }

    public interface IMovieLibraryOptimizerExceptionRepository : IBasicRepository<MovieLibraryOptimizerException>
    {
    }

    public sealed class MovieLibraryOptimizerExceptionRepository : BasicRepository<MovieLibraryOptimizerException>, IMovieLibraryOptimizerExceptionRepository
    {
        public MovieLibraryOptimizerExceptionRepository(IMainDatabase database, IEventAggregator events)
            : base(database, events)
        {
        }
    }

    public interface ISeriesLibraryOptimizerQueueService
    {
        List<SeriesLibraryOptimizerJob> AllJobs();
        List<SeriesLibraryOptimizerException> AllExceptions();
        SeriesLibraryOptimizerJob Queue(SeriesLibraryOptimizerJob job);
        SeriesLibraryOptimizerException RecordException(SeriesLibraryOptimizerException exception);
    }

    public sealed class SeriesLibraryOptimizerQueueService : ISeriesLibraryOptimizerQueueService
    {
        private readonly ISeriesLibraryOptimizerProfileRepository _profiles;
        private readonly ISeriesLibraryOptimizerJobRepository _jobs;
        private readonly ISeriesLibraryOptimizerExceptionRepository _exceptions;

        public SeriesLibraryOptimizerQueueService(
            ISeriesLibraryOptimizerProfileRepository profiles,
            ISeriesLibraryOptimizerJobRepository jobs,
            ISeriesLibraryOptimizerExceptionRepository exceptions)
        {
            _profiles = profiles;
            _jobs = jobs;
            _exceptions = exceptions;
        }

        public List<SeriesLibraryOptimizerJob> AllJobs()
        {
            return _jobs.All().ToList();
        }

        public List<SeriesLibraryOptimizerException> AllExceptions()
        {
            return _exceptions.All().ToList();
        }

        public SeriesLibraryOptimizerJob Queue(SeriesLibraryOptimizerJob job)
        {
            if (job.Manager != OptimizerManager.Series)
            {
                throw new InvalidOperationException("A different manager owns this work item");
            }

            job.State = OptimizerJobState.AwaitingEvidence;
            job.Validate();
            var profile = _profiles.Get(job.ProfileId);

            if (profile == null || !profile.Enabled)
            {
                throw new InvalidOperationException("Only enabled Series profiles can create audit jobs");
            }

            return _jobs.Insert(job);
        }

        public SeriesLibraryOptimizerException RecordException(SeriesLibraryOptimizerException exception)
        {
            if (exception.Manager != OptimizerManager.Series)
            {
                throw new InvalidOperationException("A different manager owns this exception");
            }

            exception.Validate();
            var job = _jobs.Get(exception.JobId);

            if (job == null || job.ProfileId != exception.ProfileId || job.LocalMediaId != exception.LocalMediaId)
            {
                throw new InvalidOperationException("Exception does not belong to the Series work item");
            }

            return _exceptions.Insert(exception);
        }
    }

    public interface IMovieLibraryOptimizerQueueService
    {
        List<MovieLibraryOptimizerJob> AllJobs();
        List<MovieLibraryOptimizerException> AllExceptions();
        MovieLibraryOptimizerJob Queue(MovieLibraryOptimizerJob job);
        MovieLibraryOptimizerException RecordException(MovieLibraryOptimizerException exception);
    }

    public sealed class MovieLibraryOptimizerQueueService : IMovieLibraryOptimizerQueueService
    {
        private readonly IMovieLibraryOptimizerProfileRepository _profiles;
        private readonly IMovieLibraryOptimizerJobRepository _jobs;
        private readonly IMovieLibraryOptimizerExceptionRepository _exceptions;

        public MovieLibraryOptimizerQueueService(
            IMovieLibraryOptimizerProfileRepository profiles,
            IMovieLibraryOptimizerJobRepository jobs,
            IMovieLibraryOptimizerExceptionRepository exceptions)
        {
            _profiles = profiles;
            _jobs = jobs;
            _exceptions = exceptions;
        }

        public List<MovieLibraryOptimizerJob> AllJobs()
        {
            return _jobs.All().ToList();
        }

        public List<MovieLibraryOptimizerException> AllExceptions()
        {
            return _exceptions.All().ToList();
        }

        public MovieLibraryOptimizerJob Queue(MovieLibraryOptimizerJob job)
        {
            if (job.Manager != OptimizerManager.Movies)
            {
                throw new InvalidOperationException("A different manager owns this work item");
            }

            job.State = OptimizerJobState.AwaitingEvidence;
            job.Validate();
            var profile = _profiles.Get(job.ProfileId);

            if (profile == null || !profile.Enabled)
            {
                throw new InvalidOperationException("Only enabled Movies profiles can create audit jobs");
            }

            return _jobs.Insert(job);
        }

        public MovieLibraryOptimizerException RecordException(MovieLibraryOptimizerException exception)
        {
            if (exception.Manager != OptimizerManager.Movies)
            {
                throw new InvalidOperationException("A different manager owns this exception");
            }

            exception.Validate();
            var job = _jobs.Get(exception.JobId);

            if (job == null || job.ProfileId != exception.ProfileId || job.LocalMediaId != exception.LocalMediaId)
            {
                throw new InvalidOperationException("Exception does not belong to the Movie work item");
            }

            return _exceptions.Insert(exception);
        }
    }
}
