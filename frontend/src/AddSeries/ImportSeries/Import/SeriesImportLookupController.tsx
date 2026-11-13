import React, { useEffect } from 'react';
import {
  useLookupSeries,
  useLookupSeriesIndependent,
} from 'AddSeries/AddNewSeries/useAddSeries';
import {
  chooseLibraryImportMatch,
  isPermissiveMatchUnverified,
  UNVERIFIED_IMPORT_MATCH_WARNING,
} from 'Components/Table/libraryImportSelection';
import useDebounce from 'Helpers/Hooks/useDebounce';
import Series from 'Series/Series';
import { getSeriesIdentityKey } from 'Series/useExistingSeries';
import {
  removeFromLookupQueue,
  updateImportSeriesItem,
  useActiveSeriesLookupIds,
  useImportSeriesItem,
  useImportSeriesMatchingMode,
} from './importSeriesStore';
import {
  diagnoseVerifiedSeriesImportMatchWithSeasonEvidence,
  exceedsVerifiedSeriesSeasonCount,
  filterSeriesImportCandidatesByVerifiedSeasons,
  hasConflictingSeriesImportIdentities,
  parseSeriesImportFolder,
} from './seriesImportMatching';

const EMPTY_SEASONS: number[] = [];

// These three workers stay mounted for every active lookup, even while
// react-window unmounts rows that are outside the viewport.
function SeriesImportLookupWorker({ id }: { id: string }) {
  const item = useImportSeriesItem(id);
  const matchingMode = useImportSeriesMatchingMode();
  const name = item?.name ?? '';
  const observedSeasons = item?.seasonNumbers ?? EMPTY_SEASONS;
  // Mixed-title season directories are observations for manual review,
  // NOT trusted evidence with which to enrich or auto-select IMDb titles.
  // Avoid costly season lookups for candidates already hard-vetoed.
  const seasons = item?.seasonFolderTitleConflict
    ? EMPTY_SEASONS
    : observedSeasons;
  const term = item?.searchTerm ?? parseSeriesImportFolder(name).term;
  const query = useDebounce(term.trim(), term.trim() ? 300 : 0);
  const { isFetching, isFetched, error, data, refetch } = useLookupSeries(
    query,
    !!item && !!query,
    true,
    seasons
  );
  // Verify only after the primary lookup settles. A single candidate may
  // still be the wrong remake; a TVDB disagreement must stop auto-selection.
  const verifyEligible =
    !!item &&
    !!query &&
    isFetched &&
    !isFetching &&
    !error &&
    !item.manualChoice;
  const verification = useLookupSeriesIndependent(query, verifyEligible);

  useEffect(() => {
    if (!item?.forceRefresh || !query || isFetching) {
      return;
    }

    // A retry of the same title must perform a real request, not reuse the
    // previous React Query candidate list.
    refetch()
      .finally(() => {
        updateImportSeriesItem({ id, forceRefresh: false });
      })
      .catch(() => undefined);
  }, [id, item?.forceRefresh, query, isFetching, refetch]);

  useEffect(() => {
    if (
      !item ||
      !query ||
      item.forceRefresh ||
      isFetching ||
      (!isFetched && !error) ||
      (verifyEligible &&
        (verification.isFetching ||
          (!verification.isFetched && !verification.error)))
    ) {
      return;
    }

    // A stale fetch from a previous search must not complete the new term.
    if (query !== (item.searchTerm ?? '').trim()) {
      return;
    }

    const results = error ? [] : data;
    // Both providers belong to Series. A missing primary identity may
    // still have a usable configured independent Series TVDB result.
    const independentResults =
      error || verification.error ? [] : verification.data ?? [];
    // Do not merely block auto-selection: genuinely corroborated
    // season-impossible identities must not appear in the dropdown or be
    // preselected by the single first-usable-candidate policy either.
    // A mixed-title child directory is not trustworthy season evidence.
    const eligibleResults = filterSeriesImportCandidatesByVerifiedSeasons(
      results,
      independentResults,
      seasons
    );
    const primaryHasUsableIdentity = eligibleResults.primary.some(
      (candidate) => !!getSeriesIdentityKey(candidate)
    );
    const displayResults = primaryHasUsableIdentity
      ? eligibleResults.primary
      : [...eligibleResults.primary, ...eligibleResults.independent];

    // Keep the ORIGINAL full provider responses for the decision engine.
    // Filtering cannot turn an incomplete 20-result page into certainty.
    const decision = diagnoseVerifiedSeriesImportMatchWithSeasonEvidence(
      name,
      results,
      independentResults,
      observedSeasons,
      {
        seasonFolderYear: item.seasonFolderYear,
        seasonFolderYearConflict: item.seasonFolderYearConflict,
        seasonFolderTitleConflict: item.seasonFolderTitleConflict,
      }
    );
    // A failed independent request cannot be silently interpreted as an
    // empty result that proves all rivals absent. A successful empty
    // response is different: strong multi-season physical + IMDb evidence
    // may establish one unique parent identity.
    const isExcludedIdentity = (candidate: Series | undefined) => {
      if (!candidate) {
        return false;
      }

      const imdbId = candidate.imdbId?.trim().toLowerCase();
      return (
        eligibleResults.excludedImdbIds.has(imdbId ?? '') ||
        (candidate.metadataSource === 'imdb' &&
          exceedsVerifiedSeriesSeasonCount(candidate, seasons))
      );
    };
    const strictSelected =
      verification.error || isExcludedIdentity(decision.selected)
        ? undefined
        : decision.selected;
    // A 20-result page or two exact same-year IMDb productions is not
    // rendered safe by asking the import UI to Match Everything.
    const unresolvedIdentityConflict =
      !strictSelected &&
      hasConflictingSeriesImportIdentities(
        name,
        [...eligibleResults.primary, ...eligibleResults.independent]
      );
    let selected = item.selectedSeries;
    // A previously manual choice can become known impossible after a fresh
    // independent lookup. Clear that stale selection even in manual mode.
    const selectedExcluded = isExcludedIdentity(selected);

    if (!item.manualChoice || selectedExcluded) {
      selected = error || unresolvedIdentityConflict
        ? undefined
        : item.manualChoice && selectedExcluded
          ? undefined
          : chooseLibraryImportMatch(
              matchingMode,
              strictSelected,
              eligibleResults.primary,
              (candidate) => !!getSeriesIdentityKey(candidate),
              eligibleResults.independent
            );
    }

    const importWarnings: Record<string, string> = {
      no_candidates:
        'IMDb search returned no candidates — verify an official title before choosing manually',
      no_normalized_title_candidate:
        'Search results do not confirm the folder title — verify a matching identity manually',
      year_mismatch:
        'Candidate premiere years contradict the folder year — verify the identity manually',
      ambiguous_without_season_evidence:
        'Same-title productions cannot be distinguished with available season evidence — review manually',
      verified_season_count_exceeded:
        'Observed season folders exceed the independently verified current season count for this Series — review manually',
      season_metadata_missing:
        'Candidate season inventories are incomplete or unknown — review manually',
      season_evidence_no_coverage:
        'Available season evidence cannot confirm any returned identity — review manually',
      season_evidence_still_ambiguous:
        'Season evidence cannot distinguish the competing identities — review manually',
      conflicting_imdb_identities:
        'Conflicting IMDb IDs — select the correct series manually',
      leading_article_conflict:
        'Similar titles differ by “The” — review before importing',
      adjacent_year_requires_review:
        'Premiere years differ — confirm the series manually',
      incomplete_candidate_page:
        'Search returned a full page — verify Series identity manually',
      unverified_no_year_identity:
        'Folder has no premiere year and no independent identity confirmation',
      independent_identity_conflict:
        'IMDb and TVDB disagree — confirm the Series identity manually',
      primary_same_title_year_identity_conflict:
        'Multiple IMDb productions share this title and premiere year — choose the correct Series manually',
      independent_identity_unverified:
        'Independent TVDB evidence cannot confirm this title, year and IMDb identity — review manually',
      independent_identity_year_ambiguous:
        'Another same-title Series has a plausible or unknown premiere year — review manually',
      season_directory_year_conflict:
        'Season directory years disagree — review Series identity manually',
      season_directory_title_conflict:
        'Season directory title differs — confirm identity manually',
    };

    let strictLookupWarning: string | undefined =
      importWarnings[decision.reason];

    if (error) {
      strictLookupWarning = undefined;
    } else if (verification.error) {
      strictLookupWarning =
        'Independent TVDB verification failed — retry before trusting an automatic match';
    }

    const lookupWarning =
      unresolvedIdentityConflict
        ? 'Competing IMDb productions share the observed premiere year — select the correct Series manually'
        : matchingMode === 'all' &&
          !item.manualChoice &&
          isPermissiveMatchUnverified(
        selected,
        strictSelected,
        getSeriesIdentityKey
      )
        ? UNVERIFIED_IMPORT_MATCH_WARNING
        : strictLookupWarning;

    updateImportSeriesItem({
      id,
      hasSearched: !error,
      selectedSeries: selected,
      manualChoice: selectedExcluded ? false : item.manualChoice,
      strictSelectedSeries: strictSelected,
      lookupHasUnresolvedIdentityConflict: unresolvedIdentityConflict,
      strictLookupWarning,
      lookupResults: [...displayResults],
      lookupError: error ? 'Lookup failed — retry this title' : undefined,
      lookupWarning,
      forceRefresh: false,
    });

    removeFromLookupQueue(id);
  }, [
    id,
    item,
    query,
    name,
    seasons,
    observedSeasons,
    isFetching,
    isFetched,
    error,
    data,
    matchingMode,
    verifyEligible,
    verification.isFetching,
    verification.isFetched,
    verification.error,
    verification.data,
  ]);

  return null;
}

export default function SeriesImportLookupController() {
  const activeIds = useActiveSeriesLookupIds();
  return (
    <>
      {activeIds.map((id) => (
        <SeriesImportLookupWorker key={id} id={id} />
      ))}
    </>
  );
}
