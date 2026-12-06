import { useQueryClient } from '@tanstack/react-query';
import { useMemo } from 'react';
import useApiMutation, {
  addOrUpdateQueryClientItem,
} from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import getImportFallbackTerm from 'Utilities/String/getImportFallbackTerm';
import Movie, { MovieAvailability } from './Movie';
import { MOVIE_API_ROOT, movieApiQueryKey } from './movieApi';

const DEFAULT_MOVIES: Movie[] = [];

export const useMovies = (refreshWhileBrowsing = false) => {
  const result = useApiQuery<Movie[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie',
    queryOptions: {
      staleTime: 5 * 60 * 1000,
      gcTime: Infinity,
      // The library also changes outside this browser (folder imports,
      // background scans and other sessions). Keep the open Movies index
      // current without polling from every details/sidebar consumer.
      refetchOnMount: refreshWhileBrowsing ? 'always' : undefined,
      refetchInterval: refreshWhileBrowsing ? 60 * 1000 : undefined,
    },
  });

  const data = useMemo(
    () =>
      (result.data ?? DEFAULT_MOVIES).map((movie) => ({
        ...movie,
        movieFileCount: movie.movieFileCount ?? 0,
        sizeOnDisk: movie.sizeOnDisk ?? 0,
      })),
    [result.data]
  );

  return {
    ...result,
    data,
  };
};

export const useRefreshMovie = (movieId: number) => {
  const queryClient = useQueryClient();

  const { mutate, mutateAsync, isPending, error } = useApiMutation<Movie, void>(
    {
      apiRoot: MOVIE_API_ROOT,
      path: `/movie/${movieId}/refresh`,
      method: 'POST',
      mutationOptions: {
        onSuccess: (movie) => {
          queryClient.setQueryData<Movie[]>(
            movieApiQueryKey('/movie'),
            (oldMovies = []) =>
              addOrUpdateQueryClientItem(oldMovies, movie, 'id')
          );

          for (const path of [
            '/movie/credit',
            '/movie/extrafile',
            '/moviefile',
            '/movie/collection',
          ]) {
            queryClient.invalidateQueries({ queryKey: movieApiQueryKey(path) });
          }
        },
      },
    }
  );

  return {
    refreshMovie: mutate,
    refreshMovieAsync: mutateAsync,
    isRefreshingMovie: isPending,
    refreshMovieError: error,
  };
};

export const useSetMovieMonitored = (movieId: number) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    Movie,
    { monitored: boolean }
  >({
    apiRoot: MOVIE_API_ROOT,
    path: `/movie/${movieId}/monitored`,
    method: 'PUT',
    mutationOptions: {
      onSuccess: (movie) => {
        queryClient.setQueryData<Movie[]>(
          movieApiQueryKey('/movie'),
          (oldMovies = []) => addOrUpdateQueryClientItem(oldMovies, movie, 'id')
        );
      },
    },
  });

  return {
    setMovieMonitored: mutate,
    isSettingMovieMonitored: isPending,
    setMovieMonitoredError: error,
  };
};

interface MovieBulkPayload {
  movieIds: number[];
  monitored?: boolean;
  minimumAvailability?: MovieAvailability;
  qualityProfileId?: number;
  tags?: number[];
  applyTags?: 'add' | 'remove' | 'replace';
  deleteFiles?: boolean;
}

const useMovieBulkMutation = (
  path: string,
  method: 'POST' | 'PUT',
  onSuccess?: () => void
) => {
  const queryClient = useQueryClient();

  return useApiMutation<unknown, MovieBulkPayload>({
    apiRoot: MOVIE_API_ROOT,
    path,
    method,
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/history'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/queue'),
        });
        onSuccess?.();
      },
    },
  });
};

export const useBulkRefreshMovies = () => {
  const { mutate, isPending, error } = useMovieBulkMutation(
    '/movie/bulk/refresh',
    'POST'
  );

  return {
    refreshMovies: mutate,
    isRefreshingMovies: isPending,
    refreshMoviesError: error,
  };
};

export const useBulkEditMovies = (onSuccess?: () => void) => {
  const { mutate, isPending, error } = useMovieBulkMutation(
    '/movie/bulk',
    'PUT',
    onSuccess
  );

  return {
    editMovies: mutate,
    isEditingMovies: isPending,
    editMoviesError: error,
  };
};

export const useBulkRenameMovies = (onSuccess?: () => void) => {
  const { mutate, isPending, error } = useMovieBulkMutation(
    '/movie/bulk/rename',
    'POST',
    onSuccess
  );

  return {
    renameMovies: mutate,
    isRenamingMovies: isPending,
    renameMoviesError: error,
  };
};

export const useBulkDeleteMovies = (onSuccess?: () => void) => {
  const { mutate, isPending, error } = useMovieBulkMutation(
    '/movie/bulk/delete',
    'POST',
    onSuccess
  );

  return {
    deleteMovies: mutate,
    isDeletingMovies: isPending,
    deleteMoviesError: error,
  };
};

export const useLookupMovieByImdbId = (
  imdbId: string,
  isEnabled: boolean = true
) => {
  return useApiQuery<Movie>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/lookup/imdb',
    queryParams: {
      imdbId,
    },
    queryOptions: {
      enabled: isEnabled && !!imdbId,
      refetchOnWindowFocus: false,
      retry: false,
    },
  });
};

export interface MovieImportDecisionResponse {
  status: 'confirmed' | 'review' | 'failed';
  reason: string;
  reviewEvidence?: string[];
  secondaryRuntimeMinutes?: number | null;
  wikidataPending?: boolean;
  wikidataStatus?: string;
  wikidataRequests?: number;
  tmdbEvidenceRequests?: number;
  lookupDurationMs?: number;
  candidates: Movie[];
  selected?: Movie | null;
  suggested?: Movie | null;
}

// Movie-only decision; a fresh request for every preview session.
// Ordinary Add Movie and manual title lookups retain their own path.
export const useMovieImportDecision = (
  term: string,
  year: number | undefined,
  enabled: boolean,
  includeShortFilms = true,
  deferWikidata = false
) =>
  useApiQuery<MovieImportDecisionResponse>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/lookup/importDecision',
    queryParams: { term, ...(year ? { year } : {}), includeShortFilms, deferWikidata },
    queryOptions: {
      enabled: enabled && !!term,
      staleTime: 0,
      retry: false,
      refetchOnWindowFocus: false,
    },
  });

// Read-only distinct Movies provider identity evidence. The configured
// primary candidate lookup remains the source of accepted import identities.
export const useLookupMovieIndependent = (
  term: string,
  enabled: boolean,
  year?: number
) =>
  useApiQuery<Movie[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/lookup/title',
    queryParams: {
      term,
      ...(year ? { year } : {}),
      independentVerification: true,
    },
    queryOptions: {
      enabled: enabled && !!term,
      refetchOnWindowFocus: false,
      staleTime: 0,
      retry: false,
    },
  });

export const useLookupMovieByTitle = (
  term: string,
  isEnabled: boolean = true,
  year?: number,
  importMode = false
) => {
  const primary = useApiQuery<Movie[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/lookup/title',
    queryParams: {
      term,
      ...(year ? { year } : {}),
      ...(importMode ? { importMode: true } : {}),
    },
    queryOptions: {
      enabled: isEnabled && !!term,
      refetchOnWindowFocus: false,
      staleTime: 10 * 60 * 1000,
      retry: false,
    },
  });

  // A year-filtered empty result gets one yearless search. Without a
  // folder year, retry one controlled title variant. The importer still
  // requires exact title/year identity before automatic selection.
  const alternateTerm = year ? term : getImportFallbackTerm(term);
  const shouldRetry = Boolean(
    importMode &&
      alternateTerm &&
      isEnabled &&
      primary.isFetched &&
      !primary.isFetching &&
      !primary.error &&
      !primary.data?.length
  );
  const fallback = useApiQuery<Movie[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/lookup/title',
    queryParams: {
      term: alternateTerm,
      ...(importMode ? { importMode: true } : {}),
    },
    queryOptions: {
      enabled: shouldRetry,
      refetchOnWindowFocus: false,
      staleTime: 10 * 60 * 1000,
      retry: false,
    },
  });

  return {
    ...primary,
    isFetching: primary.isFetching || (shouldRetry && fallback.isFetching),
    isFetched: primary.isFetched && (!shouldRetry || fallback.isFetched),
    error: primary.error ?? (shouldRetry ? fallback.error : null),
    data:
      shouldRetry && fallback.isFetched ? fallback.data ?? [] : primary.data,
  };
};

export const useAddMovie = (onAdded?: (movie: Movie) => void) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<Movie, Movie>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie',
    method: 'POST',
    mutationOptions: {
      onSuccess: (newMovie) => {
        queryClient.setQueryData<Movie[]>(
          movieApiQueryKey('/movie'),
          (oldMovies = []) =>
            addOrUpdateQueryClientItem(oldMovies, newMovie, 'id')
        );
        onAdded?.(newMovie);
      },
    },
  });

  return {
    addMovie: mutate,
    isAdding: isPending,
    addError: error,
  };
};

export const useImportMovie = (onImported?: (movie: Movie) => void) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<Movie, Movie>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/import',
    method: 'POST',
    mutationOptions: {
      onSuccess: (movie) => {
        queryClient.setQueryData<Movie[]>(
          movieApiQueryKey('/movie'),
          (oldMovies = []) => addOrUpdateQueryClientItem(oldMovies, movie, 'id')
        );
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/rootfolder'),
        });
        onImported?.(movie);
      },
    },
  });

  return {
    importMovie: mutate,
    isImporting: isPending,
    importError: error,
  };
};

export const useUpdateMovieTags = (movieId: number, onUpdated?: () => void) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<Movie, number[]>({
    apiRoot: MOVIE_API_ROOT,
    path: `/movie/${movieId}/tags`,
    method: 'PUT',
    mutationOptions: {
      onSuccess: (movie) => {
        queryClient.setQueryData<Movie[]>(
          movieApiQueryKey('/movie'),
          (oldMovies = []) => addOrUpdateQueryClientItem(oldMovies, movie, 'id')
        );
        onUpdated?.();
      },
    },
  });

  return {
    updateMovieTags: mutate,
    isUpdatingMovieTags: isPending,
    updateMovieTagsError: error,
  };
};

export const useDeleteMovie = (
  movieId: number,
  deleteFiles: boolean,
  onDeleted?: () => void
) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<unknown, void>({
    apiRoot: MOVIE_API_ROOT,
    path: `/movie/${movieId}`,
    queryParams: {
      deleteFiles,
    },
    method: 'DELETE',
    mutationOptions: {
      onSuccess: () => {
        queryClient.setQueryData<Movie[]>(
          movieApiQueryKey('/movie'),
          (oldMovies = []) => oldMovies.filter((movie) => movie.id !== movieId)
        );
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/rootfolder'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/history'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/queue'),
        });
        onDeleted?.();
      },
    },
  });

  return {
    deleteMovie: mutate,
    isDeleting: isPending,
    deleteError: error,
  };
};
