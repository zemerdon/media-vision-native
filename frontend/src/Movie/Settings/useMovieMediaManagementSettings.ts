import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo } from 'react';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { usePendingChangesStore } from 'Helpers/Hooks/usePendingChangesStore';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import selectSettings from 'Utilities/selectSettings';

export interface MovieMediaManagementSettingsModel {
  id: number;
  createEmptyMovieFolders: boolean;
  deleteEmptyFolders: boolean;
  autoUnmonitorPreviouslyDownloadedMovies: boolean;
  enableMediaInfo: boolean;
  importExtraFiles: boolean;
  extraFileExtensions: string;
  useScriptImport: boolean;
  scriptImportPath: string;
  skipFreeSpaceCheckWhenImporting: boolean;
  minimumFreeSpaceWhenImporting: number;
  rescanAfterRefresh: string;
  recycleBin: string;
  recycleBinCleanupDays: number;
  setPermissionsLinux: boolean;
  chmodFolder: string;
  chownGroup: string;
}

const PATH = '/config/movie-media-management';

export const useManageMovieMediaManagementSettings = () => {
  const queryClient = useQueryClient();
  const query = useApiQuery<MovieMediaManagementSettingsModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  const data = useMemo(
    () => (query.data ?? {}) as MovieMediaManagementSettingsModel,
    [query.data]
  );

  const { pendingChanges, setPendingChange, clearPendingChanges } =
    usePendingChangesStore<MovieMediaManagementSettingsModel>({});

  const changedValues = useMemo(() => {
    const changed: Partial<MovieMediaManagementSettingsModel> = {};

    (
      Object.keys(pendingChanges) as (keyof MovieMediaManagementSettingsModel)[]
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
  } = useApiMutation<unknown, MovieMediaManagementSettingsModel>({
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
    return selectSettings<MovieMediaManagementSettingsModel>(
      data,
      changedValues,
      saveError
    );
  }, [data, changedValues, saveError]);

  const updateSetting = useCallback(
    <K extends keyof MovieMediaManagementSettingsModel>(
      key: K,
      value: MovieMediaManagementSettingsModel[K]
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
