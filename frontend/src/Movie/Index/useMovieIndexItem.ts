import { useMemo } from 'react';
import { useMovieQueue } from 'Movie/Activity/useMovieActivity';
import { useMovieQualityProfiles } from 'Movie/Quality/useMovieQualityProfiles';
import { useMovies } from 'Movie/useMovies';

function useMovieIndexItem(movieId: number) {
  const { data: movies } = useMovies();
  const { data: qualityProfiles } = useMovieQualityProfiles();
  const { data: queue } = useMovieQueue();

  const movie = useMemo(
    () => movies.find((item) => item.id === movieId),
    [movieId, movies]
  );

  const qualityProfile = useMemo(
    () =>
      movie
        ? qualityProfiles.find(
            (profile) => profile.id === movie.qualityProfileId
          )
        : undefined,
    [movie, qualityProfiles]
  );

  const queueItems = useMemo(
    () => queue.filter((item) => item.movieId === movieId),
    [movieId, queue]
  );

  return {
    movie,
    qualityProfile,
    queueItems,
    isDownloading: queueItems.length > 0,
  };
}

export default useMovieIndexItem;
