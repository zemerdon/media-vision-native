import { useQueryClient } from '@tanstack/react-query';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import Movie, { MovieAvailability } from 'Movie/Movie';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';

export interface MovieDiscoverItem {
  imdbId?: string;
  tmdbId: number;
  title: string;
  year: number;
  releaseDate?: string;
  listIds: number[];
  lists: string[];
  existingMovieId?: number;
  isExisting: boolean;
  isExcluded: boolean;
  canAdd: boolean;
  needsImdbResolution: boolean;
}

export interface MovieDiscoverAddPayload {
  imdbId?: string;
  tmdbId: number;
  title: string;
  year: number;
  monitored: boolean;
  minimumAvailability: MovieAvailability;
  qualityProfileId: number;
  rootFolderId: number;
  searchOnAdd: boolean;
  tags: number[];
}

export interface MovieDiscoverIdentityPayload {
  imdbId?: string;
  tmdbId: number;
  title: string;
  year: number;
}

interface MovieDiscoverExclusion {
  id: number;
  imdbId: string;
  tmdbId: number;
  title: string;
  year: number;
}

const PATH = '/movie/discover';

export function useMovieDiscover() {
  const result = useApiQuery<MovieDiscoverItem[]>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  return {
    ...result,
    data: result.data ?? [],
  };
}

function useInvalidateDiscover() {
  const queryClient = useQueryClient();

  return () =>
    queryClient.invalidateQueries({
      queryKey: movieApiQueryKey(PATH),
    });
}

export function useRefreshMovieDiscover() {
  const invalidate = useInvalidateDiscover();
  const mutation = useApiMutation<void, void>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH.concat('/refresh'),
    method: 'POST',
    mutationOptions: {
      onSuccess: invalidate,
    },
  });

  return {
    refreshDiscover: mutation.mutate,
    isRefreshing: mutation.isPending,
    refreshError: mutation.error,
  };
}

export function useAddDiscoveredMovie(onSuccess?: (movie: Movie) => void) {
  const invalidate = useInvalidateDiscover();
  const mutation = useApiMutation<Movie, MovieDiscoverAddPayload>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH.concat('/add'),
    method: 'POST',
    mutationOptions: {
      onSuccess: (movie) => {
        invalidate();
        onSuccess?.(movie);
      },
    },
  });

  return {
    addDiscoveredMovie: mutation.mutate,
    isAdding: mutation.isPending,
    addError: mutation.error,
  };
}

export function useExcludeDiscoveredMovie() {
  const invalidate = useInvalidateDiscover();
  const mutation = useApiMutation<
    MovieDiscoverExclusion,
    MovieDiscoverIdentityPayload
  >({
    apiRoot: MOVIE_API_ROOT,
    path: PATH.concat('/exclude'),
    method: 'POST',
    mutationOptions: {
      onSuccess: invalidate,
    },
  });

  return {
    excludeDiscoveredMovie: mutation.mutate,
    isExcluding: mutation.isPending,
    excludeError: mutation.error,
  };
}
