import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import MovieWanted from './MovieWanted';

const EMPTY: MovieWanted[] = [];

export const useMovieMissing = () => {
  const result = useApiQuery<MovieWanted[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/wanted/missing',
  });

  return {
    ...result,
    data: result.data ?? EMPTY,
  };
};

export const useMovieCutoffUnmet = () => {
  const result = useApiQuery<MovieWanted[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/wanted/cutoff',
  });

  return {
    ...result,
    data: result.data ?? EMPTY,
  };
};
