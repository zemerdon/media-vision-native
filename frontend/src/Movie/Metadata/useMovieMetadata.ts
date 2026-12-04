import { useMemo } from 'react';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import {
  useManageProviderSettings,
  useProviderSettings,
} from 'Settings/useProviderSettings';
import Provider from 'typings/Provider';
import { sortByProp } from 'Utilities/Array/sortByProp';

export interface MovieMetadataModel extends Provider {
  enable: boolean;
}

const PATH = '/movie/metadata';

export const useMovieMetadata = () => {
  const result = useProviderSettings<MovieMetadataModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  return {
    ...result,
    data: result.data ?? [],
  };
};

export const useSortedMovieMetadata = () => {
  const result = useMovieMetadata();

  const data = useMemo(
    () => [...result.data].sort(sortByProp('name')),
    [result.data]
  );

  return {
    ...result,
    data,
  };
};

export const useManageMovieMetadata = (id: number) => {
  return useManageProviderSettings<MovieMetadataModel>(
    id,
    {} as MovieMetadataModel,
    PATH,
    MOVIE_API_ROOT
  );
};
