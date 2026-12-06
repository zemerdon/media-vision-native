import Fuse from 'fuse.js';
import Movie from 'Movie/Movie';

// Search only the Movies manager's catalogue. No Series provider/data
// may be used as a fallback, and this never requests an external lookup.
export default function getMovieLibrarySuggestions(
  movies: Movie[],
  query: string,
  limit = 10
): Movie[] {
  const value = query.trim();

  if (!value) {
    return [];
  }

  if (value.length === 1) {
    return movies
      .filter((movie) =>
        (movie.title || '')
          .toLocaleLowerCase()
          .startsWith(value.toLocaleLowerCase())
      )
      .slice(0, limit);
  }

  const fuse = new Fuse(movies, {
    shouldSort: true,
    ignoreLocation: true,
    threshold: 0.3,
    keys: ['title', 'originalTitle', 'alternateTitles.title', 'imdbId'],
  });

  return fuse.search(value, { limit }).map(({ item }) => item);
}
