import { useQueryClient } from '@tanstack/react-query';
import { useMemo } from 'react';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import { SortDirection } from 'Helpers/Props/sortDirections';
import { MovieAvailability } from 'Movie/Movie';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import {
  SelectedSchema,
  useProviderSchema,
  useSelectedSchema,
} from 'Settings/useProviderSchema';
import {
  useDeleteProvider,
  useManageProviderSettings,
  useProviderSettings,
} from 'Settings/useProviderSettings';
import Provider from 'typings/Provider';
import { ApiError } from 'Utilities/Fetch/fetchJson';
import clientSideFilterAndSort from 'Utilities/Filter/clientSideFilterAndSort';
import translate from 'Utilities/String/translate';

export interface MovieImportListModel extends Provider {
  enabled: boolean;
  enableAutomaticAdd: boolean;
  searchOnAdd: boolean;
  monitored: boolean;
  minimumAvailability: MovieAvailability;
  qualityProfileId: number;
  rootFolderId: number;
  listType: string;
  listOrder: number;
  minRefreshInterval: string;
  tags: number[];
}

const PATH = '/movie/importlist';

export const useMovieImportLists = () => {
  const result = useProviderSettings<MovieImportListModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  return {
    ...result,
    data: result.data ?? [],
  };
};

export const useMovieImportListsData = () => {
  const { data } = useMovieImportLists();
  return data;
};

const SORT_PREDICATES = {
  name: (item: MovieImportListModel) => item.name.toLowerCase(),
};

export const useSortedMovieImportLists = (
  sortKey: keyof MovieImportListModel = 'name',
  sortDirection: SortDirection = 'ascending'
) => {
  const result = useMovieImportLists();

  const data = useMemo(
    () =>
      clientSideFilterAndSort<
        MovieImportListModel,
        never,
        typeof SORT_PREDICATES
      >(result.data, {
        sortKey,
        sortDirection,
        secondarySortKey: 'name',
        secondarySortDirection: 'ascending',
        sortPredicates: SORT_PREDICATES,
      }).data,
    [result.data, sortDirection, sortKey]
  );

  return {
    ...result,
    data,
  };
};

export const useMovieImportList = (id: number | undefined) => {
  const { data } = useMovieImportLists();

  if (id === undefined) {
    return undefined;
  }

  return data.find((list) => list.id === id);
};

export const useMovieImportListSchema = (enabled = true) => {
  return useProviderSchema<MovieImportListModel>(PATH, enabled, MOVIE_API_ROOT);
};

export const useManageMovieImportList = (
  id: number | undefined,
  selectedSchema: SelectedSchema | undefined,
  defaultRootFolderId: number,
  defaultQualityProfileId: number,
  cloneId?: number
) => {
  const schema = useSelectedSchema<MovieImportListModel>(
    PATH,
    selectedSchema,
    MOVIE_API_ROOT
  );

  const cloneImportList = useMovieImportList(cloneId);

  const defaultProvider = useMemo(() => {
    if (cloneId && cloneImportList) {
      return {
        ...cloneImportList,
        id: 0,
        name: translate('DefaultNameCopiedImportList', {
          name: cloneImportList.name,
        }),
        fields: cloneImportList.fields.map((field) => {
          if (field.privacy === 'apiKey' || field.privacy === 'password') {
            return { ...field, value: '' };
          }

          return { ...field };
        }),
      };
    }

    if (selectedSchema && schema) {
      return {
        ...schema,
        name: schema.implementationName,
        enabled: true,
        enableAutomaticAdd: false,
        searchOnAdd: false,
        monitored: true,
        minimumAvailability: 'released' as MovieAvailability,
        rootFolderId: defaultRootFolderId,
        qualityProfileId: defaultQualityProfileId,
        tags: schema.tags ?? [],
      };
    }

    return {} as MovieImportListModel;
  }, [
    cloneId,
    cloneImportList,
    defaultQualityProfileId,
    defaultRootFolderId,
    schema,
    selectedSchema,
  ]);

  return useManageProviderSettings<MovieImportListModel>(
    id,
    defaultProvider,
    PATH,
    MOVIE_API_ROOT
  );
};

export const useDeleteMovieImportList = (id: number) => {
  const result = useDeleteProvider<MovieImportListModel>(
    id,
    PATH,
    MOVIE_API_ROOT
  );

  return {
    ...result,
    deleteMovieImportList: result.deleteProvider,
  };
};

export const useTestAllMovieImportLists = (
  onSuccess?: () => void,
  onError?: (error: ApiError) => void
) => {
  const { mutate, isPending, error } = useApiMutation<void, void>({
    apiRoot: MOVIE_API_ROOT,
    path: `${PATH}/testall`,
    method: 'POST',
    mutationOptions: {
      onSuccess,
      onError,
    },
  });

  return {
    testAllMovieImportLists: mutate,
    isTestingAllMovieImportLists: isPending,
    testAllError: error,
  };
};

interface MovieImportListBulkPayload {
  ids: number[];
  enabled?: boolean;
  enableAutomaticAdd?: boolean;
  searchOnAdd?: boolean;
  monitored?: boolean;
  minimumAvailability?: MovieAvailability;
  qualityProfileId?: number;
  rootFolderId?: number;
  tags?: number[];
  applyTags?: string;
}

export const useBulkEditMovieImportLists = (onSuccess?: () => void) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    MovieImportListModel[],
    MovieImportListBulkPayload
  >({
    apiRoot: MOVIE_API_ROOT,
    path: `${PATH}/bulk`,
    method: 'PUT',
    mutationOptions: {
      onSuccess: (updated) => {
        queryClient.setQueryData<MovieImportListModel[]>(
          movieApiQueryKey(PATH),
          (old = []) =>
            old.map((item) => {
              const next = updated.find(
                (candidate) => candidate.id === item.id
              );
              return next ? { ...item, ...next } : item;
            })
        );
        onSuccess?.();
      },
    },
  });

  return {
    bulkEditMovieImportLists: mutate,
    isSavingMovieImportLists: isPending,
    bulkEditMovieImportListsError: error,
  };
};

export const useBulkDeleteMovieImportLists = (onSuccess?: () => void) => {
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<void, { ids: number[] }>({
    apiRoot: MOVIE_API_ROOT,
    path: `${PATH}/bulk`,
    method: 'DELETE',
    mutationOptions: {
      onSuccess: (_, variables) => {
        const deleted = new Set(variables.ids);
        queryClient.setQueryData<MovieImportListModel[]>(
          movieApiQueryKey(PATH),
          (old = []) => old.filter((item) => !deleted.has(item.id))
        );
        onSuccess?.();
      },
    },
  });

  return {
    bulkDeleteMovieImportLists: mutate,
    isDeletingMovieImportLists: isPending,
    bulkDeleteMovieImportListsError: error,
  };
};
