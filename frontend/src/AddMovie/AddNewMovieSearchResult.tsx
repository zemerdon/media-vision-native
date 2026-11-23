import React, { useCallback, useMemo, useState } from 'react';
import styles from 'AddSeries/AddNewSeries/AddNewSeriesSearchResult.css';
import Icon from 'Components/Icon';
import Label from 'Components/Label';
import Link from 'Components/Link/Link';
import { icons, sizes } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import MoviePoster from 'Movie/MoviePoster';
import { getMovieIdentityKey } from 'Movie/useExistingMovie';
import { useMovies } from 'Movie/useMovies';
import translate from 'Utilities/String/translate';
import AddNewMovieModal from './AddNewMovieModal';

interface Props {
  movie: Movie;
}

function AddNewMovieSearchResult({ movie }: Props) {
  const { data: existingMovies } = useMovies();
  const [isOpen, setIsOpen] = useState(false);

  const existingMovie = useMemo(() => {
    const key = getMovieIdentityKey(movie);
    return existingMovies.find((item) => getMovieIdentityKey(item) === key);
  }, [existingMovies, movie]);

  const handlePress = useCallback(() => {
    setIsOpen(true);
  }, []);

  const handleClose = useCallback(() => {
    setIsOpen(false);
  }, []);

  const handleExternalPress = useCallback((event: React.SyntheticEvent) => {
    event.stopPropagation();
  }, []);

  const linkProps = existingMovie
    ? { to: `/movies/${existingMovie.id}` }
    : { onPress: handlePress };

  return (
    <div className={styles.searchResult}>
      <Link
        className={styles.underlay}
        aria-label={
          existingMovie
            ? movie.title
            : `${translate('AddNewMovie')}: ${movie.title}`
        }
        {...linkProps}
      />

      <div className={styles.overlay}>
        <MoviePoster movie={movie} className={styles.poster} size={250} />

        <div className={styles.content}>
          <div className={styles.titleRow}>
            <div className={styles.titleContainer}>
              <div className={styles.title}>
                {movie.title}
                {movie.year ? (
                  <span className={styles.year}>({movie.year})</span>
                ) : null}
              </div>
            </div>

            <div className={styles.icons}>
              {existingMovie ? (
                <Icon
                  className={styles.alreadyExistsIcon}
                  name={icons.CHECK_CIRCLE}
                  size={36}
                  title={translate('AlreadyInYourLibrary')}
                />
              ) : null}

              <Link
                className={styles.tvdbLink}
                to={`https://www.imdb.com/title/${movie.imdbId}/`}
                aria-label={`IMDb: ${movie.title}`}
                onPress={handleExternalPress}
              >
                <Icon
                  className={styles.tvdbLinkIcon}
                  name={icons.EXTERNAL_LINK}
                  size={28}
                  aria-hidden={true}
                />
              </Link>
            </div>
          </div>

          <div>
            {movie.runtime ? (
              <Label size={sizes.LARGE}>
                {movie.runtime} {translate('Minutes')}
              </Label>
            ) : null}

            {movie.genres.length ? (
              <Label size={sizes.LARGE}>
                <Icon name={icons.GENRE} size={13} />
                <span className={styles.genres}>{movie.genres.join(', ')}</span>
              </Label>
            ) : null}

            <Label size={sizes.LARGE}>
              {movie.metadataSource === 'imdb' ? 'IMDb' : 'TMDB'}
            </Label>
          </div>

          <div className={styles.overview}>{movie.overview}</div>
        </div>
      </div>

      <AddNewMovieModal
        isOpen={isOpen && !existingMovie}
        movie={movie}
        onModalClose={handleClose}
      />
    </div>
  );
}

export default AddNewMovieSearchResult;
