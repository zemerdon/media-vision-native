import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo } from 'react';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { usePendingChangesStore } from 'Helpers/Hooks/usePendingChangesStore';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import selectSettings from 'Utilities/selectSettings';

export interface MovieDownloadConfigModel {
  id: number;
  enableCompletedDownloadHandling: boolean;
  copyUsingHardlinks: boolean;
  autoRedownloadFailed: boolean;
  autoRedownloadFailedFromInteractiveSearch: boolean;
}

const PATH = '/config/movie-download';

export const useManageMovieDownloadConfig = () => {
  const queryClient = useQueryClient();
  const query = useApiQuery<MovieDownloadConfigModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  const data = useMemo(
    () => (query.data ?? {}) as MovieDownloadConfigModel,
    [query.data]
  );

  const { pendingChanges, setPendingChange, clearPendingChanges } =
    usePendingChangesStore<MovieDownloadConfigModel>({});

  const changedValues = useMemo(() => {
    const changed: Partial<MovieDownloadConfigModel> = {};

    (Object.keys(pendingChanges) as (keyof MovieDownloadConfigModel)[]).forEach(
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
  } = useApiMutation<unknown, MovieDownloadConfigModel>({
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
    return selectSettings<MovieDownloadConfigModel>(
      data,
      changedValues,
      saveError
    );
  }, [changedValues, data, saveError]);

  const updateSetting = useCallback(
    <K extends keyof MovieDownloadConfigModel>(
      key: K,
      value: MovieDownloadConfigModel[K]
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
