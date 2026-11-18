import { useState } from 'react';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import { MOVIE_API_ROOT } from 'Movie/movieApi';
import MovieRelease from './MovieRelease';

const EMPTY_RELEASES: MovieRelease[] = [];

export const useMovieReleases = (movieId: number, enabled: boolean) => {
  const result = useApiQuery<MovieRelease[]>({
    apiRoot: MOVIE_API_ROOT,
    path: `/movie/${movieId}/releases`,
    queryOptions: {
      enabled: enabled && movieId > 0,
      refetchOnWindowFocus: false,
    },
  });

  return {
    ...result,
    data: result.data ?? EMPTY_RELEASES,
  };
};

export const useGrabMovieRelease = (movieId: number) => {
  const [grabbedReleaseKeys, setGrabbedReleaseKeys] = useState<Set<string>>(
    () => new Set()
  );

  const markGrabbed = (_data: MovieRelease, release: MovieRelease) => {
    const key = release.indexerId + '-' + release.guid;
    setGrabbedReleaseKeys((current) => {
      const next = new Set(current);
      next.add(key);
      return next;
    });
  };

  const {
    mutate: grabMovieRelease,
    isPending: isGrabbingRegular,
    error: grabErrorRegular,
  } = useApiMutation<MovieRelease, MovieRelease>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/' + movieId + '/grab',
    method: 'POST',
    mutationOptions: { onSuccess: markGrabbed },
  });

  // No confirmation dialog. Server still blocks unsafe identities and
  // failed validation; selected preference rejections alone can be waived.
  const {
    mutate: grabMovieReleaseOverride,
    isPending: isGrabbingOverride,
    error: grabErrorOverride,
  } = useApiMutation<MovieRelease, MovieRelease>({
    apiRoot: MOVIE_API_ROOT,
    path: '/movie/' + movieId + '/grab-override',
    method: 'POST',
    mutationOptions: { onSuccess: markGrabbed },
  });

  return {
    grabMovieRelease,
    grabMovieReleaseOverride,
    isGrabbing: isGrabbingRegular || isGrabbingOverride,
    grabbedReleaseKeys,
    grabError: grabErrorRegular || grabErrorOverride,
  };
};
