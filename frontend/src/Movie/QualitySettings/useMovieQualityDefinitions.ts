import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo } from 'react';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { usePendingItemsStore } from 'Helpers/Hooks/usePendingItemsStore';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import QualityDefinitionModel from 'Quality/QualityDefinitionModel';

export const MOVIE_QUALITY_DEFINITION_PATH = '/movie/qualitydefinition';

const DEFAULT_QUALITY_DEFINITIONS: QualityDefinitionModel[] = [];

export const useManageMovieQualityDefinitions = () => {
  const queryClient = useQueryClient();
  const query = useApiQuery<QualityDefinitionModel[]>({
    apiRoot: MOVIE_API_ROOT,
    path: MOVIE_QUALITY_DEFINITION_PATH,
  });

  const data = useMemo(
    () => query.data ?? DEFAULT_QUALITY_DEFINITIONS,
    [query.data]
  );

  const {
    setPendingItem,
    clearPendingItems,
    getItemsWithPendingChanges,
    getPendingChangesForSave,
    hasPendingChanges,
  } = usePendingItemsStore<QualityDefinitionModel>();

  const {
    mutate: save,
    isPending: isSaving,
    error: saveError,
  } = useApiMutation<QualityDefinitionModel[], QualityDefinitionModel[]>({
    apiRoot: MOVIE_API_ROOT,
    path: `${MOVIE_QUALITY_DEFINITION_PATH}/update`,
    method: 'PUT',
    mutationOptions: {
      onSuccess: (updatedSettings) => {
        queryClient.setQueryData<QualityDefinitionModel[]>(
          movieApiQueryKey(MOVIE_QUALITY_DEFINITION_PATH),
          updatedSettings
        );
        clearPendingItems();
      },
    },
  });

  const settings = useMemo(() => {
    return {
      items: getItemsWithPendingChanges(data),
      hasPendingChanges,
    };
  }, [data, getItemsWithPendingChanges, hasPendingChanges]);

  const saveQualityDefinitions = useCallback(() => {
    const updatedSettings = getPendingChangesForSave(data);

    if (updatedSettings.length) {
      save(updatedSettings);
    }
  }, [data, getPendingChangesForSave, save]);

  const updateDefinition = useCallback(
    <K extends keyof QualityDefinitionModel>(
      id: number,
      key: K,
      value: QualityDefinitionModel[K]
    ) => {
      const originalItem = data.find((definition) => definition.id === id);
      setPendingItem(id, key, value, originalItem);
    },
    [data, setPendingItem]
  );

  return {
    ...settings,
    updateDefinition,
    saveQualityDefinitions,
    isFetching: query.isFetching,
    isFetched: query.isFetched,
    isSaving,
    error: query.error,
    saveError,
  };
};
