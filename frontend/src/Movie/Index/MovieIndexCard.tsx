import React, { useCallback } from 'react';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import { icons } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import MoviePoster from 'Movie/MoviePoster';
import { useRefreshMovie } from 'Movie/useMovies';
import { QualityProfileModel } from 'Settings/Profiles/Quality/useQualityProfiles';
import translate from 'Utilities/String/translate';
import styles from './MovieIndexCard.css';

interface MovieIndexCardProps {
  movie: Movie;
  qualityProfiles: readonly QualityProfileModel[];
  onSearchPress: (movie: Movie) => void;
  onRenamePress: (movie: Movie) => void;
  onDeletePress: (movie: Movie) => void;
}

function MovieIndexCard({
  movie,
  qualityProfiles,
  onSearchPress,
  onRenamePress,
  onDeletePress,
}: MovieIndexCardProps) {
  const { refreshMovie, isRefreshingMovie } = useRefreshMovie(movie.id);
  const qualityProfile = qualityProfiles.find(
    (profile) => profile.id === movie.qualityProfileId
  );

  const handleRefreshPress = useCallback(() => {
    refreshMovie();
  }, [refreshMovie]);

  const handleSearchPress = useCallback(() => {
    onSearchPress(movie);
  }, [movie, onSearchPress]);

  const handleRenamePress = useCallback(() => {
    onRenamePress(movie);
  }, [movie, onRenamePress]);

  const handleDeletePress = useCallback(() => {
    onDeletePress(movie);
  }, [movie, onDeletePress]);

  return (
    <div className={styles.card}>
      <div className={styles.posterContainer}>
        <Link className={styles.posterLink} to={`/movies/${movie.id}`}>
          <MoviePoster movie={movie} className={styles.poster} size={500} />
        </Link>

        <div className={styles.controls}>
          <SpinnerIconButton
            className={styles.action}
            name={icons.REFRESH}
            title={translate('Refresh')}
            isSpinning={isRefreshingMovie}
            onPress={handleRefreshPress}
          />
          <IconButton
            className={styles.action}
            name={icons.SEARCH}
            title={translate('Search')}
            onPress={handleSearchPress}
          />
          <IconButton
            className={styles.action}
            name={icons.ORGANIZE}
            title={translate('MovieRenameFiles')}
            onPress={handleRenamePress}
          />
          <IconButton
            className={styles.action}
            name={icons.DELETE}
            title={translate('MovieDelete')}
            onPress={handleDeletePress}
          />
        </div>
      </div>

      <div
        className={
          movie.monitored ? styles.monitoredStatus : styles.unmonitoredStatus
        }
      />

      <Link className={styles.title} to={`/movies/${movie.id}`}>
        {movie.title}
      </Link>

      <div className={styles.info}>
        {movie.year || '-'} · {qualityProfile?.name ?? '-'}
      </div>

      <div className={styles.info}>
        {movie.monitored ? translate('Monitored') : translate('Unmonitored')}
      </div>
    </div>
  );
}

export default MovieIndexCard;
