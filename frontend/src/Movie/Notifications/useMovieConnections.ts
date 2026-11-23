import { useMemo } from 'react';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import {
  SelectedSchema,
  useProviderSchema,
  useSelectedSchema,
} from 'Settings/useProviderSchema';
import {
  useDeleteProvider,
  useManageProviderSettings,
  useProviderSettings,
} from 'Settings/useProviderSettings';
import Provider from 'typings/Provider';
import { sortByProp } from 'Utilities/Array/sortByProp';

export interface MovieNotificationModel extends Provider {
  enable: boolean;
  tags: number[];
  onGrab: boolean;
  onDownload: boolean;
  onUpgrade: boolean;
  onRename: boolean;
  onMovieAdded: boolean;
  onMovieDelete: boolean;
  onMovieFileDelete: boolean;
  onMovieFileDeleteForUpgrade: boolean;
  onHealthIssue: boolean;
  includeHealthWarnings: boolean;
  onHealthRestored: boolean;
  onApplicationUpdate: boolean;
  supportsOnGrab: boolean;
  supportsOnDownload: boolean;
  supportsOnUpgrade: boolean;
  supportsOnRename: boolean;
  supportsOnMovieAdded: boolean;
  supportsOnMovieDelete: boolean;
  supportsOnMovieFileDelete: boolean;
  supportsOnMovieFileDeleteForUpgrade: boolean;
  supportsOnHealthIssue: boolean;
  supportsOnHealthRestored: boolean;
  supportsOnApplicationUpdate: boolean;
}

const PATH = '/movie/connection';

export const useMovieConnections = () => {
  const result = useProviderSettings<MovieNotificationModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });

  return {
    ...result,
    data: result.data ?? [],
  };
};

export const useSortedMovieConnections = () => {
  const result = useMovieConnections();

  const data = useMemo(
    () => [...result.data].sort(sortByProp('name')),
    [result.data]
  );

  return {
    ...result,
    data,
  };
};

export const useMovieConnectionSchema = (enabled = true) => {
  return useProviderSchema<MovieNotificationModel>(
    PATH,
    enabled,
    MOVIE_API_ROOT
  );
};

export const useManageMovieConnection = (
  id: number | undefined,
  selectedSchema?: SelectedSchema
) => {
  const schema = useSelectedSchema<MovieNotificationModel>(
    PATH,
    selectedSchema,
    MOVIE_API_ROOT
  );

  if (selectedSchema && !schema) {
    throw new Error(
      'A selected schema is required to manage a Movie connection'
    );
  }

  return useManageProviderSettings<MovieNotificationModel>(
    id,
    selectedSchema && schema
      ? {
          ...schema,
          name: schema.implementationName || '',
          tags: schema.tags ?? [],
          onGrab: schema.supportsOnGrab || false,
          onDownload: schema.supportsOnDownload || false,
          onUpgrade: schema.supportsOnUpgrade || false,
          onRename: schema.supportsOnRename || false,
          onMovieAdded: schema.supportsOnMovieAdded || false,
          onMovieDelete: schema.supportsOnMovieDelete || false,
          onMovieFileDelete: schema.supportsOnMovieFileDelete || false,
          onMovieFileDeleteForUpgrade:
            schema.supportsOnMovieFileDeleteForUpgrade || false,
          onHealthIssue: false,
          includeHealthWarnings: false,
          onHealthRestored: false,
          onApplicationUpdate: schema.supportsOnApplicationUpdate || false,
        }
      : ({} as MovieNotificationModel),
    PATH,
    MOVIE_API_ROOT
  );
};

export const useDeleteMovieConnection = (id: number) => {
  const result = useDeleteProvider<MovieNotificationModel>(
    id,
    PATH,
    MOVIE_API_ROOT
  );

  return {
    ...result,
    deleteMovieConnection: result.deleteProvider,
  };
};
