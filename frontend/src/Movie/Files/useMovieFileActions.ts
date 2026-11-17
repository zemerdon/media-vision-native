import { useQueryClient } from '@tanstack/react-query';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import Movie from 'Movie/Movie';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';

export interface MovieFile {
  id: number;
  movieId: number;
  relativePath: string;
  path: string;
  size: number;
  dateAdded: string;
  originalFilePath: string;
  sourceTitle: string;
  downloadId: string;
  releaseGroup?: string | null;
  edition?: string | null;
  quality?: {
    quality?: {
      id: number;
      name: string;
    };
    revision?: {
      version: number;
      real: number;
    };
  };
  customFormatIds: number[];
}

const EMPTY_MOVIE_FILES: MovieFile[] = [];

export const useMovieFiles = (movieId: number) => {
  const result = useApiQuery<MovieFile[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/moviefile',
    queryParams: {
      movieId,
    },
    queryOptions: {
      enabled: movieId > 0,
      refetchOnWindowFocus: false,
    },
  });

  return {
    ...result,
    data: result.data ?? EMPTY_MOVIE_FILES,
  };
};

export interface MovieRenamePreview {
  movieId: number;
  movieFileId: number;
  existingPath: string;
  newPath: string;
}

interface RenameMovieRequest {
  movieFileIds: number[];
}

const EMPTY_RENAME_PREVIEWS: MovieRenamePreview[] = [];

export const useRescanMovie = (movieId: number) => {
  const queryClient = useQueryClient();

  const { mutate, mutateAsync, isPending, error } = useApiMutation<Movie, void>({
    apiRoot: MOVIE_API_ROOT,
    path: `/movie/${movieId}/rescan`,
    method: 'POST',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile/rename'),
        });
      },
    },
  });

  return {
    rescanMovie: mutate,
    rescanMovieAsync: mutateAsync,
    isRescanning: isPending,
    rescanError: error,
  };
};

export const useMovieRenamePreview = (
  movieId: number,
  isEnabled: boolean = true
) => {
  const result = useApiQuery<MovieRenamePreview[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/moviefile/rename',
    queryParams: {
      movieId,
    },
    queryOptions: {
      enabled: isEnabled && movieId > 0,
      refetchOnWindowFocus: false,
    },
  });

  return {
    ...result,
    data: result.data ?? EMPTY_RENAME_PREVIEWS,
  };
};

export const useRenameMovieFiles = (
  movieId: number,
  onRenamed?: () => void
) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    unknown,
    RenameMovieRequest
  >({
    apiRoot: MOVIE_API_ROOT,
    path: '/moviefile/rename',
    queryParams: {
      movieId,
    },
    method: 'POST',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile/rename'),
        });
        onRenamed?.();
      },
    },
  });

  return {
    renameMovieFiles: mutate,
    isRenaming: isPending,
    renameError: error,
  };
};

interface UpdateMovieFileEditionRequest {
  edition: string | null;
}

export const useUpdateMovieFileEdition = (
  movieFileId: number,
  onUpdated?: () => void
) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    MovieFile,
    UpdateMovieFileEditionRequest
  >({
    apiRoot: MOVIE_API_ROOT,
    path: `/moviefile/${movieFileId}/edition`,
    method: 'PUT',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile/rename'),
        });
        onUpdated?.();
      },
    },
  });

  return {
    updateMovieFileEdition: mutate,
    isUpdatingMovieFileEdition: isPending,
    updateMovieFileEditionError: error,
  };
};

interface UpdateMovieFileReleaseGroupRequest {
  releaseGroup: string | null;
}

export const useUpdateMovieFileReleaseGroup = (
  movieFileId: number,
  onUpdated?: () => void
) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    MovieFile,
    UpdateMovieFileReleaseGroupRequest
  >({
    apiRoot: MOVIE_API_ROOT,
    path: `/moviefile/${movieFileId}/releasegroup`,
    method: 'PUT',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile/rename'),
        });
        onUpdated?.();
      },
    },
  });

  return {
    updateMovieFileReleaseGroup: mutate,
    isUpdatingMovieFileReleaseGroup: isPending,
    updateMovieFileReleaseGroupError: error,
  };
};

export const useDeleteMovieFile = (
  movieFileId: number,
  onDeleted?: () => void
) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<void, void>({
    apiRoot: MOVIE_API_ROOT,
    path: `/moviefile/${movieFileId}`,
    method: 'DELETE',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/moviefile'),
        });
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey('/movie'),
        });
        onDeleted?.();
      },
    },
  });

  return {
    deleteMovieFile: mutate,
    isDeletingMovieFile: isPending,
    deleteMovieFileError: error,
  };
};
