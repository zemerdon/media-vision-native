/* eslint-disable no-nested-ternary, react/jsx-no-bind, no-void -- Existing Movie import row retains its conditional query and inline input handlers. */
import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import CheckInput from 'Components/Form/CheckInput';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Icon from 'Components/Icon';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import LibraryImportSearchInput from 'Components/Table/LibraryImportSearchInput';
import {
  isPermissiveMatchUnverified,
  LibraryImportMatchingMode,
  UNVERIFIED_IMPORT_MATCH_WARNING,
} from 'Components/Table/libraryImportSelection';
import TableRow from 'Components/Table/TableRow';
import useDebounce from 'Helpers/Hooks/useDebounce';
import { icons, kinds } from 'Helpers/Props';
import Movie from 'Movie/Movie';
import { MovieUnmappedFolder } from 'Movie/RootFolder/useMovieRootFolders';
import useExistingMovie, { getMovieIdentityKey } from 'Movie/useExistingMovie';
import {
  useLookupMovieByImdbId,
  useLookupMovieByTitle,
  useMovieImportDecision,
} from 'Movie/useMovies';
import { QualityProfileModel } from 'Settings/Profiles/Quality/useQualityProfiles';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import {
  getMovieImportMatchWarning,
  hasMovieImportYearMismatch,
  linkedMovieImportCandidates,
  movieImportConjunctionSearches,
  parseMovieImportFolder,
  visibleMovieImportCandidates,
} from './movieImportMatching';
import styles from './MovieLibraryImportRow.css';

const MANUAL_SEARCH = '__manual_search__';
const MANUAL_WITHOUT_YEAR = '__manual_without_year__';
const MANUAL_OFFICIAL_TITLE = '__manual_official_title__:';

export interface MovieImportRowState {
  movie?: Movie;
  savedTerm?: string;
  savedManualSearch?: boolean;
  savedManualWithoutYear?: boolean;
  savedResults?: Movie[];
  savedError?: boolean;
  savedReviewReason?: string;
  savedSuggestedIdentity?: string;
  folderEvidence?: string;
  /** Keep both internal policy outcomes for possible future UI restore. */
  firstMovie?: Movie;
  strictMovie?: Movie;
  lookupCompleted?: boolean;
  manualChoice?: boolean;
  selected: boolean;
  monitored: boolean;
  qualityProfileId: number;
}

interface Props {
  folder: MovieUnmappedFolder;
  hidden?: boolean;
  qualityProfiles: readonly QualityProfileModel[];
  state: MovieImportRowState;
  matchingMode: LibraryImportMatchingMode;
  includeShortFilms?: boolean;
  processing: boolean;
  imported: boolean;
  isImporting: boolean;
  onChange: (path: string, changes: Partial<MovieImportRowState>) => void;
  onLookupFinished: (path: string) => void;
  onImport: (paths: string[]) => void;
}

function MovieLibraryImportRow({
  folder,
  hidden,
  qualityProfiles,
  state,
  matchingMode,
  includeShortFilms = true,
  processing,
  imported,
  isImporting,
  onChange,
  onLookupFinished,
  onImport,
}: Props) {
  const initial = useMemo(
    () => parseMovieImportFolder(folder.name),
    [folder.name]
  );
  const [term, setTerm] = useState(state.savedTerm ?? initial.term);
  const [manualSearch, setManualSearch] = useState(
    state.savedManualSearch ??
      (state.savedTerm != null && state.savedTerm !== initial.term)
  );
  const [manualWithoutYear, setManualWithoutYear] = useState(
    Boolean(state.savedManualWithoutYear)
  );
  const folderEvidence = JSON.stringify([folder.name]);
  const lastSelection = useRef({
    movie: state.movie,
    selected: state.selected,
  });
  lastSelection.current = { movie: state.movie, selected: state.selected };
  const settledTerm = useRef('');
  // A user's explicit dropdown choice can override conservative review.
  const manualChoiceRef = useRef(Boolean(state.manualChoice));
  const query = useDebounce(term.trim(), term.trim() ? 300 : 0);
  const parsed = useMemo(() => parseMovieImportFolder(query), [query]);
  // The parsed production year is retained for the initial folder lookup.
  const year = manualSearch
    ? manualWithoutYear
      ? undefined
      : parsed.year
    : initial.year;
  const lookupTerm = manualSearch
    ? manualWithoutYear
      ? query
      : parsed.term
    : initial.term;
  const isImdbId = /^tt\d{7,}$/i.test(lookupTerm);
  const enabled = (processing || manualSearch) && !!lookupTerm && !imported;
  const automatic = !manualSearch && !isImdbId;
  const decision = useMovieImportDecision(
    lookupTerm,
    year,
    enabled && automatic,
    includeShortFilms
  );
  const titleLookup = useLookupMovieByTitle(
    lookupTerm,
    enabled && manualSearch && !isImdbId,
    year,
    true
  );
  const imdbLookup = useLookupMovieByImdbId(lookupTerm, enabled && isImdbId);
  const lookup = automatic ? decision : isImdbId ? imdbLookup : titleLookup;
  const { isFetching, isFetched, error } = lookup;
  const decisionFailed = automatic && decision.data?.status === 'failed';
  const searchResults = useMemo(
    () =>
      automatic
        ? decision.data?.candidates ?? []
        : isImdbId
        ? imdbLookup.data
          ? [imdbLookup.data]
          : []
        : titleLookup.data ?? [],
    [automatic, decision.data, isImdbId, imdbLookup.data, titleLookup.data]
  );
  const rawResults = useMemo(
    () => (!enabled && state.savedResults ? state.savedResults : searchResults),
    [searchResults, enabled, state.savedResults]
  );

  const linkedResults = useMemo(
    () => linkedMovieImportCandidates(rawResults, []),
    [rawResults]
  );
  const verdict = enabled
    ? !error && !decisionFailed && automatic
      ? decision.data?.status === 'confirmed'
        ? decision.data.selected
        : decision.data?.status === 'review'
        ? decision.data.suggested
        : undefined
      : undefined
    : state.savedError
    ? undefined
    : state.strictMovie ?? state.firstMovie;
  const retained = state.manualChoice ? state.movie : verdict;
  const availableResults = useMemo(
    () =>
      visibleMovieImportCandidates(
        lookupTerm,
        year,
        rawResults,
        retained ?? undefined
      ),
    [lookupTerm, year, rawResults, retained]
  );

  useEffect(() => {
    if (
      !enabled ||
      (manualSearch && query !== term.trim()) ||
      isFetching ||
      (!isFetched && !error)
    ) {
      return;
    }

    // Status/reason, selected identity, and candidate evidence all belong
    // to the current request. A failed refetch may retain stale data;
    // never allow it to reselect a cached result.
    const fingerprint = JSON.stringify([
      lookupTerm,
      year,
      matchingMode,
      includeShortFilms,
      folder.name,
      Boolean(error),
      decisionFailed,
      automatic ? decision.data : searchResults,
    ]);

    if (settledTerm.current === fingerprint) {
      return;
    }

    settledTerm.current = fingerprint;
    const strictMatch = automatic
      ? decision.data?.status === 'confirmed'
        ? decision.data.selected ?? undefined
        : undefined
      : isImdbId && searchResults.length === 1
      ? searchResults[0]
      : undefined;
    const previewMatch =
      strictMatch ??
      (automatic && matchingMode === 'all' && decision.data?.status === 'review'
        ? decision.data.suggested ?? undefined
        : undefined);
    const missingValidImdbIdentity =
      !/^tt\d{7,}$/i.test(previewMatch?.imdbId ?? '') &&
      !(
        !strictMatch &&
        (decision.data?.reason === 'independent_provider_disabled' ||
          decision.data?.reason === 'credible_primary_preview' ||
          decision.data?.reason === 'feature_length_preview') &&
        previewMatch?.metadataSource === 'tmdb' &&
        previewMatch.tmdbId > 0 &&
        !previewMatch.imdbId?.trim()
      );
    const chosen =
      error ||
      missingValidImdbIdentity ||
      decisionFailed ||
      !previewMatch ||
      (automatic && !includeShortFilms && !(previewMatch.runtime >= 40)) ||
      (automatic && !!strictMatch && !(strictMatch.tmdbId > 0))
        ? undefined
        : linkedResults.find(
            (candidate) =>
              getMovieIdentityKey(candidate) ===
                getMovieIdentityKey(previewMatch) &&
              candidate.imdbId?.toLowerCase() ===
                previewMatch.imdbId?.toLowerCase() &&
              candidate.tmdbId === previewMatch.tmdbId
          );

    if (!manualChoiceRef.current) {
      onChange(folder.path, {
        movie: chosen,
        selected:
          !!chosen &&
          (getMovieIdentityKey(chosen) ===
          (lastSelection.current.movie &&
            getMovieIdentityKey(lastSelection.current.movie))
            ? lastSelection.current.selected
            : true),
        folderEvidence,
        firstMovie: chosen,
        strictMovie: strictMatch ? chosen : undefined,
        savedTerm: term,
        savedManualSearch: manualSearch,
        savedManualWithoutYear: manualWithoutYear,
        savedResults: [...rawResults],
        savedError: Boolean(error || decisionFailed),
        savedReviewReason: automatic ? decision.data?.reason : undefined,
        savedSuggestedIdentity:
          automatic &&
          !error &&
          !decisionFailed &&
          decision.data?.status === 'review' &&
          decision.data.suggested
            ? getMovieIdentityKey(decision.data.suggested)
            : undefined,
        lookupCompleted: !error && !decisionFailed,
        manualChoice: false,
      });
    }

    onLookupFinished(folder.path);
  }, [
    enabled,
    manualSearch,
    manualWithoutYear,
    query,
    isFetching,
    isFetched,
    error,
    lookupTerm,
    year,
    isImdbId,
    matchingMode,
    includeShortFilms,
    automatic,
    decision.data,
    decisionFailed,
    folder.name,
    folder.path,
    folderEvidence,
    term,
    searchResults,
    linkedResults,
    rawResults,
    onChange,
    onLookupFinished,
  ]);

  const searchRef = useRef<HTMLDivElement>(null);
  const suggestedIdentity =
    automatic && !state.manualChoice
      ? enabled
        ? !error &&
          !decisionFailed &&
          decision.data?.status === 'review' &&
          decision.data.suggested
          ? getMovieIdentityKey(decision.data.suggested)
          : undefined
        : state.savedSuggestedIdentity
      : undefined;
  const hasSuggestion =
    !!suggestedIdentity &&
    availableResults.some(
      (movie) => getMovieIdentityKey(movie) === suggestedIdentity
    );
  const yearMismatch = hasMovieImportYearMismatch(lookupTerm, year, rawResults);
  const officialSearches = useMemo(
    () =>
      availableResults.length
        ? []
        : movieImportConjunctionSearches(lookupTerm, year, rawResults),
    [availableResults.length, lookupTerm, year, rawResults]
  );
  let matchPlaceholder = hasSuggestion
    ? 'Review suggested match — select a movie'
    : 'Review required — select a movie';

  if (
    ((error || decisionFailed) && enabled) ||
    (!enabled && state.savedError)
  ) {
    matchPlaceholder = 'Lookup failed — retry';
  } else if (
    !isFetching &&
    (isFetched || state.lookupCompleted) &&
    !availableResults.length
  ) {
    matchPlaceholder = yearMismatch
      ? 'Matching title found — release year differs'
      : translate('NoMatchFound');
  }

  const conflictingOptionKeys = useMemo(() => {
    const counts = new Map<string, number>();

    for (const movie of availableResults) {
      const key = getMovieIdentityKey(movie);

      if (key) {
        counts.set(key, (counts.get(key) ?? 0) + 1);
      }
    }

    return new Set(
      [...counts].filter(([, count]) => count > 1).map(([key]) => key)
    );
  }, [availableResults]);

  const options = useMemo<SelectInputOption[]>(
    () => [
      {
        key: '',
        value: matchPlaceholder,
        disabled: true,
      },
      ...availableResults.flatMap((movie, index) => {
        const key = getMovieIdentityKey(movie);
        return key
          ? [
              {
                key: conflictingOptionKeys.has(key)
                  ? `conflict:${key}:${index}`
                  : key,
                disabled: conflictingOptionKeys.has(key),
                value: `${
                  (conflictingOptionKeys.has(key)
                    ? 'Conflicting IDs: '
                    : hasSuggestion && key === suggestedIdentity
                    ? 'Suggested: '
                    : '') +
                  movie.title +
                  (movie.year ? ` (${movie.year})` : '') +
                  (movie.imdbRating != null && movie.imdbRating > 0
                    ? ` · IMDb ${movie.imdbRating.toFixed(1)}/10`
                    : '') +
                  (movie.previewActors?.length
                    ? ` · ${movie.previewActors.slice(0, 3).join(', ')}`
                    : '')
                } · ${[
                  movie.tmdbId > 0 && `TMDb: ${movie.tmdbId}`,
                  movie.imdbId && `IMDb: ${movie.imdbId}`,
                  movie.runtime > 0 && `${movie.runtime} min`,
                ]
                  .filter(Boolean)
                  .join(' · ')}`,
              },
            ]
          : [];
      }),
      ...(!state.movie && (state.lookupCompleted || state.savedError)
        ? [
            ...(yearMismatch
              ? [{ key: MANUAL_WITHOUT_YEAR, value: 'Search without year…' }]
              : []),
            ...officialSearches.map((name) => ({
              key: MANUAL_OFFICIAL_TITLE + name,
              value: `Search official title: ${name}…`,
            })),
            { key: MANUAL_SEARCH, value: 'Search manually…' },
          ]
        : []),
    ],
    [
      availableResults,
      conflictingOptionKeys,
      hasSuggestion,
      suggestedIdentity,
      matchPlaceholder,
      yearMismatch,
      officialSearches,
      state.lookupCompleted,
      state.savedError,
      state.movie,
    ]
  );

  const reviewReason = automatic
    ? enabled
      ? decision.data?.reason
      : state.savedReviewReason
    : undefined;
  const matchWarning = useMemo(() => {
    if (isFetching || error || decisionFailed) {
      return undefined;
    }

    const reasons: Record<string, string> = {
      independent_provider_disabled:
        'Standalone Movie lookup — review provider match',
      incomplete_candidate_page:
        'Complete Movie identity evidence unavailable — select manually',
      feature_length_required:
        'Only known feature-length Movies are preselected — select manually',
      competing_identities:
        'Multiple Movie productions match — select manually',
      unknown_year_identity_conflict:
        'A competing Movie has no verified premiere year — select manually',
      independent_identity_unverified:
        'Movie identity could not be independently verified — select manually',
      additional_identity_unverified:
        'Another provider identity remains unresolved — select manually',
      provider_identity_conflict: 'Provider IDs conflict — select manually',
      provider_year_conflict:
        'Provider premiere years conflict — select manually',
      title_mismatch: 'Official Movie title differs — select manually',
      invalid_physical_evidence:
        'Folder title or year is incomplete or invalid — search manually',
      requires_manual_review:
        'Movie identity remains unresolved — select manually',
    };

    if (hasSuggestion) {
      return undefined;
    }

    if (yearMismatch) {
      return 'Matching title found — release year differs';
    }

    if (reviewReason && reasons[reviewReason]) {
      return reasons[reviewReason];
    }

    return automatic && reviewReason === 'verified_canonical_identity'
      ? undefined
      : getMovieImportMatchWarning(folder.name, searchResults);
  }, [
    automatic,
    reviewReason,
    folder.name,
    searchResults,
    isFetching,
    error,
    decisionFailed,
    hasSuggestion,
    yearMismatch,
  ]);
  const selectedIdentity = state.movie
    ? getMovieIdentityKey(state.movie) ?? ''
    : '';
  const isExistingMovie = useExistingMovie(state.movie);
  const matchIsCurrent =
    !!state.movie &&
    !conflictingOptionKeys.has(selectedIdentity) &&
    availableResults.some(
      (movie) =>
        getMovieIdentityKey(movie) === selectedIdentity &&
        movie.imdbId?.toLowerCase() === state.movie?.imdbId?.toLowerCase() &&
        movie.tmdbId === state.movie?.tmdbId
    );
  const eligible =
    matchIsCurrent &&
    !isExistingMovie &&
    !imported &&
    state.qualityProfileId > 0;

  const qualityOptions = useMemo<SelectInputOption[]>(
    () =>
      qualityProfiles.map(({ id, name }) => ({ key: String(id), value: name })),
    [qualityProfiles]
  );

  const handleTerm = useCallback(
    ({ value }: InputChanged<string>, withoutYear = false) => {
      setTerm(value);
      setManualSearch(true);
      setManualWithoutYear(withoutYear);
      settledTerm.current = '';
      manualChoiceRef.current = false;
      onChange(folder.path, {
        movie: undefined,
        selected: false,
        strictMovie: undefined,
        firstMovie: undefined,
        folderEvidence,
        savedTerm: value,
        savedManualSearch: true,
        savedManualWithoutYear: withoutYear,
        savedResults: undefined,
        savedError: false,
        savedReviewReason: undefined,
        savedSuggestedIdentity: undefined,
        lookupCompleted: false,
        manualChoice: false,
      });
    },
    [folder.path, folderEvidence, onChange]
  );

  const handleSelection = useCallback(
    ({ value }: InputChanged<string>) => {
      if (value === MANUAL_WITHOUT_YEAR) {
        handleTerm({ name: 'movieImportSearch', value: lookupTerm }, true);
        return;
      }

      if (value.startsWith(MANUAL_OFFICIAL_TITLE)) {
        const name = value.slice(MANUAL_OFFICIAL_TITLE.length);

        if (year != null && officialSearches.includes(name)) {
          handleTerm({ name: 'movieImportSearch', value: `${name} (${year})` });
        }

        return;
      }

      if (value === MANUAL_SEARCH) {
        const input = searchRef.current?.querySelector('input');
        input?.focus();
        input?.select();
        return;
      }

      manualChoiceRef.current = true;
      const match = availableResults.find(
        (movie) =>
          getMovieIdentityKey(movie) === value &&
          !conflictingOptionKeys.has(value)
      );
      onChange(folder.path, {
        movie: match,
        selected: !!match,
        manualChoice: true,
        folderEvidence,
        savedTerm: term,
        savedManualSearch: manualSearch,
        savedManualWithoutYear: manualWithoutYear,
        savedResults: [...rawResults],
        savedError: false,
      });
    },
    [
      availableResults,
      handleTerm,
      lookupTerm,
      year,
      officialSearches,
      rawResults,
      conflictingOptionKeys,
      folder.path,
      folderEvidence,
      onChange,
      term,
      manualSearch,
      manualWithoutYear,
    ]
  );

  return (
    <TableRow hidden={hidden}>
      <TableRowCell>
        <CheckInput
          name={`select-${folder.path}`}
          ariaLabel={`Select movie ${folder.name}`}
          value={state.selected && eligible}
          isDisabled={!eligible || isImporting}
          onChange={({ value }) =>
            onChange(folder.path, { selected: Boolean(value) })
          }
        />
      </TableRowCell>
      <TableRowCell>
        <span
          className={styles.folderTitle}
          title={folder.relativePath || folder.name}
        >
          {folder.relativePath || folder.name}
        </span>
      </TableRowCell>
      <TableRowCell>
        <div
          ref={searchRef}
          className={styles.searchControl}
          title={error && enabled ? getErrorMessage(error) : term}
        >
          <LibraryImportSearchInput
            className={styles.searchInput}
            name={`movieImportSearch-${folder.path}`}
            value={term}
            onChange={handleTerm}
          />
          <span
            style={{ display: 'flex', flex: '0 0 20px', alignItems: 'center' }}
            role="status"
            aria-label={isFetching && enabled ? 'Processing folder' : undefined}
          >
            {isFetching && enabled ? (
              <LoadingIndicator className={styles.searchSpinner} size={20} />
            ) : null}
          </span>
        </div>
      </TableRowCell>
      <TableRowCell>
        <div
          className={[
            styles.matchControl,
            isExistingMovie ? styles.matchControlExisting : '',
          ].join(' ')}
          title={
            isExistingMovie
              ? translate('AlreadyInYourLibrary')
              : state.movie?.title ?? matchWarning
          }
        >
          {isExistingMovie ? (
            <span
              className={styles.existingStop}
              role="img"
              aria-label={translate('AlreadyInYourLibrary')}
            >
              <Icon name={icons.BLOCKLIST} kind={kinds.DANGER} />
            </span>
          ) : null}
          <SelectInput<string>
            className={[
              styles.matchSelect,
              isExistingMovie ? styles.matchSelectExisting : '',
            ].join(' ')}
            name={`movieImportMatch-${folder.path}`}
            value={matchIsCurrent ? selectedIdentity : ''}
            values={options}
            isDisabled={
              imported ||
              isImporting ||
              (isFetching && enabled) ||
              (manualSearch && query !== term.trim()) ||
              (!availableResults.length &&
                !state.lookupCompleted &&
                !state.savedError)
            }
            hasWarning={Boolean(
              matchWarning || (!matchIsCurrent && availableResults.length)
            )}
            onChange={handleSelection}
          />
          <div className={styles.matchStatus}>
            {!matchIsCurrent && availableResults.length > 0 ? (
              <Icon
                size={12}
                name={icons.INFO}
                kind={kinds.INFO}
                title={
                  hasSuggestion
                    ? 'One exact dated candidate is suggested. Review the alternatives before importing; this is not independently verified.'
                    : 'Automatic matching could not verify a unique identity. Select the correct Movie manually.'
                }
              />
            ) : null}
            {matchingMode === 'all' &&
            !state.manualChoice &&
            isPermissiveMatchUnverified(
              state.movie,
              state.strictMovie,
              getMovieIdentityKey
            ) &&
            matchIsCurrent ? (
              <Icon
                size={12}
                name={icons.INFO}
                kind={kinds.INFO}
                title={UNVERIFIED_IMPORT_MATCH_WARNING}
              />
            ) : null}
            {matchWarning ? (
              <Icon
                size={12}
                name={icons.WARNING}
                kind={kinds.WARNING}
                title={matchWarning}
              />
            ) : null}
          </div>
        </div>
        {matchingMode === 'all' &&
        !state.manualChoice &&
        isPermissiveMatchUnverified(
          state.movie,
          state.strictMovie,
          getMovieIdentityKey
        ) ? (
          <span
            className={styles.compactNotice}
            title={UNVERIFIED_IMPORT_MATCH_WARNING}
          >
            Review unverified suggestion
          </span>
        ) : null}
        {matchWarning ? (
          <span className={styles.compactNotice} title={matchWarning}>
            {matchWarning}
          </span>
        ) : null}
      </TableRowCell>
      <TableRowCell>
        <CheckInput
          name={`movieImportMonitor-${folder.path}`}
          ariaLabel={`Monitor movie ${folder.name}`}
          value={state.monitored}
          isDisabled={imported || isImporting}
          onChange={({ value }) =>
            onChange(folder.path, { monitored: Boolean(value) })
          }
        />
      </TableRowCell>
      <TableRowCell>
        <SelectInput<string>
          className={styles.profileSelect}
          name={`movieImportProfile-${folder.path}`}
          value={String(state.qualityProfileId || '')}
          values={qualityOptions}
          isDisabled={imported || isImporting || !qualityProfiles.length}
          onChange={({ value }) =>
            onChange(folder.path, { qualityProfileId: Number(value) })
          }
        />
      </TableRowCell>
      <TableRowCell>
        <Button
          kind={kinds.PRIMARY}
          isDisabled={!eligible || isImporting}
          onPress={() => onImport([folder.path])}
        >
          {imported ? translate('Imported') : translate('Import')}
        </Button>
      </TableRowCell>
    </TableRow>
  );
}

export default MovieLibraryImportRow;
