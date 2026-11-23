import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import { QualityProfileModel } from 'Settings/Profiles/Quality/useQualityProfiles';

const PATH = '/movie/qualityprofile';
const DEFAULT_PROFILES: QualityProfileModel[] = [];

export const useMovieQualityProfiles = () => {
  const result = useApiQuery<QualityProfileModel[]>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
    queryOptions: {
      // Keep import row state and visible controls stable across tab focus.
      refetchOnWindowFocus: false,
    },
  });

  return {
    ...result,
    data: result.data ?? DEFAULT_PROFILES,
  };
};
