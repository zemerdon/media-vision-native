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
import MovieImportDiscoveryPanel from './MovieImportDiscoveryPanel';
import {
  chooseMovieSelectionPreview,
  getMovieImportMatchWarning,
  hasMovieImportYearMismatch,
  linkedMovieImportCandidates,
  movieImportConjunctionSearches,
  movieImportSubtitleSearches,
  parseMovieImportFolder,
  visibleMovieImportCandidates,
} from './movieImportMatching';
import styles from './MovieLibraryImportRow.css';

const EMPTY_EXISTING_KEYS = new Set<string>();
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
  savedReviewEvidence?: string[];
  savedSuggestedIdentity?: string;
  folderEvidence?: string;
  /** Keep both internal policy outcomes for possible future UI restore. */
  firstMovie?: Movie;
  selectionMovie?: Movie;
  checkedOverride?: boolean;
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
  selectionMode?: boolean;
  existingKeys?: ReadonlySet<string>;
  discoveryDisabled?: boolean;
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
  selectionMode = false,
  existingKeys = EMPTY_EXISTING_KEYS,
  discoveryDisabled = false,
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
    enabled && manualSearch && !isImdbId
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
      manualSearch && !isImdbId
        ? linkedMovieImportCandidates(rawResults, [])
        : visibleMovieImportCandidates(
            lookupTerm,
            year,
            rawResults,
            retained ?? undefined,
            includeShortFilms || manualSearch
          ),
    [
      lookupTerm,
      year,
      rawResults,
      retained,
      includeShortFilms,
      manualSearch,
      isImdbId,
    ]
  );

  useEffect(() => {
    if (!enabled) {
      settledTerm.current = '';
      return;
    }

    if (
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
      selectionMode,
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
          decision.data?.reason === 'feature_length_preview' ||
          decision.data?.reason === 'supplemental_evidence_preview' ||
          decision.data?.reason === 'yearless_identity_preview' ||
          decision.data?.reason === 'original_premiere_preview' ||
          decision.data?.reason === 'original_title_preview') &&
        previewMatch?.metadataSource === 'tmdb' &&
        previewMatch.tmdbId > 0 &&
        !previewMatch.imdbId?.trim()
      );
    // Only a current backend BLUE verdict may establish feature length
    // from the verified secondary provider; never rewrite Movie.runtime.
    const secondaryFeatureEvidence =
      automatic &&
      !strictMatch &&
      decision.data?.status === 'review' &&
      decision.data.reason === 'secondary_runtime_preview' &&
      (decision.data.secondaryRuntimeMinutes ?? 0) >= 40 &&
      previewMatch?.runtime === 0;
    const accuracyMatch =
      error ||
      missingValidImdbIdentity ||
      decisionFailed ||
      !previewMatch ||
      (automatic &&
        !includeShortFilms &&
        !(previewMatch.runtime >= 40) &&
        !secondaryFeatureEvidence) ||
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

    const selectionMatch =
      accuracyMatch ??
      (automatic &&
      !error &&
      !decisionFailed &&
      decision.data?.status === 'review'
        ? chooseMovieSelectionPreview(
            decision.data.reason,
            lookupTerm,
            year,
            rawResults,
            includeShortFilms,
            existingKeys,
            decision.data.selectionPreview
          )
        : undefined);
    const chosen = selectionMode ? selectionMatch : accuracyMatch;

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
        firstMovie: accuracyMatch,
        selectionMovie: selectionMatch,
        strictMovie: strictMatch ? accuracyMatch : undefined,
        savedTerm: term,
        savedManualSearch: manualSearch,
        savedManualWithoutYear: manualWithoutYear,
        savedResults: [...rawResults],
        savedError: Boolean(error || decisionFailed),
        savedReviewReason:
          automatic && !error ? decision.data?.reason : undefined,
        savedReviewEvidence:
          automatic && !error ? decision.data?.reviewEvidence : undefined,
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
    selectionMode,
    existingKeys,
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
        : [
            ...new Set([
              ...movieImportConjunctionSearches(lookupTerm, year, rawResults),
              ...movieImportSubtitleSearches(lookupTerm, year, rawResults),
            ]),
          ].slice(0, 4),
    [availableResults.length, lookupTerm, year, rawResults]
  );
  const duplicateCandidate =
    state.movie ??
    (availableResults.length === 1 ? availableResults[0] : undefined);
  const isExistingMovie = useExistingMovie(duplicateCandidate);
  const blockedReasons: Record<string, string> = {
    provider_identity_conflict: 'Provider IDs conflict',
    provider_year_conflict: 'Provider premiere years conflict',
    unknown_year_identity_conflict: 'Competing Movie year unknown',
    invalid_physical_evidence: 'Invalid folder evidence',
  };
  const currentReason = enabled
    ? decision.data?.reason
    : state.savedReviewReason;
  const lookupFailed = enabled
    ? Boolean(error || decisionFailed)
    : Boolean(state.savedError);
  const blockedReason =
    !isFetching && !imported && !isImporting
      ? isExistingMovie
        ? 'Exists in library'
        : lookupFailed
        ? 'Lookup failed — retry'
        : !state.movie && automatic && !hasSuggestion
        ? blockedReasons[currentReason ?? '']
        : undefined
      : undefined;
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
        selectionMode && !state.manualChoice && state.movie && !state.firstMovie
          ? 'Search limit reached — unverified choice'
          : 'Incomplete Movie search evidence — select manually',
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
      year_mismatch: 'Movie release year differs — verify before selecting',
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

    if (reviewReason && reasons[reviewReason]) {
      return reasons[reviewReason];
    }

    if (yearMismatch) {
      return 'Movie release year differs — verify before selecting';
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
    selectionMode,
    state.manualChoice,
    state.movie,
    state.firstMovie,
  ]);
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
      ? 'Movie release year differs — verify before selecting'
      : translate('NoMatchFound');
  }

  if (matchWarning && !isFetching && !lookupFailed && !state.movie) {
    matchPlaceholder = matchWarning;
  }

  if (blockedReason) {
    matchPlaceholder = blockedReason;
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
                    : isExistingMovie &&
                      state.movie &&
                      key === getMovieIdentityKey(state.movie)
                    ? 'Exists in library — '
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
      isExistingMovie,
    ]
  );

  const reviewTooltip = useMemo(() => {
    if (isFetching) {
      return undefined;
    }

    if ((enabled && error) || (!enabled && state.savedError && !reviewReason)) {
      return 'The lookup request did not return a usable matching decision. Retry processing or search manually.';
    }

    if (state.manualChoice || reviewReason === 'verified_canonical_identity') {
      return matchWarning;
    }

    const explanations: Record<string, string> = {
      incomplete_candidate_page:
        'The candidate evidence is incomplete. A search may have reached its limit, returned invalid records, or failed an identity-cohort consistency check. A single displayed option does not establish uniqueness.',
      competing_identities:
        'More than one production remains a potential match after title and year checks. The blocking records may include candidates not shown in the dropdown.',
      unknown_year_identity_conflict:
        'A competing production has an unknown original release year and could not be reliably ruled out.',
      independent_identity_unverified:
        'The identity could not be corroborated by the required direct provider record or independent provider lookup.',
      additional_identity_unverified:
        'Another provider record could not be reliably linked or excluded.',
      provider_identity_conflict:
        'Provider records disagree about the identity or its metadata. The matcher will not choose between contradictory records.',
      provider_year_conflict:
        'The folder year and provider year evidence do not establish one unambiguous production. A later distribution date is not proof of the original premiere year.',
      feature_length_required:
        'With short films excluded, automatic selection requires a known feature-length runtime of at least 40 minutes. An unknown runtime is not assumed to be a feature.',
      title_mismatch:
        'The folder title does not match an established official title or alias for the candidate.',
      year_mismatch:
        'An official title matches, but the provider year does not match the folder year. Search without year to review the actual provider records.',
      independent_provider_disabled:
        year == null
          ? 'A standalone lookup cannot safely select a dated identity because the folder has no explicit year.'
          : 'Only one Movie metadata provider is configured. The result has not been independently verified.',
      invalid_physical_evidence:
        'The folder title or year is missing or invalid for automatic identity matching.',
      invalid_provider_configuration:
        'The configured primary Movie metadata provider is unavailable or disabled. Check Movie metadata source settings.',
      no_candidates:
        'No credible Movie candidate was returned for the requested title and year. Try an official title or IMDb ID.',
      provider_unavailable:
        'A required provider lookup failed or returned no valid response. Retry; a failed request is not evidence that other productions do not exist.',
      requires_manual_review:
        'The available identity evidence did not satisfy the automatic selection checks.',
      yearless_identity_preview:
        'A unique observed feature identity has a known runtime and catalogue year. No folder year was inferred; verify before importing.',
      feature_episode_preview:
        'A feature-length TMDb Movie and linked IMDb episode agree on identity. Verify this standalone special before importing.',
      feature_length_preview:
        'A feature-length candidate was suggested over known shorts. This is an unverified preview.',
      secondary_runtime_preview:
        'The primary runtime is missing. The independently linked secondary provider supplies a known feature runtime; review before importing.',
      credible_primary_preview:
        'The primary provider supplies a credible title/year identity, but independent verification remains incomplete.',
      original_premiere_preview:
        'The original premiere year is supported by direct provider evidence. The catalogue year is unchanged; verify before importing.',
      original_title_preview:
        'One original title matches the folder exactly. Other productions have distinct original titles; verify the suggestion before importing.',
      supplemental_evidence_preview:
        'Additional provider lookups supported a preview suggestion. This does not establish independently verified identity.',
    };
    const explanation = reviewReason ? explanations[reviewReason] : undefined;
    const evidence = automatic
      ? enabled
        ? decision.data?.reviewEvidence
        : state.savedReviewEvidence
      : undefined;
    const exactTitleCandidates =
      reviewReason === 'feature_length_required' ||
      reviewReason === 'year_mismatch' ||
      yearMismatch
        ? visibleMovieImportCandidates(lookupTerm, undefined, rawResults)
            .slice(0, 6)
            .map(
              (movie) =>
                `${movie.title} (${
                  movie.year > 0 ? movie.year : 'year unknown'
                }) · ${
                  movie.runtime > 0 ? `${movie.runtime} min` : 'runtime unknown'
                } · ${
                  movie.tmdbId > 0
                    ? `TMDb ${movie.tmdbId}`
                    : movie.imdbId || 'ID unavailable'
                }`
            )
        : [];
    const detail = [
      hasSuggestion ? 'Suggested match — verify before importing.' : undefined,
      explanation ?? matchWarning,
      ...(evidence ?? []),
      ...exactTitleCandidates,
    ].filter(Boolean);

    return detail.length ? [...new Set(detail)].join('\n') : undefined;
  }, [
    isFetching,
    enabled,
    error,
    state.savedError,
    state.manualChoice,
    state.savedReviewEvidence,
    reviewReason,
    matchWarning,
    automatic,
    decision.data,
    hasSuggestion,
    lookupTerm,
    year,
    rawResults,
    yearMismatch,
  ]);
  const selectedIdentity = state.movie
    ? getMovieIdentityKey(state.movie) ?? ''
    : '';
  const matchIsCurrent =
    !!state.movie &&
    !conflictingOptionKeys.has(selectedIdentity) &&
    availableResults.some(
      (movie) =>
        getMovieIdentityKey(movie) === selectedIdentity &&
        movie.imdbId?.toLowerCase() === state.movie?.imdbId?.toLowerCase() &&
        movie.tmdbId === state.movie?.tmdbId
    );
  // Keep one fixed-width information indicator for all review statuses.
  // Red/amber borders and the specific dropdown review reason remain independent.
  const matchStatusTooltip =
    !matchIsCurrent && availableResults.length > 0
      ? reviewTooltip ??
        (hasSuggestion
          ? 'One exact dated candidate is suggested. Review the alternatives before importing; this is not independently verified.'
          : 'Automatic matching could not verify a unique identity. Select the correct Movie manually.')
      : matchingMode === 'all' &&
        !state.manualChoice &&
        isPermissiveMatchUnverified(
          state.movie,
          state.strictMovie,
          getMovieIdentityKey
        ) &&
        matchIsCurrent
      ? reviewTooltip ?? UNVERIFIED_IMPORT_MATCH_WARNING
      : matchWarning ||
        (reviewTooltip &&
          (decisionFailed ||
            state.savedError ||
            error ||
            (!matchIsCurrent && state.lookupCompleted)))
      ? reviewTooltip ?? matchWarning
      : undefined;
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
        selectionMovie: undefined,
        checkedOverride: undefined,
        folderEvidence,
        savedTerm: value,
        savedManualSearch: true,
        savedManualWithoutYear: withoutYear,
        savedResults: undefined,
        savedError: false,
        savedReviewReason: undefined,
        savedReviewEvidence: undefined,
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
        if (!manualSearch) {
          handleTerm({ name: 'movieImportSearch', value: lookupTerm }, true);
        }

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
        checkedOverride: undefined,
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
      <TableRowCell className={styles.checkboxCell}>
        <CheckInput
          name={`select-${folder.path}`}
          ariaLabel={`Select movie ${folder.name}`}
          value={state.selected && eligible}
          isDisabled={!eligible || isImporting}
          onChange={({ value }) =>
            onChange(folder.path, {
              selected: Boolean(value),
              checkedOverride: Boolean(value),
            })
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
              ? [blockedReason, duplicateCandidate?.title, reviewTooltip]
                  .filter(Boolean)
                  .join('\n') || translate('AlreadyInYourLibrary')
              : reviewTooltip ??
                blockedReason ??
                state.movie?.title ??
                matchWarning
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
              blockedReason ? styles.matchBlocked : '',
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
              !blockedReason &&
                (matchWarning || (!matchIsCurrent && availableResults.length))
            )}
            onChange={handleSelection}
          />
          <div className={styles.matchStatus}>
            {matchStatusTooltip ? (
              <Icon
                size={12}
                name={icons.INFO}
                kind={kinds.INFO}
                title={matchStatusTooltip}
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
            title={reviewTooltip ?? UNVERIFIED_IMPORT_MATCH_WARNING}
          >
            {selectionMode && !state.firstMovie
              ? 'Selection mode — unverified choice'
              : 'Review unverified suggestion'}
          </span>
        ) : null}
        {automatic &&
        !imported &&
        !isImporting &&
        !isFetching &&
        !processing &&
        !discoveryDisabled &&
        !state.movie &&
        state.lookupCompleted &&
        !lookupFailed &&
        currentReason === 'no_candidates' &&
        rawResults.length === 0 ? (
          <MovieImportDiscoveryPanel
            key={JSON.stringify([folder.path, lookupTerm, year])}
            term={lookupTerm}
            year={year}
            onSearchTitle={(title) =>
              handleTerm(
                {
                  name: 'movieImportSearch',
                  value: year != null ? `${title} (${year})` : title,
                },
                year == null
              )
            }
          />
        ) : null}
      </TableRowCell>
      <TableRowCell className={styles.checkboxCell}>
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
