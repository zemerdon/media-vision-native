import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo } from 'react';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { usePendingChangesStore } from 'Helpers/Hooks/usePendingChangesStore';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import selectSettings from 'Utilities/selectSettings';

export interface MovieIndexerConfigModel {
  id: number;
  minimumAge: number;
  retention: number;
  maximumSize: number;
  rssSyncInterval: number;
  autoRssGapRecovery: boolean;
  rssGapRecoveryMaxSearches: number;
  rssGapRecoveryCooldownMinutes: number;
  rssGapRecoveryAutoGrab: boolean;
  preferIndexerFlags: boolean;
  availabilityDelay: number;
  allowHardcodedSubs: boolean;
  whitelistedHardcodedSubs: string;
}

const PATH = '/config/movie-indexer';

export const useManageMovieIndexerConfig = () => {
  const queryClient = useQueryClient();
  const query = useApiQuery<MovieIndexerConfigModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  const data = useMemo(
    () => (query.data ?? {}) as MovieIndexerConfigModel,
    [query.data]
  );

  const { pendingChanges, setPendingChange, clearPendingChanges } =
    usePendingChangesStore<MovieIndexerConfigModel>({});

  const changedValues = useMemo(() => {
    const changed: Partial<MovieIndexerConfigModel> = {};

    (Object.keys(pendingChanges) as (keyof MovieIndexerConfigModel)[]).forEach(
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
  } = useApiMutation<unknown, MovieIndexerConfigModel>({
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
    return selectSettings<MovieIndexerConfigModel>(
      data,
      changedValues,
      saveError
    );
  }, [changedValues, data, saveError]);

  const updateSetting = useCallback(
    <K extends keyof MovieIndexerConfigModel>(
      key: K,
      value: MovieIndexerConfigModel[K]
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
