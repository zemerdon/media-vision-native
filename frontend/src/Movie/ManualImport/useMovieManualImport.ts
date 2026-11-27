import { useQueryClient } from '@tanstack/react-query';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import Language from 'Language/Language';
import Movie from 'Movie/Movie';
import { MOVIE_API_ROOT, movieApiQueryKey } from 'Movie/movieApi';
import { QualityModel } from 'Quality/Quality';
import QualityDefinitionModel from 'Quality/QualityDefinitionModel';

export interface MovieManualImportRejection {
  reason: number | string;
  message: string;
}

export interface MovieManualImportCustomFormat {
  id: number;
  name: string;
}

export interface MovieManualImportItem {
  id: number;
  path: string;
  relativePath: string;
  folderName?: string | null;
  name: string;
  size: number;
  movie: Movie | null;
  movieFileId?: number | null;
  releaseGroup?: string | null;
  quality: QualityModel;
  languages: Language[];
  edition?: string | null;
  qualityWeight: number;
  downloadId?: string | null;
  customFormats: MovieManualImportCustomFormat[];
  customFormatScore: number;
  indexerFlags: number;
  rejections: MovieManualImportRejection[];
}

const EMPTY_ITEMS: MovieManualImportItem[] = [];
const EMPTY_QUALITY_DEFINITIONS: QualityDefinitionModel[] = [];

export function useMovieManualImport(
  movieId: number | undefined,
  folder: string,
  enabled: boolean
) {
  const query = useApiQuery<MovieManualImportItem[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/manualimport',
    queryParams: {
      ...(movieId && movieId > 0 ? { movieId } : {}),
      folder,
      filterExistingFiles: true,
    },
    queryOptions: {
      enabled: enabled && folder.trim().length > 0,
      refetchOnWindowFocus: false,
    },
  });

  return {
    ...query,
    data: query.data ?? EMPTY_ITEMS,
  };
}

export function useReprocessMovieManualImport() {
  const mutation = useApiMutation<
    MovieManualImportItem[],
    MovieManualImportItem[]
  >({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/manualimport',
    method: 'POST',
  });

  return {
    reprocessMovieManualImport: mutation.mutateAsync,
    isReprocessingMovieManualImport: mutation.isPending,
    reprocessMovieManualImportError: mutation.error,
  };
}

export function useMovieManualImportQualityDefinitions() {
  const query = useApiQuery<QualityDefinitionModel[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/qualitydefinition',
    queryOptions: {
      refetchOnWindowFocus: false,
    },
  });

  return {
    ...query,
    data: query.data ?? EMPTY_QUALITY_DEFINITIONS,
  };
}

export function useInvalidateMovieManualImport() {
  const queryClient = useQueryClient();

  return () => {
    queryClient.invalidateQueries({
      queryKey: movieApiQueryKey('/moviefile'),
    });
    queryClient.invalidateQueries({
      queryKey: movieApiQueryKey('/movie'),
    });
    queryClient.invalidateQueries({
      queryKey: movieApiQueryKey('/movie/manualimport'),
    });
  };
}
