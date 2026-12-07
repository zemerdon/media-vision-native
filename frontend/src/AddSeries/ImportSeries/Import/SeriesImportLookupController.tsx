import { useQuery } from '@tanstack/react-query';
import React, { useEffect, useMemo } from 'react';
import {
  useLookupSeries,
  useLookupSeriesIndependent,
  useVerifySeriesDirectoryIdentity,
} from 'AddSeries/AddNewSeries/useAddSeries';
import AddSeries from 'AddSeries/AddSeries';
import {
  chooseLibraryImportMatch,
  hasBlockingIndependentImportIdentityConflict,
  hasKnownImportPremiereYearContradiction,
  hasUnverifiedImportCandidatePage,
  isPermissiveMatchUnverified,
  UNVERIFIED_IMPORT_MATCH_WARNING,
  withholdKnownImportYearMismatch,
} from 'Components/Table/libraryImportSelection';
import useDebounce from 'Helpers/Hooks/useDebounce';
import Series from 'Series/Series';
import { getSeriesIdentityKey } from 'Series/useExistingSeries';
import fetchJson from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';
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
  findSeriesImportTargetedTvdbProof,
  getSeriesImportEvidenceName,
  hasBlockingSeriesPhysicalEvidence,
  hasCompetingRelevantTvdbSeriesIdentities,
  hasConflictingSeriesImportIdentities,
  linkedSeriesImportCandidates,
  parseSeriesImportFolder,
  selectSingleVisibleSeriesSuggestion,
  verifiedDirectoryIdentity,
  visibleSeriesImportCandidates,
} from './seriesImportMatching';

const EMPTY_SEASONS: number[] = [];
const EMPTY_LABELS: string[] = [];

// These three workers stay mounted for every active lookup, even while
// react-window unmounts rows that are outside the viewport.
function ManualSeriesImportLookupWorker({ id }: { id: string }) {
  const item = useImportSeriesItem(id);
  const matchingMode = useImportSeriesMatchingMode();
  const name = item?.name ?? '';
  // Explicit title searches are identity-only too. Never ask a
  // provider to verify the contents of season directories.
  const observedSeasons = EMPTY_SEASONS;
  const seasons = observedSeasons;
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
  const physicalEvidence = useMemo(
    () => ({
      seasonFolderYear: item?.seasonFolderYear,
      seasonFolderYearLabelCount: item?.seasonFolderYearLabelCount,
      seasonFolderEpisodeLabelCount: item?.seasonFolderEpisodeLabelCount,
      seasonFolderYearConflict: item?.seasonFolderYearConflict,
      seasonFolderTitleConflict: item?.seasonFolderTitleConflict,
    }),
    [
      item?.seasonFolderYear,
      item?.seasonFolderYearLabelCount,
      item?.seasonFolderEpisodeLabelCount,
      item?.seasonFolderYearConflict,
      item?.seasonFolderTitleConflict,
    ]
  );
  // SkyHook ignores page/limit query parameters and returns at most 20
  // title candidates. Only an independently corroborated IMDb identity
  // with concrete season/year evidence can request ONE canonical TVDb
  // record via its IMDb cross-ID; no broad result is silently trusted.
  const proofCandidate =
    !verification.error && verification.isFetched && !verification.isFetching
      ? findSeriesImportTargetedTvdbProof(
          name,
          error ? [] : data,
          verification.data ?? [],
          observedSeasons,
          physicalEvidence
        )
      : undefined;
  const targetedTerm = proofCandidate?.imdbId
    ? `tvdb-imdb:${proofCandidate.imdbId}`
    : '';
  const targetedEligible =
    verifyEligible &&
    verification.isFetched &&
    !verification.isFetching &&
    !verification.error &&
    !!targetedTerm;
  const targeted = useLookupSeries(targetedTerm, targetedEligible, true);

  const labels = item?.seasonFolderIdentityLabels ?? EMPTY_LABELS;
  const datedSeasonCount = item?.seasonFolderIdentityDatedSeasonCount ?? 0;
  const parent = parseSeriesImportFolder(name);
  // Only attempt the more expensive proof after the ordinary lookup and
  // its existing targeted path settle. Never re-resolve a manual search.
  const ordinarySettled =
    verifyEligible &&
    verification.isFetched &&
    !verification.isFetching &&
    !verification.error &&
    (!targetedEligible || (targeted.isFetched && !targeted.isFetching));
  const ordinaryDecision = ordinarySettled
    ? diagnoseVerifiedSeriesImportMatchWithSeasonEvidence(
        name,
        data,
        verification.data ?? [],
        observedSeasons,
        physicalEvidence,
        targetedEligible && !targeted.error ? targeted.data : []
      )
    : undefined;
  const directoryProofEligible = Boolean(
    ordinarySettled &&
      !item?.forceRefresh &&
      query === parent.term &&
      query === (item?.searchTerm ?? '').trim() &&
      labels.length <= 5 &&
      observedSeasons.length >= 2 &&
      !physicalEvidence.seasonFolderYearConflict &&
      (parent.year != null ||
        datedSeasonCount >= 2 ||
        (!physicalEvidence.seasonFolderTitleConflict &&
          !physicalEvidence.seasonFolderYear &&
          ordinaryDecision?.reason === 'incomplete_candidate_page')) &&
      !ordinaryDecision?.selected &&
      (ordinaryDecision?.reason === 'season_directory_title_conflict' ||
        ordinaryDecision?.reason === 'incomplete_candidate_page')
  );
  const directoryProof = useVerifySeriesDirectoryIdentity(
    name,
    labels,
    observedSeasons,
    datedSeasonCount,
    directoryProofEligible
  );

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
          (!verification.isFetched && !verification.error))) ||
      (targetedEligible &&
        (targeted.isFetching || (!targeted.isFetched && !targeted.error))) ||
      (directoryProofEligible &&
        (directoryProof.isFetching ||
          (!directoryProof.isFetched && !directoryProof.error)))
    ) {
      return;
    }

    // A stale fetch from a previous search must not complete the new term.
    if (query !== (item.searchTerm ?? '').trim()) {
      return;
    }

    // A new proof independently establishes every physical label, all
    // compatible identities and both provider season inventories. It
    // returns the configured primary's actual record, not a fabricated
    // title. Failed/missing proof follows the unchanged review path.
    const verified =
      directoryProofEligible && !directoryProof.error
        ? verifiedDirectoryIdentity(name, query, directoryProof.data ?? [])
        : undefined;

    if (verified && !item.manualChoice) {
      updateImportSeriesItem({
        id,
        hasSearched: true,
        selectedSeries: verified,
        strictSelectedSeries: verified,
        lookupHasUnresolvedIdentityConflict: false,
        strictLookupWarning: undefined,
        lookupWarning: undefined,
        lookupError: undefined,
        lookupResults: [verified],
        forceRefresh: false,
      });
      removeFromLookupQueue(id);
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
    const evidenceName = getSeriesImportEvidenceName(name, physicalEvidence);
    const tvdbPrimary =
      eligibleResults.primary.length > 0 &&
      eligibleResults.primary.every(
        (candidate) => candidate.metadataSource === 'tvdb'
      );
    const suggestedPrimary = visibleSeriesImportCandidates(
      name,
      eligibleResults.primary,
      seasons,
      physicalEvidence,
      term
    );
    const suggestedIndependent = visibleSeriesImportCandidates(
      name,
      eligibleResults.independent,
      seasons,
      physicalEvidence,
      term
    );
    const primaryHasUsableIdentity = suggestedPrimary.some(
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
      physicalEvidence,
      targetedEligible && !targeted.error ? targeted.data : []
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

    const targetedVerified =
      decision.reason === 'targeted_independent_identity_corroborated' &&
      !!decision.selected;
    const conflictPrimary = targetedVerified
      ? [decision.selected!]
      : eligibleResults.primary;
    const suggestionPrimary = targetedVerified
      ? [decision.selected!]
      : suggestedPrimary;
    const strictSelected = withholdKnownImportYearMismatch(
      verification.error || isExcludedIdentity(decision.selected)
        ? undefined
        : decision.selected,
      decision.folderYear
    );
    // A 20-result page or two exact same-year IMDb productions is not
    // rendered safe by asking the import UI to Match Everything.
    // A different same-year identity in the primary IMDb response stays
    // ambiguous even when TVDB corroborates the preferred IMDb ID.
    // Only widen to independent candidates when strict verification has
    // already failed: unrelated TVDB titles must not invalidate a
    // correctly corroborated primary identity.
    const unresolvedIdentityConflict =
      hasConflictingSeriesImportIdentities(evidenceName, conflictPrimary) ||
      (tvdbPrimary &&
        hasCompetingRelevantTvdbSeriesIdentities(
          evidenceName,
          conflictPrimary
        )) ||
      (!strictSelected &&
        (hasConflictingSeriesImportIdentities(evidenceName, [
          ...eligibleResults.primary,
          ...eligibleResults.independent,
        ]) ||
          (tvdbPrimary &&
            hasCompetingRelevantTvdbSeriesIdentities(evidenceName, [
              ...eligibleResults.primary,
              ...eligibleResults.independent,
            ]))));
    const hardPhysicalConflict = hasBlockingSeriesPhysicalEvidence(
      decision.reason
    );
    // A full IMDb page may conceal an unresolved same-title identity.
    // Only independently verified Series identities bypass this veto.
    const hardIncompleteCandidatePage = hasUnverifiedImportCandidatePage(
      decision.reason
    );
    const independentIdentityConflict =
      hasBlockingIndependentImportIdentityConflict(decision.reason);
    const suggested = chooseLibraryImportMatch(
      matchingMode,
      strictSelected,
      suggestionPrimary,
      (candidate) => !!getSeriesIdentityKey(candidate),
      tvdbPrimary ? [] : suggestedIndependent
    );
    const hardPremiereYearConflict = hasKnownImportPremiereYearContradiction(
      decision.folderYear,
      suggested?.year
    );
    let selected = item.selectedSeries;
    // A previously manual choice can become known impossible after a fresh
    // independent lookup. Clear that stale selection even in manual mode.
    const selectedExcluded = isExcludedIdentity(selected);

    if (!item.manualChoice || selectedExcluded) {
      const unsafe =
        error ||
        // Never convert an unverified first result into a checked import.
        // The strict Series decision already includes physical conflicts,
        // independent provider identity and incomplete-page safeguards.
        !strictSelected ||
        !suggested ||
        getSeriesIdentityKey(suggested) !==
          getSeriesIdentityKey(strictSelected) ||
        !visibleSeriesImportCandidates(
          name,
          displayResults,
          seasons,
          physicalEvidence,
          term
        ).some(
          (candidate) =>
            getSeriesIdentityKey(candidate) ===
            getSeriesIdentityKey(strictSelected)
        ) ||
        // A failed independent provider lookup is not an empty universe:
        // its outage must never promote an unverified first result.
        verification.error ||
        (targetedEligible && targeted.error) ||
        unresolvedIdentityConflict ||
        hardPhysicalConflict ||
        hardIncompleteCandidatePage ||
        independentIdentityConflict ||
        hardPremiereYearConflict ||
        selectedExcluded;
      selected = unsafe ? undefined : suggested;
    }

    const importWarnings: Record<string, string> = {
      no_candidates:
        'Series provider search returned no candidates — verify an official title before choosing manually',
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
        'Similar titles differ by a leading article — review before importing',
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
      primary_unknown_year_identity_conflict:
        'Another IMDb Series shares this title but has no confirmed premiere year — choose the correct Series manually',
      independent_identity_unverified:
        'Independent Series provider cannot confirm this title, year and identity — review manually',
      independent_identity_year_ambiguous:
        'Another same-title Series has a plausible or unknown premiere year — review manually',
      incomplete_physical_evidence:
        'Folder evidence is incomplete — review manually',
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
        'Independent Series provider verification failed — retry before trusting an automatic match';
    }

    const defaultLookupWarning =
      matchingMode === 'all' &&
      !item.manualChoice &&
      isPermissiveMatchUnverified(
        selected,
        strictSelected,
        getSeriesIdentityKey
      )
        ? UNVERIFIED_IMPORT_MATCH_WARNING
        : strictLookupWarning;
    // A known independent identity disagreement must not be obscured by
    // the generic unverified-first-result warning.
    let lookupWarning = defaultLookupWarning;

    if (hardPremiereYearConflict) {
      lookupWarning =
        'Candidate premiere year contradicts observed folder year — select the correct Series manually';
    }

    if (independentIdentityConflict) {
      lookupWarning = strictLookupWarning;
    }

    if (unresolvedIdentityConflict && !lookupWarning) {
      lookupWarning =
        'Competing Series identities require independent verification — select the correct Series manually';
    }

    updateImportSeriesItem({
      id,
      hasSearched: !error,
      selectedSeries: item.manualChoice ? selected : undefined,
      manualChoice: selectedExcluded ? false : item.manualChoice,
      strictSelectedSeries:
        unresolvedIdentityConflict ||
        hardIncompleteCandidatePage ||
        independentIdentityConflict ||
        hardPremiereYearConflict
          ? undefined
          : strictSelected,
      lookupHasUnresolvedIdentityConflict:
        unresolvedIdentityConflict ||
        hardPhysicalConflict ||
        hardIncompleteCandidatePage ||
        independentIdentityConflict ||
        hardPremiereYearConflict,
      strictLookupWarning,
      lookupDecisionStatus: error ? 'failed' : 'review',
      lookupDecisionReason: 'manual_search',
      lookupReviewEvidence: undefined,
      lookupResults: linkedSeriesImportCandidates(
        displayResults,
        eligibleResults.independent
      ),
      lookupError: error ? 'Lookup failed — retry this title' : undefined,
      lookupWarning,
      forceRefresh: false,
    });

    removeFromLookupQueue(id);
  }, [
    id,
    item,
    query,
    term,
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
    physicalEvidence,
    targetedEligible,
    targeted.isFetching,
    targeted.isFetched,
    targeted.error,
    targeted.data,
    directoryProofEligible,
    directoryProof.isFetching,
    directoryProof.isFetched,
    directoryProof.error,
    directoryProof.data,
  ]);

  return null;
}

interface ImportDecisionResponse {
  status: 'confirmed' | 'review' | 'unmatched' | 'failed';
  reason: string;
  reviewEvidence?: string[];
  candidates: AddSeries[];
  selected?: AddSeries;
  suggested?: AddSeries;
}

const decisionWarnings: Record<string, string> = {
  invalid_physical_evidence:
    'Folder evidence is invalid or exceeds the verification limit',
  incomplete_physical_evidence:
    'Folder evidence is incomplete — review manually',
  season_directory_year_conflict: 'Season directory years disagree',
  season_directory_title_conflict: 'Season directory titles disagree',
  physical_title_variation_unverified:
    'Title variation — review suggested identity',
  physical_title_conflict:
    'Provider titles cannot verify every physical title label',
  standalone_competing_identities:
    'Distinct same-title Series have a matching or unknown premiere year — review manually',
  tvmaze_recovery_preview:
    'TVMaze discovery corroborated by TVDb — review suggested match',
  standalone_primary_preview:
    'Primary provider supports this suggestion; independent verification is disabled',
  independent_provider_disabled:
    'Independent Series verification provider disabled',
  insufficient_physical_year_evidence:
    'Insufficient independent folder year evidence',
  incomplete_candidate_page: 'Provider candidate inventory is incomplete',
  provider_identity_conflict: 'Provider identities disagree',
  no_candidates: 'No candidate identities found',
  year_mismatch: 'No verified identity matches the folder year',
  competing_identities: 'Competing production identities require review',
  provider_year_unverified: 'A provider premiere year is unavailable',
  provider_year_conflict:
    'Provider premiere years cannot be independently reconciled',
  episode_title_conflict:
    'Observed episode titles disagree with both providers',
  season_inventory_unverified:
    'Season or episode inventory cannot verify the folder',
  additional_identity_unverified:
    'Additional independent identity verification unavailable',
  tvmaze_disabled: 'Additional verification unavailable with TVMaze disabled',
  independent_identity_unverified: 'Independent identity could not be verified',
  provider_unavailable: 'Metadata provider unavailable — retry this lookup',
  provider_rate_limited: 'Metadata provider rate limit — retry later',
};

function AutomaticSeriesImportLookupWorker({ id }: { id: string }) {
  const item = useImportSeriesItem(id);
  const request = useMemo(
    () => ({
      folder: item?.name ?? '',
      searchTerm: item?.searchTerm ?? '',
      labels: item?.seasonFolderIdentityLabels ?? EMPTY_LABELS,
      yearConflict: Boolean(item?.seasonFolderYearConflict),
      titleConflict: Boolean(item?.seasonFolderTitleConflict),
      evidenceIncomplete: Boolean(item?.seasonFolderEvidenceIncomplete),
    }),
    [item]
  );
  const result = useQuery({
    queryKey: ['/series/lookup/importDecision', request],
    queryFn: ({ signal }) =>
      fetchJson<ImportDecisionResponse, typeof request>({
        path: getQueryPath('/series/lookup/importDecision'),
        method: 'POST',
        body: request,
        headers: {
          'X-Api-Key': window.MediaVision.apiKey,
          'X-MediaVision-Client': 'MediaVision',
        },
        signal,
      }),
    enabled: Boolean(item && request.folder && request.searchTerm),
    staleTime: 0,
    retry: false,
    refetchOnWindowFocus: false,
  });
  const { data, error, isFetching, isFetched } = result;

  useEffect(() => {
    if (!item || isFetching || (!isFetched && !error)) {
      return;
    }

    const verified =
      data?.status === 'confirmed' && !error
        ? verifiedDirectoryIdentity(
            request.folder,
            request.searchTerm,
            data.candidates
          )
        : undefined;
    let status: ImportDecisionResponse['status'] = 'review';

    if (error || data?.status === 'failed') {
      status = 'failed';
    } else if (verified) {
      status = 'confirmed';
    } else if (data?.status === 'unmatched') {
      status = 'unmatched';
    }

    const reason = error
      ? 'provider_unavailable'
      : data?.reason ?? 'independent_identity_unverified';
    let suggested: AddSeries | undefined = undefined;

    if (
      !verified &&
      !error &&
      data?.status === 'review' &&
      !request.evidenceIncomplete &&
      !item.manualChoice
    ) {
      if (
        (reason === 'physical_title_variation_unverified' ||
          reason === 'standalone_primary_preview' ||
          reason === 'tvmaze_recovery_preview') &&
        data.suggested &&
        getSeriesIdentityKey(data.suggested)
      ) {
        suggested = data.suggested;
      } else {
        suggested = selectSingleVisibleSeriesSuggestion(
          request.folder,
          request.searchTerm,
          data.candidates,
          item,
          reason,
          getSeriesIdentityKey
        );
      }
    }

    const returnedCandidates =
      data?.suggested && suggested
        ? [suggested, ...data.candidates]
        : data?.candidates ?? [];
    const reviewWarning = suggested
      ? UNVERIFIED_IMPORT_MATCH_WARNING
      : decisionWarnings[reason] ?? 'Identity evidence requires review';
    const warning = verified ? undefined : reviewWarning;

    updateImportSeriesItem({
      id,
      hasSearched: true,
      selectedSeries: item.manualChoice
        ? item.selectedSeries
        : verified ?? suggested,
      strictSelectedSeries: verified,
      lookupResults: verified ? [verified] : returnedCandidates,
      lookupHasUnresolvedIdentityConflict: status === 'review' && !suggested,
      lookupDecisionStatus: status,
      lookupDecisionReason: reason,
      lookupReviewEvidence: error ? undefined : data?.reviewEvidence,
      strictLookupWarning: verified
        ? undefined
        : decisionWarnings[reason] ?? warning,
      lookupWarning: warning,
      lookupError: status === 'failed' ? warning : undefined,
      forceRefresh: false,
    });
    removeFromLookupQueue(id);
  }, [id, item, request, data, error, isFetching, isFetched]);

  return null;
}

function SeriesImportLookupWorker({ id }: { id: string }) {
  const item = useImportSeriesItem(id);
  const original =
    item?.searchTerm === parseSeriesImportFolder(item?.name ?? '').term;

  return original ? (
    <AutomaticSeriesImportLookupWorker id={id} />
  ) : (
    <ManualSeriesImportLookupWorker id={id} />
  );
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
