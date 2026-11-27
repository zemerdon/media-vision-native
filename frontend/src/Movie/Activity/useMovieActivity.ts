import { useMutation, useQueryClient } from '@tanstack/react-query';
import QueueRemovalOptions from 'Activity/Queue/QueueRemovalOptions';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import fetchJson from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';
import getQueryString from 'Utilities/Fetch/getQueryString';
import {
  MovieBlocklistItem,
  MovieHistoryItem,
  MovieQueueItem,
} from './MovieActivity';

const EMPTY_QUEUE: MovieQueueItem[] = [];
const EMPTY_HISTORY: MovieHistoryItem[] = [];
const EMPTY_BLOCKLIST: MovieBlocklistItem[] = [];

const getMovieQueueRemovalQuery = (options: QueueRemovalOptions) => {
  return getQueryString({
    removeFromClient: options.removalMethod === 'removeFromClient',
    changeCategory: options.removalMethod === 'changeCategory',
    blocklist: options.blocklistMethod !== 'doNotBlocklist',
    skipRedownload: options.blocklistMethod === 'blocklistOnly',
  });
};

export const useMovieQueue = () => {
  const result = useApiQuery<MovieQueueItem[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/queue',
    queryOptions: {
      refetchInterval: 10000,
    },
  });

  return { ...result, data: result.data ?? EMPTY_QUEUE };
};

export const useMovieHistory = (movieId?: number) => {
  const result = useApiQuery<MovieHistoryItem[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/history',
    queryParams: movieId ? { movieId } : undefined,
  });

  return { ...result, data: result.data ?? EMPTY_HISTORY };
};

export const useMovieBlocklist = () => {
  const result = useApiQuery<MovieBlocklistItem[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/blocklist',
  });

  return { ...result, data: result.data ?? EMPTY_BLOCKLIST };
};

export const useClearMovieHistory = () => {
  const queryClient = useQueryClient();
  const { mutate, isPending, error } = useApiMutation<unknown, void>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/history/clear',
    method: 'DELETE',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/history'),
        });
      },
    },
  });
  return {
    clearHistory: mutate,
    isClearingHistory: isPending,
    clearHistoryError: error,
  };
};

export const useMarkMovieHistoryAsFailed = (id: number) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<unknown, void>({
    apiRoot: MOVIE_API_ROOT,
    path: `/movie/history/failed/${id}`,
    method: 'POST',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/history'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/blocklist'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/queue'),
        });
      },
    },
  });

  return {
    markMovieHistoryAsFailed: mutate,
    isMarkingMovieHistoryAsFailed: isPending,
    markMovieHistoryAsFailedError: error,
  };
};

export const useDeleteMovieBlocklist = (id: number) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<unknown, void>({
    apiRoot: MOVIE_API_ROOT,
    path: `/movie/blocklist/${id}`,
    method: 'DELETE',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie/blocklist'),
        });
      },
    },
  });

  return {
    deleteMovieBlocklist: mutate,
    isDeletingMovieBlocklist: isPending,
    deleteMovieBlocklistError: error,
  };
};

export const useRemoveMovieQueueItem = (id: number) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useMutation<
    unknown,
    Error,
    QueueRemovalOptions
  >({
    mutationFn: async (removalOptions) => {
      return fetchJson<unknown, void>({
        path: getQueryPath(
          `/movie/queue/${id}${getMovieQueueRemovalQuery(removalOptions)}`,
          MOVIE_API_ROOT
        ),
        method: 'DELETE',
        headers: {
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'MediaVision',
        },
      });
    },
    onSuccess: () => {
      queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/movie/queue'),
      });
      queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/movie/history'),
      });
      queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/movie/blocklist'),
      });
    },
  });

  return {
    removeMovieQueueItem: mutate,
    isRemovingMovieQueueItem: isPending,
    removeMovieQueueItemError: error,
  };
};

export const useRemoveMovieQueueItems = () => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useMutation<
    unknown,
    Error,
    { ids: number[]; removalOptions: QueueRemovalOptions }
  >({
    mutationFn: async ({ ids, removalOptions }) => {
      const removalQuery = getMovieQueueRemovalQuery(removalOptions);

      await Promise.all(
        ids.map((id) =>
          fetchJson<unknown, void>({
            path: getQueryPath(
              `/movie/queue/${id}${removalQuery}`,
              MOVIE_API_ROOT
            ),
            method: 'DELETE',
            headers: {
              'X-Api-Key': window.MediaVision.apiKey,
              'X-MediaVision-Client': 'MediaVision',
            },
          })
        )
      );
    },
    onSuccess: () => {
      queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/movie/queue'),
      });
      queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/movie/history'),
      });
      queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/movie/blocklist'),
      });
    },
  });

  return {
    removeMovieQueueItems: mutate,
    isRemovingMovieQueueItems: isPending,
    removeMovieQueueItemsError: error,
  };
};

export const useDeleteMovieBlocklistItems = () => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useMutation<
    unknown,
    Error,
    { ids: number[] }
  >({
    mutationFn: async ({ ids }) => {
      await Promise.all(
        ids.map((id) =>
          fetchJson<unknown, void>({
            path: getQueryPath(`/movie/blocklist/${id}`, MOVIE_API_ROOT),
            method: 'DELETE',
            headers: {
              'X-Api-Key': window.MediaVision.apiKey,
              'X-MediaVision-Client': 'MediaVision',
            },
          })
        )
      );
    },
    onSuccess: () => {
      queryClient.invalidateQueries({
        queryKey: movieApiQueryKey('/movie/blocklist'),
      });
    },
  });

  return {
    deleteMovieBlocklistItems: mutate,
    isDeletingMovieBlocklistItems: isPending,
    deleteMovieBlocklistItemsError: error,
  };
};
