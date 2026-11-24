/* eslint-disable no-nested-ternary, react/jsx-no-bind, no-void -- Existing Movie import row retains its conditional query and inline input handlers. */
import React, {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import Alert from 'Components/Alert';
import CheckInput from 'Components/Form/CheckInput';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import TextInput from 'Components/Form/TextInput';
import Icon from 'Components/Icon';
import Button from 'Components/Link/Button';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import getLibraryImportDisplaySuggestion from 'Components/Table/getLibraryImportDisplaySuggestion';
import {
  chooseLibraryImportMatch,
  hasBlockingIndependentImportIdentityConflict,
  hasKnownImportPremiereYearContradiction,
  hasUnverifiedImportCandidatePage,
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
  useLookupMovieIndependent,
} from 'Movie/useMovies';
import { QualityProfileModel } from 'Settings/Profiles/Quality/useQualityProfiles';
import { InputChanged } from 'typings/inputs';
import getErrorMessage from 'Utilities/Object/getErrorMessage';
import translate from 'Utilities/String/translate';
import {
  buildMovieImportLookupEvidenceFingerprint,
  diagnoseVerifiedMovieImportMatch,
  getMovieImportMatchWarning,
  hasBlockingMoviePhysicalEvidence,
  hasConflictingMovieImportIdentities,
  parseMovieImportFolder,
  usableIndependentMovieImportResults,
} from './movieImportMatching';
import styles from './MovieLibraryImportRow.css';

export interface MovieImportRowState {
  movie?: Movie;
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
  qualityProfiles: readonly QualityProfileModel[];
  state: MovieImportRowState;
  matchingMode: LibraryImportMatchingMode;
  processing: boolean;
  imported: boolean;
  isImporting: boolean;
  onChange: (path: string, changes: Partial<MovieImportRowState>) => void;
  onLookupFinished: (path: string) => void;
  onImport: (paths: string[]) => void;
}

function MovieLibraryImportRow({
  folder,
  qualityProfiles,
  state,
  matchingMode,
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
  const [term, setTerm] = useState(initial.term);
  const [manualSearch, setManualSearch] = useState(false);
  const settledTerm = useRef('');
  // A user's explicit dropdown choice can override conservative review.
  const manualChoiceRef = useRef(false);
  const query = useDebounce(term.trim(), term.trim() ? 300 : 0);
  const parsed = useMemo(() => parseMovieImportFolder(query), [query]);
  // The parsed production year is retained for the initial folder lookup.
  const year = manualSearch ? parsed.year : initial.year;
  const lookupTerm = manualSearch ? parsed.term : initial.term;
  const isImdbId = /^tt\d{7,}$/i.test(lookupTerm);
  const enabled = (processing || manualSearch) && !!lookupTerm && !imported;
  const titleLookup = useLookupMovieByTitle(
    lookupTerm,
    enabled && !isImdbId,
    year,
    true
  );
  const imdbLookup = useLookupMovieByImdbId(lookupTerm, enabled && isImdbId);
  const isFetching = titleLookup.isFetching || imdbLookup.isFetching;
  const isFetched = isImdbId ? imdbLookup.isFetched : titleLookup.isFetched;
  const error = isImdbId ? imdbLookup.error : titleLookup.error;
  const searchResults = useMemo(
    () =>
      isImdbId
        ? imdbLookup.data
          ? [imdbLookup.data]
          : []
        : titleLookup.data ?? [],
    [isImdbId, imdbLookup.data, titleLookup.data]
  );
  // Never run a second manager's provider. Request independent Movies
  // TMDB evidence only after the primary Movie lookup has settled.
  const verifyEligible =
    enabled && !manualSearch && !isImdbId && !isFetching && isFetched && !error;
  const verification = useLookupMovieIndependent(
    lookupTerm,
    verifyEligible,
    year
  );
  // Retain successfully fetched evidence after processing stops. A disabled
  // verification query does not lose its cache when the queue settles, but
  // an explicit manual title search must not borrow that old evidence.
  const independentEvidenceAllowed =
    !manualSearch && !isImdbId && isFetched && !error;
  const independentResults = usableIndependentMovieImportResults(
    independentEvidenceAllowed,
    !!verification.error,
    verification.data
  );
  const availableResults = useMemo(
    () =>
      searchResults.some((movie) => !!getMovieIdentityKey(movie))
        ? searchResults
        : [...searchResults, ...independentResults],
    [searchResults, independentResults]
  );

  useEffect(() => {
    if (
      !enabled ||
      isFetching ||
      (!isFetched && !error) ||
      (verifyEligible &&
        (verification.isFetching ||
          (!verification.isFetched && !verification.error)))
    ) {
      return;
    }

    const fingerprint = buildMovieImportLookupEvidenceFingerprint({
      term: lookupTerm,
      year,
      matchingMode,
      folderName: folder.name,
      mediaFileNameYear: folder.mediaFileNameYear,
      mediaFileNameTitle: folder.mediaFileNameTitle,
      primaryFailed: !!error,
      independentFailed: !!verification.error,
      primaryCandidates: searchResults,
      independentCandidates: independentResults,
    });

    if (settledTerm.current === fingerprint) {
      return;
    }

    settledTerm.current = fingerprint;
    // Keep the conservative analysis for warnings, even though the
    // initial suggestion now always uses the first usable candidate.
    const verified =
      !error && !isImdbId
        ? diagnoseVerifiedMovieImportMatch(
            folder.name,
            searchResults,
            independentResults,
            folder.mediaFileNameYear,
            folder.mediaFileNameTitle
          )
        : undefined;
    const strictMatch =
      verified?.selected ??
      (!error && isImdbId && searchResults.length === 1
        ? searchResults[0]
        : undefined);
    const hardPhysicalConflict = hasBlockingMoviePhysicalEvidence(
      verified?.reason
    );
    const unknownYearIdentityConflict =
      verified?.reason === 'unknown_year_identity_conflict';
    // A verified preferred IMDb ID does not eliminate a different
    // same-year IMDb production. Both require an explicit manual choice.
    const unresolvedIdentityConflict = hasConflictingMovieImportIdentities(
      folder.name,
      searchResults
    );
    // A saturated primary IMDb search may omit competing identities.
    // The strict diagnostic allows an exact independently corroborated ID,
    // but an unverified full page must never be auto-preselected.
    const hardIncompleteCandidatePage = hasUnverifiedImportCandidatePage(
      verified?.reason
    );
    const independentIdentityConflict =
      hasBlockingIndependentImportIdentityConflict(verified?.reason);
    const suggestion = chooseLibraryImportMatch(
      matchingMode,
      strictMatch,
      searchResults,
      (movie) => !!getMovieIdentityKey(movie),
      independentResults
    );
    const hardPremiereYearConflict = hasKnownImportPremiereYearContradiction(
      initial.year,
      suggestion?.year
    );
    // An exact TMDb title/year with no valid IMDb cross-ID is still a
    // candidate for manual selection, not a proven automatic identity.
    // This is a generic fail-closed safeguard, never a title override.
    const missingValidImdbIdentity = !/^tt\d{7,}$/i.test(
      strictMatch?.imdbId ?? ''
    );
    const chosen =
      error ||
      missingValidImdbIdentity ||
      // Match Everything is a display policy, not permission to adopt an
      // unverified first provider hit. Only the strict independently
      // assessed candidate may be preselected; yearless/loose titles stay
      // manual even when a provider returned exactly one result.
      !strictMatch ||
      unresolvedIdentityConflict ||
      hardPhysicalConflict ||
      unknownYearIdentityConflict ||
      hardIncompleteCandidatePage ||
      independentIdentityConflict ||
      hardPremiereYearConflict
        ? undefined
        : suggestion;

    // Only the next usable manager-owned lookup candidate is preselected.
    // Independent identity evidence stays visible as a warning; the user
    // retains control over any explicit manual dropdown selection.
    if (!manualChoiceRef.current) {
      onChange(folder.path, {
        movie: chosen,
        selected: !!chosen,
        // Keep internal cached mode changes from reviving an unverified
        // first provider result on an offscreen Movie row.
        firstMovie: chosen,

        strictMovie: chosen,
        lookupCompleted: !error,
        manualChoice: false,
      });
    }

    onLookupFinished(folder.path);
  }, [
    enabled,
    isFetching,
    isFetched,
    error,
    lookupTerm,
    year,
    isImdbId,
    matchingMode,
    initial.year,
    folder.name,
    folder.path,
    folder.mediaFileNameYear,
    folder.mediaFileNameTitle,
    searchResults,
    independentResults,
    availableResults,
    onChange,
    onLookupFinished,
    verifyEligible,
    verification.isFetching,
    verification.isFetched,
    verification.error,
    verification.data,
  ]);

  const displaySuggestion = useMemo(
    () =>
      getLibraryImportDisplaySuggestion(
        lookupTerm,
        year,
        availableResults,
        getMovieIdentityKey,
        (candidate) => [candidate.title, candidate.originalTitle],
        (candidate) => candidate.year
      ),
    [lookupTerm, year, availableResults]
  );
  const suggestionLabel = displaySuggestion
    ? `Best guess — ${displaySuggestion.title}${
        displaySuggestion.year ? ` (${displaySuggestion.year})` : ''
      } · review to confirm`
    : '';

  const options = useMemo<SelectInputOption[]>(
    () => [
      { key: '', value: translate('SelectMovieMatch'), disabled: true },
      ...(displaySuggestion
        ? [
            {
              key: '__review_suggestion__',
              value: suggestionLabel,
              disabled: true,
            },
          ]
        : []),
      ...availableResults.flatMap((movie) => {
        const key = getMovieIdentityKey(movie);
        return key
          ? [
              {
                key,
                value: `${
                  movie.title +
                  (movie.year ? ` (${movie.year})` : '') +
                  (movie.imdbRating != null && movie.imdbRating > 0
                    ? ` · IMDb ${movie.imdbRating.toFixed(1)}/10`
                    : '') +
                  (movie.previewActors?.length
                    ? ` · ${movie.previewActors.slice(0, 3).join(', ')}`
                    : '')
                } · ${movie.imdbId || movie.tmdbId}`,
              },
            ]
          : [];
      }),
    ],
    [availableResults, displaySuggestion, suggestionLabel]
  );

  const matchWarning = useMemo(() => {
    if (isFetching || !isFetched || error) {
      return undefined;
    }

    const independent = diagnoseVerifiedMovieImportMatch(
      folder.name,
      searchResults,
      independentResults,
      folder.mediaFileNameYear,
      folder.mediaFileNameTitle
    );
    return independent.reason === 'media_file_title_conflict'
      ? 'Movie filename identifies a different candidate — review manually'
      : independent.reason === 'unknown_year_identity_conflict'
      ? 'Another IMDb movie shares the title but has no confirmed premiere year — choose the correct Movie manually'
      : hasConflictingMovieImportIdentities(folder.name, searchResults)
      ? 'Multiple IMDb productions share the indicated year — select the correct Movie manually'
      : verification.error && independentEvidenceAllowed
      ? 'Independent TMDB verification failed — review before trusting an automatic match'
      : independent.reason === 'incomplete_candidate_page'
      ? 'IMDb search results are incomplete — review Movie identity manually'
      : independent.reason === 'media_file_year_conflict'
      ? 'Folder year and media filename year disagree — review manually'
      : independent.reason === 'independent_identity_conflict'
      ? 'IMDb and TMDB disagree — verify this Movie identity manually'
      : hasKnownImportPremiereYearContradiction(
          initial.year,
          searchResults.find((movie) => !!getMovieIdentityKey(movie))?.year
        ) && !independent.selected
      ? 'Candidate premiere year differs from folder year — choose the correct Movie manually'
      : getMovieImportMatchWarning(folder.name, searchResults);
  }, [
    folder.name,
    folder.mediaFileNameYear,
    folder.mediaFileNameTitle,
    initial.year,
    searchResults,
    isFetching,
    isFetched,
    error,
    independentResults,
    independentEvidenceAllowed,
    verification.error,
  ]);
  const selectedIdentity = state.movie
    ? getMovieIdentityKey(state.movie) ?? ''
    : '';
  const isExistingMovie = useExistingMovie(state.movie);
  const matchIsCurrent =
    !!state.movie &&
    availableResults.some(
      (movie) => getMovieIdentityKey(movie) === selectedIdentity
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
    ({ value }: InputChanged<string>) => {
      setTerm(value);
      setManualSearch(true);
      settledTerm.current = '';
      manualChoiceRef.current = false;
      onChange(folder.path, {
        movie: undefined,
        selected: false,
        strictMovie: undefined,
        firstMovie: undefined,
        lookupCompleted: false,
        manualChoice: false,
      });
    },
    [folder.path, onChange]
  );

  const handleSelection = useCallback(
    ({ value }: InputChanged<string>) => {
      manualChoiceRef.current = true;
      const match = availableResults.find(
        (movie) => getMovieIdentityKey(movie) === value
      );
      onChange(folder.path, {
        movie: match,
        selected: !!match,
        manualChoice: true,
      });
    },
    [availableResults, folder.path, onChange]
  );

  return (
    <TableRow>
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
        <div className={styles.searchControl} title={term}>
          <TextInput
            className={styles.searchInput}
            name={`movieImportSearch-${folder.path}`}
            value={term}
            onChange={handleTerm}
          />
        </div>
        {isFetching && enabled ? <LoadingIndicator size={20} /> : null}
        {error && enabled ? (
          <Alert kind={kinds.DANGER}>{getErrorMessage(error)}</Alert>
        ) : null}
        {!isFetching && isFetched && !error && !availableResults.length ? (
          <Alert kind={kinds.WARNING}>{translate('NoMatchFound')}</Alert>
        ) : null}
      </TableRowCell>
      <TableRowCell>
        <div
          className={styles.matchControl}
          title={state.movie?.title ?? matchWarning}
        >
          <SelectInput<string>
            className={styles.matchSelect}
            name={`movieImportMatch-${folder.path}`}
            value={
              matchIsCurrent
                ? selectedIdentity
                : displaySuggestion
                ? '__review_suggestion__'
                : ''
            }
            values={options}
            isDisabled={imported || !availableResults.length || isImporting}
            hasWarning={Boolean(
              matchWarning || (!state.movie && displaySuggestion)
            )}
            onChange={handleSelection}
          />
          {!matchIsCurrent && displaySuggestion ? (
            <Icon
              name={icons.INFO}
              kind={kinds.INFO}
              title="Best guess only. Open Match and select the actual identity to confirm."
            />
          ) : null}
        </div>
        {isExistingMovie ? (
          <span
            className={styles.compactNotice}
            title={translate('AlreadyInYourLibrary')}
          >
            <Icon name={icons.WARNING} kind={kinds.WARNING} />
            {translate('AlreadyInYourLibrary')}
          </span>
        ) : null}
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
            <Icon name={icons.INFO} kind={kinds.WARNING} />
            Review unverified suggestion
          </span>
        ) : null}
        {matchWarning ? (
          <span className={styles.compactNotice} title={matchWarning}>
            <Icon name={icons.WARNING} kind={kinds.WARNING} />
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
