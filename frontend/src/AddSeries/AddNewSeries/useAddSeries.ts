import { useQueryClient } from '@tanstack/react-query';
import AddSeries from 'AddSeries/AddSeries';
import { AddSeriesOptions } from 'AddSeries/addSeriesOptionsStore';
import useApiMutation, {
  addOrUpdateQueryClientItem,
} from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import Series from 'Series/Series';
import getImportFallbackTerm from 'Utilities/String/getImportFallbackTerm';

interface AddSeriesPayload
  extends AddSeries,
    Omit<
      AddSeriesOptions,
      'monitor' | 'searchForMissingEpisodes' | 'searchForCutoffUnmetEpisodes'
    > {}

const DEFAULT_SERIES: AddSeries[] = [];

export const useLookupSeries = (
  query: string,
  isEnabled = true,
  importMode = false,
  seasonNumbers: readonly number[] = []
) => {
  const alternativeTerm = importMode ? getImportFallbackTerm(query) : undefined;
  const result = useApiQuery<AddSeries[]>({
    path: '/series/lookup',
    queryParams: {
      term: query,
      ...(importMode ? { importMode: true } : {}),
      ...(importMode && seasonNumbers.length
        ? { seasonNumbers: seasonNumbers.join(',') }
        : {}),
    },
    queryOptions: {
      enabled: isEnabled && !!query,
      // Disable refetch on window focus to prevent refetching when the user switch tabs
      refetchOnWindowFocus: false,
      staleTime: importMode ? 0 : 10 * 60 * 1000,
      retry: false,
    },
  });

  const useAlternative = Boolean(
    importMode &&
      alternativeTerm &&
      isEnabled &&
      result.isFetched &&
      !result.isFetching &&
      !result.error &&
      !result.data?.length
  );

  const alternative = useApiQuery<AddSeries[]>({
    path: '/series/lookup',
    queryParams: {
      term: alternativeTerm,
      importMode: true,
      ...(seasonNumbers.length
        ? { seasonNumbers: seasonNumbers.join(',') }
        : {}),
    },
    queryOptions: {
      enabled: useAlternative,
      refetchOnWindowFocus: false,
      staleTime: 0,
      retry: false,
    },
  });

  return {
    ...result,
    isFetching: result.isFetching || (useAlternative && alternative.isFetching),
    isFetched: result.isFetched && (!useAlternative || alternative.isFetched),
    error: result.error ?? (useAlternative ? alternative.error : null),
    data:
      useAlternative && alternative.isFetched
        ? alternative.data ?? DEFAULT_SERIES
        : result.data ?? DEFAULT_SERIES,
  };
};

// Read-only verification using only Series' independently enabled TVDB
// provider; never alters primary metadata selection or Series ownership.
export const useLookupSeriesIndependent = (term: string, enabled: boolean) =>
  useApiQuery<AddSeries[]>({
    path: '/series/lookup',
    queryParams: { term, importMode: true, independentVerification: true },
    queryOptions: {
      enabled: enabled && !!term,
      refetchOnWindowFocus: false,
      staleTime: 0,
      retry: false,
    },
  });

// Dedicated positive-evidence proof; ordinary title searches and manually
// entered alias searches cannot produce this result.
export const useVerifySeriesDirectoryIdentity = (
  folder: string,
  labels: readonly string[],
  seasons: readonly number[],
  datedSeasonCount: number,
  enabled: boolean
) =>
  useApiQuery<AddSeries[]>({
    path: '/series/lookup/importIdentity',
    queryParams: {
      term: folder,
      labels: [...labels],
      seasonNumbers: seasons.join(','),
      datedSeasonCount,
    },
    queryOptions: {
      enabled,
      refetchOnWindowFocus: false,
      staleTime: 0,
      retry: false,
    },
  });

export const useAddSeries = () => {
  const queryClient = useQueryClient();

  const { isPending, error, mutate } = useApiMutation<Series, AddSeriesPayload>(
    {
      path: '/series',
      method: 'POST',
      mutationOptions: {
        onSuccess: (newSeries) => {
          queryClient.setQueryData<Series[]>(['/series'], (oldSeries = []) =>
            addOrUpdateQueryClientItem(oldSeries, newSeries, 'id')
          );
        },
      },
    }
  );

  return {
    isAdding: isPending,
    addError: error,
    addSeries: mutate,
  };
};
