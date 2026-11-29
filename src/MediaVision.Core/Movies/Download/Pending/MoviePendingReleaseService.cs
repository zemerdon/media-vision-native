using System;
using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Download.Pending;
using MediaVision.Core.Parser.Model;

namespace MediaVision.Core.Movies.Download.Pending;

public interface IMoviePendingReleaseService
{
    List<MoviePendingRelease> All();
    MoviePendingRelease AddOrUpdate(RemoteMovie remoteMovie, PendingReleaseReason reason);
    MoviePendingRelease OldestPendingRelease(int movieId);
    void Delete(int id);
    void DeleteForMovie(int movieId);
}

public class MoviePendingReleaseService : IMoviePendingReleaseService
{
    private readonly IMoviePendingReleaseRepository _repository;

    public MoviePendingReleaseService(IMoviePendingReleaseRepository repository)
    {
        _repository = repository;
    }

    public List<MoviePendingRelease> All()
    {
        return _repository.All().ToList();
    }

    public MoviePendingRelease AddOrUpdate(
        RemoteMovie remoteMovie,
        PendingReleaseReason reason)
    {
        if (remoteMovie?.Movie == null)
        {
            throw new ArgumentException("Movie pending release requires a local Movie", nameof(remoteMovie));
        }

        if (remoteMovie.Release == null)
        {
            throw new ArgumentException("Movie pending release requires release information", nameof(remoteMovie));
        }

        var existing = _repository
            .AllForMovie(remoteMovie.Movie.Id)
            .FirstOrDefault(item => Matches(item.Release, remoteMovie.Release));

        if (existing != null)
        {
            existing.Release = remoteMovie.Release;
            if (existing.Reason != PendingReleaseReason.DownloadClientUnavailable ||
                reason == PendingReleaseReason.DownloadClientUnavailable)
            {
                existing.Reason = reason;
            }

            _repository.Update(existing);
            return existing;
        }

        return _repository.Insert(new MoviePendingRelease
        {
            MovieId = remoteMovie.Movie.Id,
            Added = DateTime.UtcNow,
            Release = remoteMovie.Release,
            Reason = reason
        });
    }

    public MoviePendingRelease OldestPendingRelease(int movieId)
    {
        return _repository.AllForMovie(movieId)
            .Where(pending => pending.Release != null)
            .OrderByDescending(pending => pending.Release.AgeMinutes)
            .FirstOrDefault();
    }

    public void Delete(int id)
    {
        _repository.Delete(id);
    }

    public void DeleteForMovie(int movieId)
    {
        _repository.DeleteForMovies(new List<int> { movieId });
    }

    private static bool Matches(ReleaseInfo left, ReleaseInfo right)
    {
        if (left == null || right == null)
        {
            return false;
        }

        if (left.IndexerId != right.IndexerId)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(left.Guid) &&
            !string.IsNullOrWhiteSpace(right.Guid))
        {
            return string.Equals(left.Guid, right.Guid, StringComparison.OrdinalIgnoreCase);
        }

        if (!string.IsNullOrWhiteSpace(left.DownloadUrl) &&
            !string.IsNullOrWhiteSpace(right.DownloadUrl))
        {
            return string.Equals(
                left.DownloadUrl,
                right.DownloadUrl,
                StringComparison.OrdinalIgnoreCase);
        }

        return left.IndexerId == right.IndexerId &&
               string.Equals(left.Title, right.Title, StringComparison.OrdinalIgnoreCase);
    }
}
