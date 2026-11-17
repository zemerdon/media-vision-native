import React, { useCallback, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import Label from 'Components/Label';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import { icons } from 'Helpers/Props';
import { useMoviePosterOptions } from 'Movie/movieOptionsStore';
import MoviePoster from 'Movie/MoviePoster';
import MovieTagList from 'Movie/Tags/MovieTagList';
import { useRefreshMovie } from 'Movie/useMovies';
import styles from 'Series/Index/Posters/SeriesIndexPoster.css';
import translate from 'Utilities/String/translate';
import MovieIndexProgressBar from '../ProgressBar/MovieIndexProgressBar';
import MovieIndexPosterSelect from '../Select/MovieIndexPosterSelect';
import useMovieIndexItem from '../useMovieIndexItem';
import MovieIndexPosterInfo from './MovieIndexPosterInfo';

interface Props {
  movieId: number;
  sortKey: string;
  isSelectMode: boolean;
  posterWidth: number;
  posterHeight: number;
}

function MovieIndexPoster({
  movieId,
  sortKey,
  isSelectMode,
  posterWidth,
  posterHeight,
}: Props) {
  const { movie, qualityProfile, isDownloading, queueItems } = useMovieIndexItem(movieId);
  const {
    detailedProgressBar,
    showTitle,
    showMonitored,
    showQualityProfile,
    showTags,
    showSearchAction,
  } = useMoviePosterOptions();
  const { refreshMovie, isRefreshingMovie } = useRefreshMovie(movieId);
  const navigate = useNavigate();
  const executeCommand = useExecuteCommand();
  const isSearching = useCommandExecuting(CommandNames.MovieSearch, {
    movieIds: [movieId],
  });
  const [hasPosterError, setHasPosterError] = useState(false);
  const hasPoster = useMemo(
    () =>
      movie?.images?.some(
        (image) =>
          image.coverType === 'poster' && !!(image.url || image.remoteUrl)
      ) ?? false,
    [movie]
  );

  const onRefreshPress = useCallback(() => {
    refreshMovie();
  }, [refreshMovie]);

  const onSearchPress = useCallback(() => {
    executeCommand({
      name: CommandNames.MovieSearch,
      movieIds: [movieId],
    });
  }, [executeCommand, movieId]);

  const onEditPress = useCallback(() => {
    navigate(`/movies/${movieId}`);
  }, [movieId, navigate]);

  const onPosterLoadError = useCallback(() => {
    setHasPosterError(true);
  }, []);

  const onPosterLoad = useCallback(() => {
    setHasPosterError(false);
  }, []);

  if (!movie) {
    return null;
  }

  const link = `/movies/${movie.id}`;
  const elementStyle = {
    width: `${posterWidth}px`,
    height: `${posterHeight}px`,
  };

  return (
    <div className={styles.content}>
      <div className={styles.posterContainer} title={movie.title}>
        {isSelectMode ? <MovieIndexPosterSelect movieId={movie.id} /> : null}

        <Label className={styles.controls}>
          <SpinnerIconButton
            className={styles.action}
            name={icons.REFRESH}
            title={translate('Refresh')}
            isSpinning={isRefreshingMovie}
            tabIndex={-1}
            onPress={onRefreshPress}
          />

          {showSearchAction ? (
            <SpinnerIconButton
              className={styles.action}
              name={icons.SEARCH}
              title={translate('Search')}
              isSpinning={isSearching}
              tabIndex={-1}
              onPress={onSearchPress}
            />
          ) : null}

          <IconButton
            className={styles.action}
            name={icons.EDIT}
            title={translate('Edit')}
            aria-label={translate('Edit')}
            tabIndex={-1}
            onPress={onEditPress}
          />
        </Label>

        <Link className={styles.link} style={elementStyle} to={link}>
          <MoviePoster
            movie={movie}
            style={elementStyle}
            size={500}
            onError={onPosterLoadError}
            onLoad={onPosterLoad}
          />

          {!hasPoster || hasPosterError ? (
            <div className={styles.overlayTitle}>{movie.title}</div>
          ) : null}
        </Link>
      </div>

      <MovieIndexProgressBar
        monitored={movie.monitored}
        movieFileCount={movie.movieFileCount}
        isDownloading={isDownloading}
        queueItems={queueItems}
        width={posterWidth}
        detailedProgressBar={detailedProgressBar}
        isStandalone={false}
      />

      {showTitle ? (
        <div className={styles.title} title={movie.title}>
          {movie.title}
        </div>
      ) : null}

      {showMonitored ? (
        <div className={styles.title}>
          {movie.monitored ? translate('Monitored') : translate('Unmonitored')}
        </div>
      ) : null}

      {showQualityProfile && qualityProfile?.name ? (
        <div className={styles.title} title={translate('QualityProfile')}>
          {qualityProfile.name}
        </div>
      ) : null}

      {showTags && movie.tags.length ? (
        <div className={styles.tags}>
          <div className={styles.tagsList}>
            <MovieTagList tags={movie.tags} />
          </div>
        </div>
      ) : null}

      <MovieIndexPosterInfo
        year={movie.year}
        added={movie.added}
        movieFileCount={movie.movieFileCount}
        path={movie.path}
        sizeOnDisk={movie.sizeOnDisk}
        qualityProfile={qualityProfile}
        showQualityProfile={showQualityProfile}
        tags={movie.tags}
        showTags={showTags}
        sortKey={sortKey}
      />
    </div>
  );
}

export default MovieIndexPoster;
