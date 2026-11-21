import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo } from 'react';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { usePendingChangesStore } from 'Helpers/Hooks/usePendingChangesStore';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import selectSettings from 'Utilities/selectSettings';

export interface MovieMetadataConfigModel {
  id: number;
  certificationCountry: string;
}

const PATH = '/config/movie-metadata';

export const useManageMovieMetadataConfig = () => {
  const queryClient = useQueryClient();
  const query = useApiQuery<MovieMetadataConfigModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  const data = useMemo(
    () => (query.data ?? {}) as MovieMetadataConfigModel,
    [query.data]
  );

  const { pendingChanges, setPendingChange, clearPendingChanges } =
    usePendingChangesStore<MovieMetadataConfigModel>({});

  const changedValues = useMemo(() => {
    const changed: Partial<MovieMetadataConfigModel> = {};

    (Object.keys(pendingChanges) as (keyof MovieMetadataConfigModel)[]).forEach(
      (key) => {
        if (data[key] !== pendingChanges[key]) {
          changed[key] = pendingChanges[key] as never;
        }
      }
    );

    return changed;
  }, [data, pendingChanges]);

  const savePath = [PATH, data.id || 0].join('/');

  const {
    mutate: save,
    isPending: isSaving,
    error: saveError,
  } = useApiMutation<unknown, MovieMetadataConfigModel>({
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
    return selectSettings<MovieMetadataConfigModel>(
      data,
      changedValues,
      saveError
    );
  }, [changedValues, data, saveError]);

  const updateSetting = useCallback(
    <K extends keyof MovieMetadataConfigModel>(
      key: K,
      value: MovieMetadataConfigModel[K]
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
