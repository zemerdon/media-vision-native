import ModelBase from 'App/ModelBase';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import {
  useDeleteProvider,
  useManageProviderSettings,
  useProviderSettings,
} from 'Settings/useProviderSettings';

export interface MovieReleaseProfileModel extends ModelBase {
  name: string;
  enabled: boolean;
  required: string[];
  ignored: string[];
  indexerId: number;
  tags: number[];
}

const PATH = '/movie/releaseprofile';

const NEW_MOVIE_RELEASE_PROFILE: MovieReleaseProfileModel = {
  id: 0,
  name: '',
  enabled: true,
  required: [],
  ignored: [],
  indexerId: 0,
  tags: [],
};

export const useMovieReleaseProfiles = () => {
  return useProviderSettings<MovieReleaseProfileModel>({
    apiRoot: MOVIE_API_ROOT,
    path: PATH,
  });
};

export const useManageMovieReleaseProfile = (id: number | undefined) => {
  return useManageProviderSettings<MovieReleaseProfileModel>(
    id,
    NEW_MOVIE_RELEASE_PROFILE,
    PATH,
    MOVIE_API_ROOT
  );
};

export const useDeleteMovieReleaseProfile = (id: number) => {
  const result = useDeleteProvider<MovieReleaseProfileModel>(
    id,
    PATH,
    MOVIE_API_ROOT
  );

  return {
    ...result,
    deleteMovieReleaseProfile: result.deleteProvider,
  };
};
