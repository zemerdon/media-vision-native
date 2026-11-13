import React, { useCallback, useMemo } from 'react';
import { useNavigate } from 'react-router-dom';
import TextTruncate from 'react-text-truncate';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import { icons } from 'Helpers/Props';
import { useMovieOverviewOptions } from 'Movie/movieOptionsStore';
import MoviePoster from 'Movie/MoviePoster';
import MovieTagList from 'Movie/Tags/MovieTagList';
import { useRefreshMovie } from 'Movie/useMovies';
import styles from 'Series/Index/Overview/SeriesIndexOverview.css';
import dimensions from 'Styles/Variables/dimensions';
import fonts from 'Styles/Variables/fonts';
import translate from 'Utilities/String/translate';
import MovieIndexProgressBar from '../ProgressBar/MovieIndexProgressBar';
import MovieIndexPosterSelect from '../Select/MovieIndexPosterSelect';
import useMovieIndexItem from '../useMovieIndexItem';
import MovieIndexOverviewInfo from './MovieIndexOverviewInfo';

const columnPadding = parseInt(dimensions.seriesIndexColumnPadding);
const columnPaddingSmallScreen = parseInt(
  dimensions.seriesIndexColumnPaddingSmallScreen
);
const defaultFontSize = parseInt(fonts.defaultFontSize);
const lineHeight = parseFloat(fonts.lineHeight);
const TITLE_HEIGHT = 42;

interface Props {
  movieId: number;
  sortKey: string;
  posterWidth: number;
  posterHeight: number;
  rowHeight: number;
  isSelectMode: boolean;
  isSmallScreen: boolean;
}

function MovieIndexOverview({
  movieId,
  sortKey,
  posterWidth,
  posterHeight,
  rowHeight,
  isSelectMode,
  isSmallScreen,
}: Props) {
  const { movie, qualityProfile, isDownloading, queueItems } = useMovieIndexItem(movieId);
  const options = useMovieOverviewOptions();
  const { refreshMovie, isRefreshingMovie } = useRefreshMovie(movieId);
  const navigate = useNavigate();
  const executeCommand = useExecuteCommand();
  const isSearching = useCommandExecuting(CommandNames.MovieSearch, {
    movieIds: [movieId],
  });

  const contentHeight = useMemo(() => {
    const padding = isSmallScreen ? columnPaddingSmallScreen : columnPadding;
    return rowHeight - padding;
  }, [isSmallScreen, rowHeight]);

  const overviewHeight = contentHeight - TITLE_HEIGHT;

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

  if (!movie) {
    return null;
  }

  const link = `/movies/${movie.id}`;
  const elementStyle = {
    width: `${posterWidth}px`,
    height: `${posterHeight}px`,
  };
  const overviewText = movie.overview || movie.genres.join(', ');

  return (
    <div>
      <div className={styles.content}>
        <div className={styles.poster}>
          <div className={styles.posterContainer}>
            {isSelectMode ? (
              <MovieIndexPosterSelect movieId={movie.id} />
            ) : null}
            <Link className={styles.link} style={elementStyle} to={link}>
              <MoviePoster
                movie={movie}
                className={styles.poster}
                style={elementStyle}
                size={500}
              />
            </Link>
          </div>

          <MovieIndexProgressBar
            monitored={movie.monitored}
            movieFileCount={movie.movieFileCount}
            isDownloading={isDownloading}
        queueItems={queueItems}
            width={posterWidth}
            detailedProgressBar={options.detailedProgressBar}
            isStandalone={false}
          />
        </div>

        <div className={styles.info} style={{ maxHeight: contentHeight }}>
          <div className={styles.titleRow}>
            <Link className={styles.title} to={link}>
              {movie.title}
            </Link>

            <div className={styles.actions}>
              <SpinnerIconButton
                name={icons.REFRESH}
                title={translate('Refresh')}
                isSpinning={isRefreshingMovie}
                onPress={onRefreshPress}
              />
              {options.showSearchAction ? (
                <SpinnerIconButton
                  name={icons.SEARCH}
                  title={translate('Search')}
                  isSpinning={isSearching}
                  onPress={onSearchPress}
                />
              ) : null}
              <IconButton
                name={icons.EDIT}
                title={translate('Edit')}
                aria-label={translate('Edit')}
                onPress={onEditPress}
              />
            </div>
          </div>

          <div className={styles.details}>
            <div className={styles.overviewContainer}>
              <Link className={styles.overview} to={link}>
                <TextTruncate
                  line={Math.max(
                    Math.floor(overviewHeight / (defaultFontSize * lineHeight)),
                    1
                  )}
                  text={overviewText}
                />
              </Link>

              {options.showTags && movie.tags.length ? (
                <div className={styles.tags}>
                  <MovieTagList tags={movie.tags} />
                </div>
              ) : null}
            </div>

            <MovieIndexOverviewInfo
              height={overviewHeight}
              showMonitored={options.showMonitored}
              showQualityProfile={options.showQualityProfile}
              showYear={options.showYear}
              showAdded={options.showAdded}
              showFileCount={options.showFileCount}
              showPath={options.showPath}
              showSizeOnDisk={options.showSizeOnDisk}
              monitored={movie.monitored}
              qualityProfile={qualityProfile}
              year={movie.year}
              added={movie.added}
              movieFileCount={movie.movieFileCount}
              path={movie.path}
              sizeOnDisk={movie.sizeOnDisk}
              sortKey={sortKey}
            />
          </div>
        </div>
      </div>
    </div>
  );
}

export default MovieIndexOverview;
