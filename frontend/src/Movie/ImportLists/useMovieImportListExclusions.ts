import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo } from 'react';
import ModelBase from 'App/ModelBase';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import usePage from 'Helpers/Hooks/usePage';
import { usePendingChangesStore } from 'Helpers/Hooks/usePendingChangesStore';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import clientSideFilterAndSort from 'Utilities/Filter/clientSideFilterAndSort';
import selectSettings from 'Utilities/selectSettings';
import { useMovieImportListExclusionOptions } from './movieImportListExclusionOptionsStore';

export interface MovieImportListExclusion extends ModelBase {
  imdbId: string;
  tmdbId: number;
  title: string;
  year: number;
}

const PATH = '/movie/importlistexclusion';

const NEW_EXCLUSION: Omit<MovieImportListExclusion, 'id'> = {
  imdbId: '',
  tmdbId: 0,
  title: '',
  year: 0,
};

interface BulkMovieImportListExclusionData {
  ids: number[];
}

const SORT_PREDICATES = {
  title: (item: MovieImportListExclusion) => item.title.toLowerCase(),
  imdbId: (item: MovieImportListExclusion) => item.imdbId.toLowerCase(),
};

const useMovieImportListExclusions = () => {
  const query = useApiQuery<MovieImportListExclusion[]>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });
  const { page, goToPage } = usePage('movieImportListExclusion');
  const { pageSize, sortKey, sortDirection } =
    useMovieImportListExclusionOptions();

  const allRecords = useMemo(() => query.data ?? [], [query.data]);

  const sortedRecords = useMemo(
    () =>
      clientSideFilterAndSort<
        MovieImportListExclusion,
        never,
        typeof SORT_PREDICATES
      >(allRecords, {
        sortKey,
        sortDirection,
        secondarySortKey: 'title',
        secondarySortDirection: 'ascending',
        sortPredicates: SORT_PREDICATES,
      }).data,
    [allRecords, sortDirection, sortKey]
  );

  const totalRecords = sortedRecords.length;
  const totalPages = Math.max(Math.ceil(totalRecords / pageSize), 1);
  const safePage = Math.min(page, totalPages);
  const start = (safePage - 1) * pageSize;
  const records = sortedRecords.slice(start, start + pageSize);

  return {
    records,
    totalRecords,
    totalPages,
    page: safePage,
    goToPage,
    refetch: query.refetch,
    isFetching: query.isFetching,
    isFetched: query.isFetched,
    isLoading: query.isLoading,
    error: query.error,
  };
};

export default useMovieImportListExclusions;

interface ManageMovieImportListExclusionOptions {
  id?: number;
  imdbId?: string;
  tmdbId?: number;
  title?: string;
  year?: number;
}

export const useManageMovieImportListExclusion = ({
  id,
  imdbId,
  tmdbId,
  title,
  year,
}: ManageMovieImportListExclusionOptions) => {
  const queryClient = useQueryClient();

  const item = useMemo(
    () =>
      id
        ? {
            imdbId: imdbId ?? '',
            tmdbId: tmdbId ?? 0,
            title: title ?? '',
            year: year ?? 0,
          }
        : NEW_EXCLUSION,
    [id, imdbId, title, tmdbId, year]
  );

  const { pendingChanges, setPendingChange } =
    usePendingChangesStore<MovieImportListExclusion>({});

  const {
    mutate,
    isPending: isSaving,
    error: saveError,
  } = useApiMutation<MovieImportListExclusion, MovieImportListExclusion>({
    apiRoot: MOVIE_API_ROOT,
    path: id ? `${PATH}/${id}` : PATH,
    method: id ? 'PUT' : 'POST',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({ queryKey: movieApiQueryKey(PATH) });
      },
    },
  });

  const { settings, validationErrors, validationWarnings } = useMemo(
    () => selectSettings(item, pendingChanges, saveError),
    [item, pendingChanges, saveError]
  );

  const updateValue = useCallback(
    (name: string, value: unknown) => {
      setPendingChange(name as keyof MovieImportListExclusion, value as never);
    },
    [setPendingChange]
  );

  const save = useCallback(() => {
    const payload = {
      ...item,
      ...pendingChanges,
    } as MovieImportListExclusion;

    if (id) {
      payload.id = id;
    }

    mutate(payload);
  }, [id, item, mutate, pendingChanges]);

  return {
    item: settings,
    isSaving,
    saveError,
    validationErrors,
    validationWarnings,
    updateValue,
    save,
  };
};

export const useDeleteMovieImportListExclusion = (id: number) => {
  const queryClient = useQueryClient();

  const { mutate, isPending } = useApiMutation<unknown, void>({
    apiRoot: MOVIE_API_ROOT,
    path: `${PATH}/${id}`,
    method: 'DELETE',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({ queryKey: movieApiQueryKey(PATH) });
      },
    },
  });

  return {
    deleteMovieImportListExclusion: mutate,
    isDeleting: isPending,
  };
};

export const useDeleteMovieImportListExclusions = () => {
  const queryClient = useQueryClient();

  const { mutate, isPending } = useApiMutation<
    unknown,
    BulkMovieImportListExclusionData
  >({
    apiRoot: MOVIE_API_ROOT,
    path: `${PATH}/bulk`,
    method: 'DELETE',
    mutationOptions: {
      onSuccess: () => {
        queryClient.invalidateQueries({ queryKey: movieApiQueryKey(PATH) });
      },
    },
  });

  return {
    deleteMovieImportListExclusions: mutate,
    isDeleting: isPending,
  };
};
