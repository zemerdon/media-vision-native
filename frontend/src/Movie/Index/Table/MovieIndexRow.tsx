import React, { useCallback } from 'react';
import { useNavigate } from 'react-router-dom';
import { useSelect } from 'App/Select/SelectContext';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import IconButton from 'Components/Link/IconButton';
import Link from 'Components/Link/Link';
import SpinnerIconButton from 'Components/Link/SpinnerIconButton';
import RelativeDateCell from 'Components/Table/Cells/RelativeDateCell';
import VirtualTableRowCell from 'Components/Table/Cells/VirtualTableRowCell';
import VirtualTableSelectCell from 'Components/Table/Cells/VirtualTableSelectCell';
import Column from 'Components/Table/Column';
import { icons } from 'Helpers/Props';
import { useMovieTableOptions } from 'Movie/movieOptionsStore';
import MoviePoster from 'Movie/MoviePoster';
import MovieTagList from 'Movie/Tags/MovieTagList';
import { useRefreshMovie } from 'Movie/useMovies';
import { SelectStateInputProps } from 'typings/props';
import formatBytes from 'Utilities/Number/formatBytes';
import translate from 'Utilities/String/translate';
import useMovieIndexItem from '../useMovieIndexItem';
import MovieStatusCell from './MovieStatusCell';
import styles from './MovieIndexRow.css';

interface Props {
  movieId: number;
  columns: Column[];
  isSelectMode: boolean;
}

function MovieIndexRow({ movieId, columns, isSelectMode }: Props) {
  const { movie, qualityProfile, isDownloading } = useMovieIndexItem(movieId);
  const { showPosters, showSearchAction } = useMovieTableOptions();
  const { refreshMovie, isRefreshingMovie } = useRefreshMovie(movieId);
  const { getIsSelected, toggleSelected } = useSelect();
  const navigate = useNavigate();
  const executeCommand = useExecuteCommand();
  const isSearching = useCommandExecuting(CommandNames.MovieSearch, {
    movieIds: [movieId],
  });

  const onSelectedChange = useCallback(
    ({ id, value, shiftKey }: SelectStateInputProps) => {
      toggleSelected({ id, isSelected: value, shiftKey });
    },
    [toggleSelected]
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

  if (!movie) {
    return null;
  }

  return (
    <>
      {isSelectMode ? (
        <VirtualTableSelectCell
          id={movieId}
          isSelected={getIsSelected(movieId)}
          isDisabled={false}
          onSelectedChange={onSelectedChange}
        />
      ) : null}

      {columns.map((column) => {
        const { name, isVisible } = column;

        if (!isVisible) {
          return null;
        }

        if (name === 'status') {
          return (
            <MovieStatusCell
              key={name}
              className={styles.status}
              movieId={movieId}
              monitored={movie.monitored}
              movieFileCount={movie.movieFileCount}
              isDownloading={isDownloading}
              isSelectMode={isSelectMode}
              component={VirtualTableRowCell}
            />
          );
        }

        if (name === 'sortTitle') {
          return (
            <VirtualTableRowCell key={name} className={styles.sortTitle}>
              <div className={styles.posterTitle}>
                {showPosters ? (
                  <Link to={`/movies/${movie.id}`}>
                    <MoviePoster
                      movie={movie}
                      className={styles.posterImage}
                      size={250}
                    />
                  </Link>
                ) : null}
                <Link className={styles.titleLink} to={`/movies/${movie.id}`}>
                  {movie.title}
                </Link>
              </div>
            </VirtualTableRowCell>
          );
        }

        if (name === 'year') {
          return (
            <VirtualTableRowCell key={name} className={styles.year}>
              {movie.year}
            </VirtualTableRowCell>
          );
        }

        if (name === 'qualityProfileId') {
          return (
            <VirtualTableRowCell key={name} className={styles.qualityProfileId}>
              {qualityProfile?.name ?? ''}
            </VirtualTableRowCell>
          );
        }

        if (name === 'added') {
          return (
            <RelativeDateCell
              key={name}
              className={styles.added}
              date={movie.added}
              component={VirtualTableRowCell}
            />
          );
        }

        if (name === 'movieFileCount') {
          return (
            <VirtualTableRowCell key={name} className={styles.movieFileCount}>
              {movie.movieFileCount}
            </VirtualTableRowCell>
          );
        }

        if (name === 'path') {
          return (
            <VirtualTableRowCell key={name} className={styles.path}>
              {movie.path}
            </VirtualTableRowCell>
          );
        }

        if (name === 'sizeOnDisk') {
          return (
            <VirtualTableRowCell key={name} className={styles.sizeOnDisk}>
              {formatBytes(movie.sizeOnDisk)}
            </VirtualTableRowCell>
          );
        }

        if (name === 'genres') {
          const genres = movie.genres.join(', ');
          return (
            <VirtualTableRowCell key={name} className={styles.genres}>
              <span title={genres}>{genres}</span>
            </VirtualTableRowCell>
          );
        }

        if (name === 'tags') {
          return (
            <VirtualTableRowCell key={name} className={styles.tags}>
              <MovieTagList tags={movie.tags} />
            </VirtualTableRowCell>
          );
        }

        if (name === 'actions') {
          return (
            <VirtualTableRowCell key={name} className={styles.actions}>
              <SpinnerIconButton
                name={icons.REFRESH}
                title={translate('Refresh')}
                isSpinning={isRefreshingMovie}
                onPress={onRefreshPress}
              />
              {showSearchAction ? (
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
                onPress={onEditPress}
              />
            </VirtualTableRowCell>
          );
        }

        return null;
      })}
    </>
  );
}

export default MovieIndexRow;
