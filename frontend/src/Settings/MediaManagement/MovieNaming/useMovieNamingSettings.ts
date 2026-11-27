import { keepPreviousData, useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo } from 'react';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { usePendingChangesStore } from 'Helpers/Hooks/usePendingChangesStore';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import { PendingSection } from 'typings/pending';
import { QueryParams } from 'Utilities/Fetch/getQueryString';
import selectSettings from 'Utilities/selectSettings';

export interface MovieNamingSettingsModel {
  id: number;
  renameMovies: boolean;
  replaceIllegalCharacters: boolean;
  colonReplacementFormat: number;
  customColonReplacementFormat: string;
  standardMovieFormat: string;
  movieFolderFormat: string;
}

const PATH = '/config/movie-naming';
const EXAMPLES_PATH = '/config/movie-naming/examples';

export interface MovieNamingExamples {
  movieExample: string | null;
  movieFolderExample: string | null;
}

export const useMovieNamingExamples = (
  settings: PendingSection<MovieNamingSettingsModel>
) => {
  const queryParams = useMemo<QueryParams>(() => {
    return Object.entries(settings).reduce((acc, [key, value]) => {
      if (typeof value === 'object' && value && 'value' in value) {
        acc[key] = value.value;
      }

      return acc;
    }, {} as QueryParams);
  }, [settings]);

  const { data, error, isFetching } = useApiQuery<MovieNamingExamples>({
    apiRoot: MOVIE_API_ROOT,
    path: EXAMPLES_PATH,
    method: 'GET',
    queryParams,
    queryOptions: {
      placeholderData: keepPreviousData,
    },
  });

  return {
    examples: data,
    isExamplesFetching: isFetching,
    examplesError: error,
  };
};

export const useManageMovieNamingSettings = () => {
  const queryClient = useQueryClient();
  const query = useApiQuery<MovieNamingSettingsModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  const data = useMemo(
    () => (query.data ?? {}) as MovieNamingSettingsModel,
    [query.data]
  );
  const { pendingChanges, setPendingChange, clearPendingChanges } =
    usePendingChangesStore<MovieNamingSettingsModel>({});

  const changedValues = useMemo(() => {
    const changed: Partial<MovieNamingSettingsModel> = {};

    (Object.keys(pendingChanges) as (keyof MovieNamingSettingsModel)[]).forEach(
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
  } = useApiMutation<unknown, MovieNamingSettingsModel>({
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
    return selectSettings<MovieNamingSettingsModel>(
      data,
      changedValues,
      saveError
    );
  }, [data, changedValues, saveError]);

  const updateSetting = useCallback(
    <K extends keyof MovieNamingSettingsModel>(
      key: K,
      value: MovieNamingSettingsModel[K]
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
