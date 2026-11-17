import { keepPreviousData } from '@tanstack/react-query';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import { MovieParseModel } from './MovieParseModel';

function useMovieParse(title: string) {
  const result = useApiQuery<MovieParseModel>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/parse',
    queryParams: { title },
    queryOptions: {
      enabled: title.trim().length > 0,
      placeholderData: keepPreviousData,
    },
  });

  return {
    ...result,
    data: result.data ?? ({} as MovieParseModel),
  };
}

export default useMovieParse;
