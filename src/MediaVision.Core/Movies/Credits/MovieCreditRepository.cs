using System.Collections.Generic;
using System.Linq;
using MediaVision.Core.Datastore;
using MediaVision.Core.Messaging.Events;

namespace MediaVision.Core.Movies.Credits;

public interface IMovieCreditRepository :
    IBasicRepository<MovieCredit>
{
    List<MovieCredit> AllForMovie(int movieId);
    void DeleteForMovies(List<int> movieIds);
}

public class MovieCreditRepository :
    BasicRepository<MovieCredit>,
    IMovieCreditRepository
{
    public MovieCreditRepository(
        IMainDatabase database,
        IEventAggregator eventAggregator)
        : base(database, eventAggregator)
    {
    }

    public List<MovieCredit> AllForMovie(int movieId)
    {
        return Query(credit => credit.MovieId == movieId)
            .OrderBy(credit => credit.Type)
            .ThenBy(credit => credit.Order)
            .ThenBy(credit => credit.PersonName)
            .ToList();
    }

    public void DeleteForMovies(List<int> movieIds)
    {
        Delete(credit => movieIds.Contains(credit.MovieId));
    }
}
