using System.Collections.Generic;
using System.Linq;
using MediaVision.Common.Extensions;
using MediaVision.Core.Messaging.Events;
using MediaVision.Core.ThingiProvider.Events;

namespace MediaVision.Core.Movies.ImportLists
{
    public interface IMovieImportListItemService
    {
        List<MovieImportListItem> All();
        List<MovieImportListItem> GetAllForList(int listId);
        List<MovieImportListItem> SyncMoviesForList(
            List<MovieImportListItem> movies,
            int listId);
    }

    public class MovieImportListItemService :
        IMovieImportListItemService,
        IHandleAsync<ProviderDeletedEvent<IMovieImportList>>
    {
        private readonly IMovieImportListItemRepository _repository;

        public MovieImportListItemService(
            IMovieImportListItemRepository repository)
        {
            _repository = repository;
        }

        public List<MovieImportListItem> All()
        {
            return _repository.All().ToList();
        }

        public List<MovieImportListItem> GetAllForList(int listId)
        {
            return _repository.GetAllForList(listId);
        }

        public List<MovieImportListItem> SyncMoviesForList(
            List<MovieImportListItem> movies,
            int listId)
        {
            var existing = GetAllForList(listId);
            var toAdd = new List<MovieImportListItem>();
            var toUpdate = new List<MovieImportListItem>();

            foreach (var movie in movies)
            {
                movie.MovieImportListId = listId;
                movie.ImdbId = NormalizeImdbId(movie.ImdbId);

                var current = FindItem(existing, movie);
                if (current == null)
                {
                    toAdd.Add(movie);
                    continue;
                }

                existing.Remove(current);
                current.Title = movie.Title;
                current.Year = movie.Year;
                current.TmdbId = movie.TmdbId;
                current.ImdbId = NormalizeImdbId(movie.ImdbId);
                current.ReleaseDate = movie.ReleaseDate;
                toUpdate.Add(current);
            }

            _repository.InsertMany(toAdd);
            _repository.UpdateMany(toUpdate);
            _repository.DeleteMany(existing);

            return existing.ToList();
        }

        public void HandleAsync(
            ProviderDeletedEvent<IMovieImportList> message)
        {
            _repository.DeleteMany(GetAllForList(message.ProviderId));
        }

        private static MovieImportListItem FindItem(
            IEnumerable<MovieImportListItem> existing,
            MovieImportListItem candidate)
        {
            var candidateImdb = NormalizeImdbId(candidate.ImdbId);

            return existing.FirstOrDefault(item =>
            {
                var existingImdb = NormalizeImdbId(item.ImdbId);

                if (existingImdb.IsNotNullOrWhiteSpace() &&
                    candidateImdb.IsNotNullOrWhiteSpace() &&
                    existingImdb == candidateImdb)
                {
                    return true;
                }

                if (item.TmdbId > 0 &&
                    candidate.TmdbId > 0 &&
                    item.TmdbId == candidate.TmdbId)
                {
                    return true;
                }

                return item.Title.IsNotNullOrWhiteSpace() &&
                       candidate.Title.IsNotNullOrWhiteSpace() &&
                       item.Year == candidate.Year &&
                       item.Title.EqualsIgnoreCase(candidate.Title);
            });
        }

        private static string NormalizeImdbId(string imdbId)
        {
            if (imdbId.IsNullOrWhiteSpace())
            {
                return null;
            }

            return Parser.Parser.NormalizeImdbId(
                imdbId.Trim().ToLowerInvariant());
        }
    }
}
