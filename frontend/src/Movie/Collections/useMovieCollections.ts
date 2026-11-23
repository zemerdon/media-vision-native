import { useQueryClient } from '@tanstack/react-query';
import ModelBase from 'App/ModelBase';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import Movie, { MovieAvailability } from 'Movie/Movie';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';

export interface MovieCollectionMember extends ModelBase {
  imdbId?: string;
  tmdbId: number;
  title: string;
  year: number;
  status: string;
  inCinemas?: string;
  physicalRelease?: string;
  digitalRelease?: string;
  overview?: string;
  runtime: number;
  genres: string[];
  existingMovieId?: number;
  isExisting: boolean;
  isExcluded: boolean;
  canAdd: boolean;
}

export interface MovieCollectionModel extends ModelBase {
  tmdbId?: number;
  title: string;
  sortTitle: string;
  overview?: string;
  monitored: boolean;
  qualityProfileId: number;
  rootFolderId: number;
  rootFolderPath?: string;
  searchOnAdd: boolean;
  minimumAvailability: MovieAvailability;
  lastInfoSync?: string;
  added?: string;
  tags: number[];
  movies: MovieCollectionMember[];
  missingMovies: number;
}

export interface MovieCollectionBulkPayload {
  collectionIds: number[];
  monitored?: boolean;
  monitorMovies?: boolean;
  searchOnAdd?: boolean;
  qualityProfileId?: number;
  rootFolderId?: number;
  minimumAvailability?: MovieAvailability;
  tags?: number[];
  applyTags?: string;
}

const PATH = '/movie/collection';

export function useMovieCollections() {
  const result = useApiQuery<MovieCollectionModel[]>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  return {
    ...result,
    data: result.data ?? [],
  };
}

function useInvalidateMovieCollections() {
  const queryClient = useQueryClient();

  return () =>
    queryClient.invalidateQueries({
      queryKey: movieApiQueryKey(PATH),
    });
}

export function useUpdateMovieCollection(id: number) {
  const invalidate = useInvalidateMovieCollections();
  const mutation = useApiMutation<MovieCollectionModel, MovieCollectionModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH.concat('/', String(id)),
    method: 'PUT',
    mutationOptions: {
      onSuccess: invalidate,
    },
  });

  return {
    updateCollection: mutation.mutate,
    isUpdating: mutation.isPending,
    updateError: mutation.error,
  };
}

export function useBulkUpdateMovieCollections() {
  const invalidate = useInvalidateMovieCollections();
  const mutation = useApiMutation<
    MovieCollectionModel[],
    MovieCollectionBulkPayload
  >({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
    method: 'PUT',
    mutationOptions: {
      onSuccess: invalidate,
    },
  });

  return {
    updateCollections: mutation.mutate,
    isUpdating: mutation.isPending,
    updateError: mutation.error,
  };
}

export function useRefreshMovieCollections() {
  const invalidate = useInvalidateMovieCollections();
  const mutation = useApiMutation<void, void>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH.concat('/refresh'),
    method: 'POST',
    mutationOptions: {
      onSuccess: invalidate,
    },
  });

  return {
    refreshCollections: mutation.mutate,
    isRefreshing: mutation.isPending,
    refreshError: mutation.error,
  };
}

export function useRefreshMovieCollection(id: number) {
  const invalidate = useInvalidateMovieCollections();
  const mutation = useApiMutation<MovieCollectionModel, void>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH.concat('/', String(id), '/refresh'),
    method: 'POST',
    mutationOptions: {
      onSuccess: invalidate,
    },
  });

  return {
    refreshCollection: mutation.mutate,
    isRefreshing: mutation.isPending,
    refreshError: mutation.error,
  };
}

export function useAddMissingCollectionMovies(id: number) {
  const invalidate = useInvalidateMovieCollections();
  const mutation = useApiMutation<Movie[], void>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH.concat('/', String(id), '/missing'),
    method: 'POST',
    mutationOptions: {
      onSuccess: invalidate,
    },
  });

  return {
    addMissingMovies: mutation.mutate,
    isAddingMissing: mutation.isPending,
  };
}

export function useAddMovieCollectionMember(
  collectionId: number,
  memberId: number
) {
  const invalidate = useInvalidateMovieCollections();
  const mutation = useApiMutation<Movie, void>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH.concat(
      '/',
      String(collectionId),
      '/member/',
      String(memberId),
      '/add'
    ),
    method: 'POST',
    mutationOptions: {
      onSuccess: invalidate,
    },
  });

  return {
    addMember: mutation.mutate,
    isAdding: mutation.isPending,
  };
}
