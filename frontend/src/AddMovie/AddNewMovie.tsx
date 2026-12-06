import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { useSearchParams } from 'react-router-dom';
import styles from 'AddSeries/AddNewSeries/AddNewSeries.css';
import Alert from 'Components/Alert';
import TextInput from 'Components/Form/TextInput';
import Icon from 'Components/Icon';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import PageContent from 'Components/Page/PageContent';
import PageContentBody from 'Components/Page/PageContentBody';
import useDebounce from 'Helpers/Hooks/useDebounce';
import { icons, kinds } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import { getMovieIdentityKey } from 'Movie/useExistingMovie';
import {
  useLookupMovieByImdbId,
  useLookupMovieByTitle,
  useMovies,
} from 'Movie/useMovies';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import AddNewMovieSearchResult from './AddNewMovieSearchResult';

const IMDB_ID_PATTERN = /^tt\d{7,}$/i;

function AddNewMovie() {
  const [searchParams] = useSearchParams();
  const initialTerm = searchParams.get('term') ?? '';
  const [term, setTerm] = useState(initialTerm);
  const searchInputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    setTerm(initialTerm);
  }, [initialTerm]);
  const query = useDebounce(term.trim(), term.trim() ? 300 : 0);
  const isImdbId = IMDB_ID_PATTERN.test(query);
  const { data: existingMovies } = useMovies();

  const titleLookup = useLookupMovieByTitle(query, !!query && !isImdbId);
  const imdbLookup = useLookupMovieByImdbId(query, isImdbId);

  const isFetching = titleLookup.isFetching || imdbLookup.isFetching;
  const error = titleLookup.error || imdbLookup.error;

  const data = useMemo<Movie[]>(() => {
    const candidates = imdbLookup.data
      ? [imdbLookup.data]
      : titleLookup.data ?? [];

    const seen = new Set<string>();

    return candidates.filter((movie) => {
      const key = getMovieIdentityKey(movie) ?? `${movie.title}:${movie.year}`;

      if (seen.has(key)) {
        return false;
      }

      seen.add(key);
      return true;
    });
  }, [imdbLookup.data, titleLookup.data]);

  const handleSearchInputChange = useCallback(
    ({ value }: InputChanged<string>) => {
      setTerm(value);
    },
    []
  );

  const handleClearPress = useCallback(() => {
    setTerm('');
    searchInputRef.current?.focus();
  }, []);

  return (
    <PageContent title={translate('AddNewMovie')}>
      <PageContentBody>
        <div className={styles.searchContainer}>
          <div className={styles.searchIconContainer}>
            <Icon name={icons.SEARCH} size={20} />
          </div>

          <TextInput
            ref={searchInputRef}
            className={styles.searchInput}
            name="movieLookup"
            value={term}
            placeholder="eg. The Matrix, tt0133093"
            autoFocus={true}
            onChange={handleSearchInputChange}
          />

          <Button
            className={styles.clearLookupButton}
            onPress={handleClearPress}
          >
            <Icon name={icons.REMOVE} size={20} />
          </Button>
        </div>

        {isFetching ? <LoadingIndicator /> : null}

        {!isFetching && error ? (
          <div className={styles.message}>
            <div className={styles.helpText}>
              {translate('MovieLookupError')}
            </div>
            <Alert kind={kinds.DANGER}>{getErrorMessage(error)}</Alert>
          </div>
        ) : null}

        {!isFetching && !error && data.length ? (
          <div className={styles.searchResults}>
            {data.map((movie) => (
              <AddNewMovieSearchResult
                key={getMovieIdentityKey(movie) ?? movie.title + movie.year}
                movie={movie}
              />
            ))}
          </div>
        ) : null}

        {!isFetching && !error && !data.length && term ? (
          <div className={styles.message}>
            <div className={styles.noResults}>
              {translate('CouldNotFindResults', { term })}
            </div>
            <div>Search by title or IMDb ID, e.g. tt0133093.</div>
          </div>
        ) : null}

        {term ? null : (
          <div className={styles.message}>
            <div className={styles.helpText}>{translate('AddNewMovie')}</div>
            <div>Search by title or IMDb ID, e.g. tt0133093.</div>
          </div>
        )}

        {!term && !existingMovies.length ? (
          <div className={styles.message}>
            <div className={styles.noSeriesText}>
              {translate('NoMoviesHaveBeenAdded')}
            </div>
            <div>
              <Button to="/movies/import" kind={kinds.PRIMARY}>
                {translate('LibraryImport')}
              </Button>
            </div>
          </div>
        ) : null}
      </PageContentBody>
    </PageContent>
  );
}

export default AddNewMovie;
