import { useMemo } from 'react';
import Movie from './Movie';
import { useMovies } from './useMovies';

export type MovieIdentity = Pick<Movie, 'metadataSource' | 'imdbId' | 'tmdbId'>;

export function getMovieIdentityKey(movie: MovieIdentity) {
  if (movie.metadataSource === 'imdb' && movie.imdbId) {
    return `imdb:${movie.imdbId.toLowerCase()}`;
  }

  if (movie.metadataSource === 'tmdb' && movie.tmdbId > 0) {
    return `tmdb:${movie.tmdbId}`;
  }

  if (movie.imdbId) {
    return `imdb:${movie.imdbId.toLowerCase()}`;
  }

  if (movie.tmdbId > 0) {
    return `tmdb:${movie.tmdbId}`;
  }

  return undefined;
}

export default function useExistingMovie(candidate: MovieIdentity | undefined) {
  const { data: movies = [] } = useMovies();

  return useMemo(() => {
    if (!candidate) {
      return false;
    }

    const key = getMovieIdentityKey(candidate);

    if (!key) {
      return false;
    }

    return movies.some((movie) => getMovieIdentityKey(movie) === key);
  }, [candidate, movies]);
}
