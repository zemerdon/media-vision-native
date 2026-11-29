import ModelBase from 'App/ModelBase';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { MOVIE_API_ROOT } from 'Movie/movieApi';

export interface MovieTagDetail extends ModelBase {
  label: string;
  movieIds: number[];
  indexerIds: number[];
  downloadClientIds: number[];
  importListIds: number[];
  notificationIds: number[];
  delayProfileIds: number[];
  releaseProfileIds: number[];
  autoTaggingIds: number[];
}

const DEFAULT_DETAILS: MovieTagDetail[] = [];

export function useMovieTagDetails() {
  const result = useApiQuery<MovieTagDetail[]>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/tag/detail',
  });

  return {
    ...result,
    data: result.data ?? DEFAULT_DETAILS,
  };
}

export function useMovieTagDetail(id: number) {
  const { data } = useMovieTagDetails();

  return (
    data.find((detail) => detail.id === id) ?? {
      id,
      label: '',
      movieIds: [],
      indexerIds: [],
      downloadClientIds: [],
      importListIds: [],
      notificationIds: [],
      delayProfileIds: [],
      releaseProfileIds: [],
      autoTaggingIds: [],
    }
  );
}
