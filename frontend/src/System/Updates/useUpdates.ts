import useApiQuery from 'Helpers/Hooks/useApiQuery';
import Update from 'typings/Update';

const useUpdates = () => {
  const result = useApiQuery<Update[]>({
    path: '/update',
    queryOptions: {
      // First visit fetches once. Memory cache survives route navigation
      // until browser reload; explicit refetch ignores staleTime.
      staleTime: Infinity,
      gcTime: Infinity,
      refetchOnMount: false,
      refetchOnWindowFocus: false,
      refetchOnReconnect: false,
      refetchInterval: false,
      retry: false,
    },
  });

  return {
    ...result,
    data: result.data ?? [],
  };
};

export default useUpdates;
