import { UndefinedInitialDataOptions, useQuery } from '@tanstack/react-query';
import { useMemo } from 'react';
import fetchJson, {
  ApiError,
  FetchJsonOptions,
} from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';
import getQueryString, { QueryParams } from 'Utilities/Fetch/getQueryString';

export interface QueryOptions<T> extends FetchJsonOptions<unknown> {
  apiRoot?: string;
  queryParams?: QueryParams;
  queryOptions?:
    | Omit<
        UndefinedInitialDataOptions<Readonly<T>, ApiError>,
        'queryKey' | 'queryFn'
      >
    | undefined;
}

const useApiQuery = <T>(options: QueryOptions<T>) => {
  const { queryKey, requestOptions } = useMemo(() => {
    const {
      path,
      apiRoot: apiRootOverride,
      queryOptions,
      queryParams,
      ...otherOptions
    } = options;

    let queryKey = queryParams ? [path, queryParams] : [path];

    if (apiRootOverride) {
      queryKey = queryParams
        ? [apiRootOverride, path, queryParams]
        : [apiRootOverride, path];
    }

    return {
      queryKey,
      requestOptions: {
        ...otherOptions,
        path: getQueryPath(path, apiRootOverride) + getQueryString(queryParams),
        headers: {
          ...options.headers,
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'MediaVision',
        },
      },
    };
  }, [options]);

  return {
    queryKey,
    ...useQuery({
      ...options.queryOptions,
      queryKey,
      queryFn: async ({ signal }) =>
        fetchJson<Readonly<T>, unknown>({ ...requestOptions, signal }),
    }),
  };
};

export default useApiQuery;
