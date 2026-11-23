import { useQueryClient } from '@tanstack/react-query';
import { useMemo } from 'react';
import DownloadProtocol from 'DownloadClient/DownloadProtocol';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import { SortDirection } from 'Helpers/Props/sortDirections';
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
import { useIndexerApi } from './IndexerApiContext';

export interface IndexerModel extends Provider {
  enableRss: boolean;
  enableAutomaticSearch: boolean;
  enableInteractiveSearch: boolean;
  supportsRss: boolean;
  supportsSearch: boolean;
  seasonSearchMaximumSingleEpisodeAge: number;
  protocol: DownloadProtocol;
  priority: number;
  downloadClientId: number;
  tags: number[];
}

interface BulkEditIndexersPayload {
  ids: number[];
  [key: string]: unknown;
}

interface BulkDeleteIndexersPayload {
  ids: number[];
}

export const useIndexersWithIds = (ids: number[]) => {
  const allIndexers = useIndexersData();

  return allIndexers.filter((indexer) => ids.includes(indexer.id));
};

export const useIndexer = (id: number | undefined) => {
  const { data } = useIndexers();

  if (id === undefined) {
    return undefined;
  }

  return data.find((indexer) => indexer.id === id);
};

export const useIndexersData = () => {
  const { data } = useIndexers();

  return data;
};

const SORT_PREDICATES = {
  name: (item: IndexerModel) => item.name.toLowerCase(),
  protocol: (item: IndexerModel) =>
    item.protocol === 'usenet' ? 'nzb' : item.protocol,
};

export const useSortedIndexers = (
  sortKey: keyof IndexerModel = 'name',
  sortDirection: SortDirection = 'ascending'
) => {
  const result = useIndexers();

  const sortedData = useMemo(
    () =>
      clientSideFilterAndSort<IndexerModel, never, typeof SORT_PREDICATES>(
        result.data,
        {
          sortKey,
          sortDirection,
          secondarySortKey: 'name',
          secondarySortDirection: 'ascending',
          sortPredicates: SORT_PREDICATES,
        }
      ).data,
    [result.data, sortKey, sortDirection]
  );

  return {
    ...result,
    data: sortedData,
  };
};

export const useIndexers = () => {
  const { path, apiRoot } = useIndexerApi();

  return useProviderSettings<IndexerModel>({
    apiRoot,
    path,
  });
};

export const useManageIndexer = (
  id: number | undefined,
  cloneId: number | undefined,
  selectedSchema?: SelectedSchema
) => {
  const { path, apiRoot } = useIndexerApi();
  const schema = useSelectedSchema<IndexerModel>(path, selectedSchema, apiRoot);
  const cloneIndexer = useIndexer(cloneId);

  if (cloneId && !cloneIndexer) {
    throw new Error(`Indexer with ID ${cloneId} not found`);
  }

  if (selectedSchema && !schema) {
    throw new Error('A selected schema is required to manage metadata');
  }

  const defaultProvider = useMemo(() => {
    if (cloneId && cloneIndexer) {
      const clonedIndexer = {
        ...cloneIndexer,
        id: 0,
        name: translate('DefaultNameCopiedProfile', {
          name: cloneIndexer.name,
        }),
      };

      clonedIndexer.fields = clonedIndexer.fields.map((field) => {
        const newField = { ...field };

        if (newField.privacy === 'apiKey' || newField.privacy === 'password') {
          newField.value = '';
        }

        return newField;
      });

      return clonedIndexer;
    }

    if (selectedSchema && schema) {
      return {
        ...schema,
        name: schema.implementationName,
        enableRss: schema.supportsRss,
        enableAutomaticSearch: schema.supportsSearch,
        enableInteractiveSearch: schema.supportsSearch,
      };
    }

    return {} as IndexerModel;
  }, [cloneId, cloneIndexer, schema, selectedSchema]);

  const manage = useManageProviderSettings<IndexerModel>(
    id,
    defaultProvider,
    path,
    apiRoot
  );

  return manage;
};

export const useDeleteIndexer = (id: number) => {
  const { path, apiRoot } = useIndexerApi();
  const result = useDeleteProvider<IndexerModel>(id, path, apiRoot);

  return {
    ...result,
    deleteIndexer: result.deleteProvider,
  };
};

export const useIndexerSchema = (enabled: boolean = true) => {
  const { path, apiRoot } = useIndexerApi();
  return useProviderSchema<IndexerModel>(path, enabled, apiRoot);
};

export const useTestIndexer = (
  onSuccess?: () => void,
  onError?: (error: ApiError) => void
) => {
  const { path, apiRoot } = useIndexerApi();
  const { mutate, isPending, error } = useApiMutation<void, IndexerModel>({
    apiRoot,
    path: `${path}/test`,
    method: 'POST',
    mutationOptions: {
      onSuccess,
      onError,
    },
  });

  return {
    testIndexer: mutate,
    isTesting: isPending,
    testError: error,
  };
};

export const useTestAllIndexers = (
  onSuccess?: () => void,
  onError?: (error: ApiError) => void
) => {
  const { path, apiRoot } = useIndexerApi();
  const { mutate, isPending, error } = useApiMutation<void, void>({
    apiRoot,
    path: `${path}/testall`,
    method: 'POST',
    mutationOptions: {
      onSuccess,
      onError,
    },
  });

  return {
    testAllIndexers: mutate,
    isTestingAllIndexers: isPending,
    testAllError: error,
  };
};

export const useBulkEditIndexers = (
  onSuccess?: () => void,
  onError?: (error: ApiError) => void
) => {
  const { path, apiRoot } = useIndexerApi();
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    IndexerModel[],
    BulkEditIndexersPayload
  >({
    apiRoot,
    path: `${path}/bulk`,
    method: 'PUT',
    mutationOptions: {
      onSuccess: (updatedIndexers) => {
        const queryKey = apiRoot ? [apiRoot, path] : [path];
        queryClient.setQueryData<IndexerModel[]>(queryKey, (oldIndexers) => {
          if (!oldIndexers) {
            return oldIndexers;
          }

          return oldIndexers.map((indexer) => {
            const updatedIndexer = updatedIndexers.find(
              (updated) => updated.id === indexer.id
            );

            return updatedIndexer ? { ...indexer, ...updatedIndexer } : indexer;
          });
        });
        onSuccess?.();
      },
      onError,
    },
  });

  return {
    bulkEditIndexers: mutate,
    isSaving: isPending,
    bulkError: error,
  };
};

export const useBulkDeleteIndexers = (
  onSuccess?: () => void,
  onError?: (error: ApiError) => void
) => {
  const { path, apiRoot } = useIndexerApi();
  const queryClient = useQueryClient();

  const { mutate, isPending, error } = useApiMutation<
    void,
    BulkDeleteIndexersPayload
  >({
    apiRoot,
    path: `${path}/bulk`,
    method: 'DELETE',
    mutationOptions: {
      onSuccess: (_, variables) => {
        const deletedIds = new Set(variables.ids);

        const queryKey = apiRoot ? [apiRoot, path] : [path];
        queryClient.setQueryData<IndexerModel[]>(queryKey, (oldIndexers) => {
          if (!oldIndexers) {
            return oldIndexers;
          }

          return oldIndexers.filter((indexer) => !deletedIds.has(indexer.id));
        });
        onSuccess?.();
      },
      onError,
    },
  });

  return {
    bulkDeleteIndexers: mutate,
    isDeleting: isPending,
    bulkDeleteError: error,
  };
};
