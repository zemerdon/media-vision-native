import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import Quality from 'Quality/Quality';

export interface MovieQualityProfileStatistics {
  qualityProfileId: number;
  name: string;
  movieCount: number;
  movieFileCount: number;
  sizeOnDisk: number;
}

export interface MovieQualityStatistics {
  quality: Quality;
  movieFileCount: number;
  sizeOnDisk: number;
}

export interface MovieTagStatistics {
  tagId: number;
  label: string;
  movieCount: number;
  movieFileCount: number;
  sizeOnDisk: number;
}

export interface MovieStatistics {
  movieCount: number;
  monitoredMovieCount: number;
  downloadedMovieCount: number;
  missingMovieCount: number;
  movieFileCount: number;
  sizeOnDisk: number;
  qualityProfileStatistics: MovieQualityProfileStatistics[];
  qualityStatistics: MovieQualityStatistics[];
  tagStatistics: MovieTagStatistics[];
}

export const useMovieStatistics = () => {
  return useApiQuery<MovieStatistics>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/statistics',
  });
};
