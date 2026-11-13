import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo } from 'react';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { usePendingChangesStore } from 'Helpers/Hooks/usePendingChangesStore';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import selectSettings from 'Utilities/selectSettings';

export interface MovieImportListConfigModel {
  id: number;
  cleanLibraryLevel: number;
}

const PATH = '/config/movie-import-list';

export const useManageMovieImportListConfig = () => {
  const queryClient = useQueryClient();
  const query = useApiQuery<MovieImportListConfigModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  const data = useMemo(
    () => (query.data ?? {}) as MovieImportListConfigModel,
    [query.data]
  );

  const { pendingChanges, setPendingChange, clearPendingChanges } =
    usePendingChangesStore<MovieImportListConfigModel>({});

  const changedValues = useMemo(() => {
    const changed: Partial<MovieImportListConfigModel> = {};

    (
      Object.keys(pendingChanges) as (keyof MovieImportListConfigModel)[]
    ).forEach((key) => {
      if (data[key] !== pendingChanges[key]) {
        changed[key] = pendingChanges[key] as never;
      }
    });

    return changed;
  }, [data, pendingChanges]);

  const savePath = data.id ? `${PATH}/${data.id}` : `${PATH}/0`;

  const {
    mutate: save,
    isPending: isSaving,
    error: saveError,
  } = useApiMutation<unknown, MovieImportListConfigModel>({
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
    return selectSettings<MovieImportListConfigModel>(
      data,
      changedValues,
      saveError
    );
  }, [changedValues, data, saveError]);

  const updateSetting = useCallback(
    <K extends keyof MovieImportListConfigModel>(
      key: K,
      value: MovieImportListConfigModel[K]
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
