import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo } from 'react';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { usePendingChangesStore } from 'Helpers/Hooks/usePendingChangesStore';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import selectSettings from 'Utilities/selectSettings';

export interface MovieQualityConfigModel {
  id: number;
  downloadPropersAndRepacks: number;
}

const PATH = '/config/movie-quality';

export const useManageMovieQualityConfig = () => {
  const queryClient = useQueryClient();
  const query = useApiQuery<MovieQualityConfigModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  const data = useMemo(
    () => (query.data ?? {}) as MovieQualityConfigModel,
    [query.data]
  );

  const { pendingChanges, setPendingChange, clearPendingChanges } =
    usePendingChangesStore<MovieQualityConfigModel>({});

  const changedValues = useMemo(() => {
    const changed: Partial<MovieQualityConfigModel> = {};

    (Object.keys(pendingChanges) as (keyof MovieQualityConfigModel)[]).forEach(
      (key) => {
        if (data[key] !== pendingChanges[key]) {
          changed[key] = pendingChanges[key] as never;
        }
      }
    );

    return changed;
  }, [data, pendingChanges]);

  const savePath = data.id ? `${PATH}/${data.id}` : `${PATH}/0`;

  const {
    mutate: save,
    isPending: isSaving,
    error: saveError,
  } = useApiMutation<unknown, MovieQualityConfigModel>({
    apiRoot: MOVIE_API_ROOT,
    path: savePath,
    method: 'PUT',
    mutationOptions: {
      onSuccess: (_result, variables) => {
        queryClient.setQueryData(movieApiQueryKey(PATH), variables);
        clearPendingChanges();
      },
    },
  });

  const selected = useMemo(() => {
    return selectSettings<MovieQualityConfigModel>(
      data,
      changedValues,
      saveError
    );
  }, [changedValues, data, saveError]);

  const updateSetting = useCallback(
    <K extends keyof MovieQualityConfigModel>(
      key: K,
      value: MovieQualityConfigModel[K]
    ) => {
      setPendingChange(key, value);
    },
    [setPendingChange]
  );

  const saveSettings = useCallback(() => {
    if (!data.id) {
      return;
    }

    save({
      ...data,
      ...changedValues,
    });
  }, [changedValues, data, save]);

  return {
    ...selected,
    updateSetting,
    saveSettings,
    isFetching: query.isFetching,
    isFetched: query.isFetched,
    isSaving,
    error: query.error,
    saveError,
  };
};
