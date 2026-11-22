import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { MOVIE_API_ROOT } from 'Movie/movieApi';

export type MovieCreditType = 'cast' | 'crew';

export interface MovieCredit {
  id: number;
  movieId: number;
  personImdbId: string;
  personName: string;
  category?: string | null;
  department?: string | null;
  job?: string | null;
  character?: string | null;
  order: number;
  type: MovieCreditType;
}

export interface MovieExtraFile {
  id: number;
  movieId: number;
  movieFileId: number;
  relativePath: string;
  extension: string;
  added: string;
  lastUpdated: string;
  type: 'other' | 'metadata';
}

const EMPTY_CREDITS: MovieCredit[] = [];
const EMPTY_EXTRA_FILES: MovieExtraFile[] = [];

export function useMovieCredits(movieId: number) {
  const result = useApiQuery<MovieCredit[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/credit',
    queryParams: { movieId },
    queryOptions: {
      enabled: movieId > 0,
      refetchOnWindowFocus: false,
    },
  });

  return {
    ...result,
    data: result.data ?? EMPTY_CREDITS,
  };
}

export function useMovieExtraFiles(movieId: number) {
  const result = useApiQuery<MovieExtraFile[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/extrafile',
    queryParams: { movieId },
    queryOptions: {
      enabled: movieId > 0,
      refetchOnWindowFocus: false,
    },
  });

  return {
    ...result,
    data: result.data ?? EMPTY_EXTRA_FILES,
  };
}
