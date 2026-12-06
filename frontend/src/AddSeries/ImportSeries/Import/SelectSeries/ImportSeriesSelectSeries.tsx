import React, { useCallback, useMemo, useRef } from 'react';
import AddSeries from 'AddSeries/AddSeries';
import FormInputButton from 'Components/Form/FormInputButton';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Icon from 'Components/Icon';
import VirtualTableRowCell from 'Components/Table/Cells/VirtualTableRowCell';
import LibraryImportSearchInput from 'Components/Table/LibraryImportSearchInput';
import { UNVERIFIED_IMPORT_MATCH_WARNING } from 'Components/Table/libraryImportSelection';
import { icons, kinds } from 'Helpers/Props';
import getSeriesLookupSourceDescription from 'Series/getSeriesLookupSourceDescription';
import Series from 'Series/Series';
import useExistingSeries, {
  getSeriesIdentityKey,
} from 'Series/useExistingSeries';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import {
  addToLookupQueue,
  updateImportSeriesItem,
  useImportSeriesItem,
  useIsCurrentedItemQueued,
} from '../importSeriesStore';
import {
  manualSeriesImportCandidates,
  parseSeriesImportFolder,
  seriesImportDisplayTitle,
} from '../seriesImportMatching';
import { describeImportSeasonEvidence } from './seriesImportSeasonEvidence';
import styles from '../ImportSeriesRow.css';

const EMPTY_RESULTS: AddSeries[] = [];
const EMPTY_SEASONS: number[] = [];
const EMPTY_LABELS: string[] = [];
const MANUAL_SEARCH = '__manual_search__';

interface ImportSeriesSelectSeriesProps {
  id: string;
  onInputChange: (input: InputChanged) => void;
}

function ImportSeriesSelectSeries({
  id,
  onInputChange,
}: ImportSeriesSelectSeriesProps) {
  const item = useImportSeriesItem(id);
  const {
    selectedSeries,
    name = '',
    searchTerm,
    lookupResults = EMPTY_RESULTS,
    lookupError,
    lookupWarning,
    lookupReviewEvidence,
    strictSelectedSeries,
    lookupHasUnresolvedIdentityConflict,
    manualChoice,
    seasonNumbers = EMPTY_SEASONS,
    seasonFolderYear,
    seasonFolderYearConflict,
    seasonFolderTitleConflict,
    seasonFolderIdentityLabels = EMPTY_LABELS,
  } = item ?? {};
  const term = searchTerm ?? parseSeriesImportFolder(name).term;
  // Candidate identities must never be hidden because media files or
  // provider season inventories use different numbering.
  const searchRef = useRef<HTMLDivElement>(null);
  const allowObserved = item?.lookupDecisionStatus === 'review';
  const data = useMemo(() => {
    const results = manualSeriesImportCandidates<Series>(
      name,
      lookupResults,
      { seasonFolderYear, seasonFolderYearConflict, seasonFolderTitleConflict },
      term,
      seasonFolderIdentityLabels,
      allowObserved,
      getSeriesIdentityKey
    );

    // A real backend suggestion or explicit choice must remain selectable
    // even when the provider uses an alternate canonical display title.
    if (
      selectedSeries &&
      !results.some(
        (row) =>
          getSeriesIdentityKey(row) === getSeriesIdentityKey(selectedSeries)
      )
    ) {
      results.unshift(selectedSeries);
    }

    return results;
  }, [
    name,
    lookupResults,
    seasonFolderYear,
    seasonFolderYearConflict,
    seasonFolderTitleConflict,
    term,
    seasonFolderIdentityLabels,
    allowObserved,
    selectedSeries,
  ]);

  const isQueued = useIsCurrentedItemQueued(id);
  // A sole exact visible candidate may already be owned even when the
  // matching decision withholds selection. Never infer from the folder name.
  const duplicateCandidate =
    selectedSeries ?? (data.length === 1 ? data[0] : undefined);
  const isExisting = useExistingSeries(duplicateCandidate);
  const selectedIdentity = selectedSeries
    ? getSeriesIdentityKey(selectedSeries)
    : '';
  const strictIdentity = strictSelectedSeries
    ? getSeriesIdentityKey(strictSelectedSeries)
    : '';
  const hasHardReview = Boolean(
    lookupHasUnresolvedIdentityConflict || lookupError || isExisting
  );
  const isSuggested = Boolean(
    selectedSeries &&
      !manualChoice &&
      !hasHardReview &&
      (!strictIdentity || strictIdentity !== selectedIdentity) &&
      (!lookupWarning || lookupWarning === UNVERIFIED_IMPORT_MATCH_WARNING)
  );
  const isVerified = Boolean(
    selectedSeries &&
      strictIdentity &&
      selectedIdentity === strictIdentity &&
      !hasHardReview &&
      !lookupWarning
  );
  const needsWarning = Boolean(
    isExisting || lookupError || (lookupWarning && !isSuggested)
  );
  const blockedReason = !isQueued
    ? isExisting
      ? 'Exists in library'
      : lookupError
      ? 'Lookup failed — retry'
      : lookupHasUnresolvedIdentityConflict && !selectedSeries
      ? lookupWarning ?? 'Identity requires review'
      : undefined
    : undefined;
  const blockedDetail = blockedReason
    ? [
        blockedReason,
        isExisting ? duplicateCandidate?.title : undefined,
        lookupWarning,
        ...(lookupReviewEvidence ?? []),
      ].filter(Boolean).join('\n')
    : undefined;
  let emptyOption =
    item?.lookupDecisionStatus === 'review'
      ? 'Review required'
      : translate('NoMatchFound');

  if (lookupError) {
    emptyOption = 'Lookup failed — retry';
  } else if (data.length) {
    emptyOption = lookupHasUnresolvedIdentityConflict
      ? 'Review required — verify identity'
      : 'Review required — select a title';
  }

  if (blockedReason) {
    emptyOption = blockedReason;
  }

  const options = useMemo<SelectInputOption[]>(
    () => [
      {
        key: '',
        value: emptyOption,
      },
      ...(!selectedSeries && (item?.hasSearched || lookupError)
        ? [{ key: MANUAL_SEARCH, value: 'Search manually…' }]
        : []),
      ...data.flatMap((series) => {
        const identity = getSeriesIdentityKey(series);

        if (!identity) {
          return [];
        }

        const rating =
          series.metadataSource === 'imdb' && series.ratings?.value > 0
            ? ` · IMDb ${series.ratings.value.toFixed(1)}/10`
            : '';
        const actors = series.previewActors?.length
          ? ` · ${series.previewActors.slice(0, 3).join(', ')}`
          : '';
        const sourceDescription = getSeriesLookupSourceDescription(series);
        // Show only POSITIVE season-record support. An absent IMDb
        // episode season is not evidence the competing show is invalid.
        const seasonEvidence = describeImportSeasonEvidence(
          seasonNumbers,
          series.seasons
        );
        return [
          {
            key: identity,
            value: `${
              (isExisting && identity === selectedIdentity
                ? 'Exists in library — '
                : '') + seriesImportDisplayTitle(series) + rating + actors
            } · ${sourceDescription}${
              seasonEvidence ? ` · ${seasonEvidence.label}` : ''
            }`,
          },
        ];
      }),
    ],
    [
      data,
      emptyOption,
      seasonNumbers,
      selectedSeries,
      item?.hasSearched,
      lookupError,
      isExisting,
      selectedIdentity,
    ]
  );

  // The persistent controller handles lookups independent of row visibility.
  const handleSearch = useCallback(
    ({ value }: InputChanged<string>) => {
      updateImportSeriesItem({
        id,
        searchTerm: value,
        hasSearched: false,
        selectedSeries: undefined,
        strictSelectedSeries: undefined,
        strictLookupWarning: undefined,
        lookupResults: [],
        lookupError: undefined,
        lookupWarning: undefined,
        lookupDecisionStatus: undefined,
        lookupDecisionReason: undefined,
        lookupReviewEvidence: undefined,
        manualChoice: false,
      });
      addToLookupQueue(id);
    },
    [id]
  );

  const handleSelect = useCallback(
    ({ value }: InputChanged<string>) => {
      if (value === MANUAL_SEARCH) {
        const input = searchRef.current?.querySelector('input');
        input?.focus();
        input?.select();
        return;
      }

      const match = data.find(
        (series) => getSeriesIdentityKey(series) === value
      );
      updateImportSeriesItem({
        id,
        selectedSeries: match,
        manualChoice: true,
        lookupWarning: item?.strictLookupWarning,
      });

      if (match && match.seriesType !== 'standard') {
        onInputChange({ name: 'seriesType', value: match.seriesType });
      }
    },
    [data, id, item?.strictLookupWarning, onInputChange]
  );

  const handleRefresh = useCallback(() => {
    updateImportSeriesItem({
      id,
      hasSearched: false,
      lookupError: undefined,
      manualChoice: false,
      forceRefresh: true,
    });
    addToLookupQueue(id);
  }, [id]);

  // Display a real, verified series identity directly in the dropdown.
  // An unverified ranking is NOT a selected import identity: the operator
  // chooses a real candidate manually when verification is inconclusive.
  const displayedIdentity = selectedSeries
    ? getSeriesIdentityKey(selectedSeries) ?? ''
    : '';

  return (
    <>
      <VirtualTableRowCell className={styles.search}>
        <div ref={searchRef} className={styles.searchControls} title={term}>
          <LibraryImportSearchInput
            className={styles.searchInput}
            name={`seriesSearch-${id}`}
            value={term}
            onChange={handleSearch}
          />
          <FormInputButton
            kind={kinds.DEFAULT}
            spinnerIcon={icons.REFRESH}
            canSpin={true}
            isSpinning={isQueued}
            onPress={handleRefresh}
          >
            <Icon name={icons.REFRESH} />
          </FormInputButton>
        </div>
      </VirtualTableRowCell>
      <VirtualTableRowCell className={styles.match}>
        <div
          className={[
            styles.matchContent,
            isExisting ? styles.matchControlExisting : '',
          ].join(' ')}
          title={
            isExisting
              ? blockedDetail ?? translate('AlreadyInYourLibrary')
              : blockedDetail ?? selectedSeries?.title ?? lookupWarning
          }
        >
          {isExisting ? (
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
              isExisting ? styles.matchSelectExisting : '',
              blockedReason ? styles.matchBlocked : '',
              isVerified ? styles.matchVerified : '',
              isSuggested ? styles.matchSuggested : '',
            ]
              .filter(Boolean)
              .join(' ')}
            name={`seriesMatch-${id}`}
            value={displayedIdentity}
            values={options}
            isDisabled={
              isQueued || (!data.length && !item?.hasSearched && !lookupError)
            }
            hasWarning={!blockedReason && (needsWarning || Boolean(!selectedSeries && data.length))}
            onChange={handleSelect}
          />
          <div className={styles.matchStatus}>
            {!selectedSeries && data.length > 0 && !isQueued ? (
              <Icon
                size={12}
                name={icons.INFO}
                kind={kinds.INFO}
                title="Automatic matching could not verify a unique identity. Select the correct Series manually."
              />
            ) : null}
            {isVerified && !isQueued ? (
              <Icon
                size={12}
                name={icons.CHECK_CIRCLE}
                kind={kinds.SUCCESS}
                title="Verified matching identity"
              />
            ) : null}
            {isSuggested && !isQueued ? (
              <Icon
                size={12}
                name={icons.INFO}
                kind={kinds.INFO}
                title={[
                  "Suggested title — confirm the identity before importing",
                  ...(lookupReviewEvidence ?? []),
                ].join("\n")}
              />
            ) : null}
            {lookupError && !isQueued ? (
              <Icon
                size={12}
                name={icons.WARNING}
                kind={kinds.WARNING}
                title={lookupError}
              />
            ) : null}
            {lookupWarning && !lookupError && !isQueued && !isSuggested ? (
              <Icon
                size={12}
                name={icons.WARNING}
                kind={kinds.WARNING}
                title={[lookupWarning, ...(lookupReviewEvidence ?? [])].join("\n")}
              />
            ) : null}
          </div>
        </div>
      </VirtualTableRowCell>
    </>
  );
}

export default ImportSeriesSelectSeries;
