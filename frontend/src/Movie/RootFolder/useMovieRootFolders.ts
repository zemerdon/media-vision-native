import { useQueryClient } from '@tanstack/react-query';
import ModelBase from 'App/ModelBase';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';

export interface MovieUnmappedFolder {
  name: string;
  path: string;
  relativePath: string;
  mediaFileNameYear?: number | null;
  mediaFileNameTitle?: string | null;
}

export interface MovieRootFolder extends ModelBase {
  id: number;
  path: string;
  accessible: boolean;
  isEmpty: boolean;
  freeSpace?: number;
  totalSpace?: number;
  unmappedFolders: MovieUnmappedFolder[];
}

interface AddMovieRootFolder {
  path: string;
}

const PATH = '/movie/rootfolder';
const DEFAULT_ROOT_FOLDERS: MovieRootFolder[] = [];

export const useMovieRootFolders = () => {
  const result = useApiQuery<MovieRootFolder[]>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
    queryOptions: {
      // Keep import row state and visible controls stable across tab focus.
      refetchOnWindowFocus: false,
    },
  });

  return {
    ...result,
    data: result.data ?? DEFAULT_ROOT_FOLDERS,
  };
};

export const useAddMovieRootFolder = () => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    unknown,
    AddMovieRootFolder
  >({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
    method: 'POST',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey(PATH),
        });
      },
    },
  });

  return {
    addMovieRootFolder: mutate,
    isAdding: isPending,
    addError: error,
  };
};

export const useDeleteMovieRootFolder = (id: number) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<unknown, void>({
    apiRoot: MOVIE_API_ROOT,
    path: `${PATH}/${id}`,
    method: 'DELETE',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({
          queryKey: movieApiQueryKey(PATH),
        });
      },
    },
  });

  return {
    deleteMovieRootFolder: mutate,
    isDeleting: isPending,
    deleteError: error,
  };
};
