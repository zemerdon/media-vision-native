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

export function getMovieExternalIdentityKeys(movie: MovieIdentity): string[] {
  return [
    ...(/^tt\d{7,}$/i.test(movie.imdbId ?? '')
      ? [`imdb:${movie.imdbId.toLowerCase()}`]
      : []),
    ...(movie.tmdbId > 0 ? [`tmdb:${movie.tmdbId}`] : []),
  ];
}

export default function useExistingMovie(candidate: MovieIdentity | undefined) {
  const { data: movies = [] } = useMovies();

  return useMemo(() => {
    if (!candidate) {
      return false;
    }

    const keys = new Set(getMovieExternalIdentityKeys(candidate));

    if (!keys.size) {
      return false;
    }

    return movies.some((movie) =>
      getMovieExternalIdentityKeys(movie).some((key) => keys.has(key))
    );
  }, [candidate, movies]);
}
