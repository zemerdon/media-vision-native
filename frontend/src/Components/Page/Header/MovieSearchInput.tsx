import { ExtendedKeyboardEvent } from 'mousetrap';
import React, {
  FormEvent,
  KeyboardEvent,
  SyntheticEvent,
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import Autosuggest from 'react-autosuggest';
import { useNavigate } from 'react-router-dom';
import Icon from 'Components/Icon';
import useKeyboardShortcuts from 'Helpers/Hooks/useKeyboardShortcuts';
import { icons } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import MoviePoster from 'Movie/MoviePoster';
import { useMovies } from 'Movie/useMovies';
import translate from 'Utilities/String/translate';
import getMovieLibrarySuggestions from './getMovieLibrarySuggestions';
import styles from './SeriesSearchInput.css';
import resultStyles from './SeriesSearchResult.css';

interface AddNewMovieSuggestion {
  type: 'addNew';
  title: string;
}

type MovieSuggestion = Movie | AddNewMovieSuggestion;

interface MovieSuggestionSection {
  title: string;
  suggestions: MovieSuggestion[];
}

function MovieSearchInput() {
  // This is the real Movies catalogue, independent of Series and metadata
  // lookup. Keep it current while a Movies page is open.
  const { data: movies } = useMovies(true);
  const navigate = useNavigate();
  const { bindShortcut, unbindShortcut } = useKeyboardShortcuts();
  const [value, setValue] = useState('');
  const [query, setQuery] = useState('');
  const autosuggestRef = useRef<Autosuggest>(null);
  const inputRef = useRef<HTMLInputElement>(null);

  const results = useMemo(
    () => getMovieLibrarySuggestions(movies, query),
    [movies, query]
  );

  const groups = useMemo<MovieSuggestionSection[]>(() => {
    if (!query.trim()) {
      return [];
    }

    const sections: MovieSuggestionSection[] = [];

    if (results.length) {
      sections.push({
        title: translate('Movies'),
        suggestions: results,
      });
    }

    sections.push({
      title: translate('AddNewMovie'),
      suggestions: [{ type: 'addNew', title: query }],
    });

    return sections;
  }, [query, results]);

  const reset = useCallback(() => {
    setValue('');
    setQuery('');
  }, []);

  const openMovie = useCallback(
    (movie: Movie) => {
      navigate(`/movies/${movie.id}`);
      inputRef.current?.blur();
      reset();
    },
    [navigate, reset]
  );

  const searchNewMovie = useCallback(
    (term?: string) => {
      navigate(
        `/movies/add?term=${encodeURIComponent((term ?? value).trim())}`
      );
      inputRef.current?.blur();
      reset();
    },
    [navigate, reset, value]
  );

  const handleChange = useCallback(
    (
      _event: FormEvent<HTMLElement>,
      {
        newValue,
        method,
      }: {
        newValue: string;
        method: 'down' | 'up' | 'escape' | 'enter' | 'click' | 'type';
      }
    ) => {
      if (method !== 'down' && method !== 'up') {
        setValue(newValue);
      }
    },
    []
  );

  const handleKeyDown = useCallback(
    (event: KeyboardEvent<HTMLElement>) => {
      if (event.shiftKey || event.altKey || event.ctrlKey) {
        return;
      }

      if (event.key === 'Escape') {
        reset();
        return;
      }

      if ((event.key !== 'Enter' && event.key !== 'Tab') || !value.trim()) {
        return;
      }

      const highlighted = autosuggestRef.current?.state;
      const sectionIndex = highlighted?.highlightedSectionIndex;
      const suggestionIndex = highlighted?.highlightedSuggestionIndex;

      if (results.length && (sectionIndex === 0 || sectionIndex == null)) {
        openMovie(results[suggestionIndex ?? 0] ?? results[0]);
      } else {
        searchNewMovie();
      }
    },
    [openMovie, reset, results, searchNewMovie, value]
  );

  const handleSelected = useCallback(
    (
      _event: SyntheticEvent,
      { suggestion }: { suggestion: MovieSuggestion }
    ) => {
      if ('type' in suggestion) {
        searchNewMovie(suggestion.title);
      } else {
        openMovie(suggestion);
      }
    },
    [openMovie, searchNewMovie]
  );

  const handleFetch = useCallback(({ value }: { value: string }) => {
    setQuery(value);
  }, []);

  const handleClear = useCallback(() => {
    setQuery('');
  }, []);

  const focusInput = useCallback((event: ExtendedKeyboardEvent) => {
    event.preventDefault();
    inputRef.current?.focus();
  }, []);

  const getSectionSuggestions = useCallback(
    (section: MovieSuggestionSection) => section.suggestions,
    []
  );

  const renderSectionTitle = useCallback(
    (section: MovieSuggestionSection) => (
      <div className={styles.sectionTitle}>{section.title}</div>
    ),
    []
  );

  const getSuggestionValue = useCallback(
    (suggestion: MovieSuggestion) => suggestion.title,
    []
  );

  const renderSuggestion = useCallback(
    (suggestion: MovieSuggestion) =>
      'type' in suggestion ? (
        <div className={styles.addNewSeriesSuggestion}>
          {translate('SearchForQuery', { query: value })}
        </div>
      ) : (
        <div className={resultStyles.result}>
          <MoviePoster
            movie={suggestion}
            size={250}
            className={resultStyles.poster}
          />
          <div className={resultStyles.titles}>
            <div className={resultStyles.title}>
              {suggestion.title} ({suggestion.year})
            </div>
          </div>
        </div>
      ),
    [value]
  );

  useEffect(() => {
    bindShortcut('focusSeriesSearchInput', focusInput);

    return () => {
      unbindShortcut('focusSeriesSearchInput');
    };
  }, [bindShortcut, unbindShortcut, focusInput]);

  return (
    <div className={styles.wrapper}>
      <Icon name={icons.SEARCH} />
      <Autosuggest
        ref={autosuggestRef}
        inputProps={{
          ref: inputRef,
          className: styles.input,
          name: 'movieLibrarySearch',
          value,
          placeholder: translate('Search'),
          autoComplete: 'off',
          spellCheck: false,
          onChange: handleChange,
          onKeyDown: handleKeyDown,
          onBlur: reset,
        }}
        theme={{
          container: styles.container,
          containerOpen: styles.containerOpen,
          suggestionsContainer: styles.seriesContainer,
          suggestionsList: styles.list,
          suggestion: styles.listItem,
          suggestionHighlighted: styles.highlighted,
        }}
        multiSection={true}
        focusInputOnSuggestionClick={false}
        suggestions={groups}
        getSectionSuggestions={getSectionSuggestions}
        renderSectionTitle={renderSectionTitle}
        getSuggestionValue={getSuggestionValue}
        renderSuggestion={renderSuggestion}
        onSuggestionSelected={handleSelected}
        onSuggestionsFetchRequested={handleFetch}
        onSuggestionsClearRequested={handleClear}
      />
    </div>
  );
}

export default MovieSearchInput;
