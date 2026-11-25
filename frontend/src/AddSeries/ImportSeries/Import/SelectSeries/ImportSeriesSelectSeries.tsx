import React, { useCallback, useMemo } from 'react';
import AddSeries from 'AddSeries/AddSeries';
import FormInputButton from 'Components/Form/FormInputButton';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import Icon from 'Components/Icon';
import VirtualTableRowCell from 'Components/Table/Cells/VirtualTableRowCell';
import LibraryImportSearchInput from 'Components/Table/LibraryImportSearchInput';
import { UNVERIFIED_IMPORT_MATCH_WARNING } from 'Components/Table/libraryImportSelection';
import { icons, kinds } from 'Helpers/Props';
import getSeriesLookupSourceDescription from 'Series/getSeriesLookupSourceDescription';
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
  filterSeriesImportCandidatesByVerifiedSeasons,
  parseSeriesImportFolder,
  seriesImportDisplayTitle,
  visibleSeriesImportCandidates,
} from '../seriesImportMatching';
import { prepareObservedSeasonTitleSearch } from './observedSeriesTitleReview';
import { describeImportSeasonEvidence } from './seriesImportSeasonEvidence';
import styles from '../ImportSeriesRow.css';

const EMPTY_RESULTS: AddSeries[] = [];
const EMPTY_TITLE_HINTS: string[] = [];
const EMPTY_SEASONS: number[] = [];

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
    strictSelectedSeries,
    lookupHasUnresolvedIdentityConflict,
    manualChoice,
    seasonNumbers = EMPTY_SEASONS,
    seasonFolderYear,
    seasonFolderYearConflict,
    seasonFolderTitleConflict,
    seasonFolderTitleHints = EMPTY_TITLE_HINTS,
  } = item ?? {};
  const term = searchTerm ?? parseSeriesImportFolder(name).term;
  // The dropdown must NEVER resurrect a verified-too-short result even
  // when a stale cached lookup was stored before the new season proof.
  // Mixed-title child directories are untrusted evidence: retain all
  // candidates for manual review rather than excluding them.
  const allData = useMemo(
    () =>
      seasonFolderTitleConflict
        ? lookupResults
        : filterSeriesImportCandidatesByVerifiedSeasons(
            lookupResults,
            [],
            seasonNumbers
          ).primary,
    [lookupResults, seasonNumbers, seasonFolderTitleConflict]
  );
  const data = useMemo(
    () =>
      visibleSeriesImportCandidates(
        name,
        allData,
        seasonNumbers,
        {
          seasonFolderYear,
          seasonFolderYearConflict,
          seasonFolderTitleConflict,
        },
        term
      ),
    [
      name,
      allData,
      seasonNumbers,
      seasonFolderYear,
      seasonFolderYearConflict,
      seasonFolderTitleConflict,
      term,
    ]
  );

  const isExisting = useExistingSeries(selectedSeries);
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
  const isQueued = useIsCurrentedItemQueued(id);
  let searchStatus: string | undefined = undefined;

  if (!isQueued && lookupError) {
    searchStatus = 'Lookup failed — retry';
  } else if (!isQueued && item?.hasSearched && !data.length) {
    searchStatus = translate('NoMatchFound');
  }

  let emptyOption = translate('NoMatchFound');

  if (data.length) {
    emptyOption = lookupHasUnresolvedIdentityConflict
      ? 'Review required — competing identities'
      : 'Review required — select a title';
  }

  const options = useMemo<SelectInputOption[]>(
    () => [
      {
        key: '',
        value: emptyOption,
      },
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
          series.seasons,
          series.lookupCorroboratedSeasonCount
        );
        return [
          {
            key: identity,
            value: `${
              seriesImportDisplayTitle(series) + rating + actors
            } · ${sourceDescription}${
              seasonEvidence ? ` · ${seasonEvidence.label}` : ''
            }`,
          },
        ];
      }),
    ],
    [data, emptyOption, seasonNumbers]
  );

  const observedTitleOptions = useMemo<SelectInputOption[]>(
    () => [
      {
        key: '',
        value: 'Search observed season title (manual review)',
      },
      ...seasonFolderTitleHints.map((label) => ({
        key: label,
        value: label,
      })),
    ],
    [seasonFolderTitleHints]
  );

  // A DIRECTORY title is not a verified provider alias.
  // This user action searches candidates only. It never authorizes
  // an automatically selected IMDb identity.
  const handleObservedTitleSearch = useCallback(
    ({ value }: InputChanged<string>) => {
      const requested = prepareObservedSeasonTitleSearch(
        value,
        seasonFolderTitleHints,
        seasonFolderTitleConflict,
        isQueued,
        term
      );

      if (!requested) {
        return;
      }

      updateImportSeriesItem({ id, ...requested });
      addToLookupQueue(id);
    },
    [id, isQueued, seasonFolderTitleConflict, seasonFolderTitleHints, term]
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
        manualChoice: false,
      });
      addToLookupQueue(id);
    },
    [id]
  );

  const handleSelect = useCallback(
    ({ value }: InputChanged<string>) => {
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
        <div className={styles.searchControls} title={term}>
          <LibraryImportSearchInput
            className={styles.searchInput}
            name={`seriesSearch-${id}`}
            value={term}
            status={searchStatus}
            onChange={handleSearch}
          />
          {seasonFolderTitleConflict && seasonFolderTitleHints.length ? (
            <label
              title="Search an observed season-directory title — manual selection required"
              style={{ flex: '0 0 30px', minWidth: 30 }}
            >
              <span className={styles.observedTitleLabel}>
                Search unverified season-directory title manually
              </span>
              <SelectInput<string>
                className={styles.observedTitleSelect}
                name={`seriesObservedTitle-${id}`}
                value=""
                values={observedTitleOptions}
                isDisabled={isQueued}
                onChange={handleObservedTitleSearch}
              />
            </label>
          ) : null}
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
              ? translate('AlreadyInYourLibrary')
              : selectedSeries?.title ?? lookupWarning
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
              isVerified ? styles.matchVerified : '',
              isSuggested ? styles.matchSuggested : '',
            ]
              .filter(Boolean)
              .join(' ')}
            name={`seriesMatch-${id}`}
            value={displayedIdentity}
            values={options}
            isDisabled={isQueued || !data.length}
            hasWarning={needsWarning || Boolean(!selectedSeries && data.length)}
            onChange={handleSelect}
          />
          {!selectedSeries && data.length > 0 && !isQueued ? (
            <Icon
              name={icons.INFO}
              kind={kinds.INFO}
              title="Automatic matching could not verify a unique identity. Select the correct Series manually."
            />
          ) : null}
          {isVerified && !isQueued ? (
            <Icon
              name={icons.CHECK_CIRCLE}
              kind={kinds.SUCCESS}
              title="Verified matching identity"
            />
          ) : null}
          {isSuggested && !isQueued ? (
            <Icon
              name={icons.INFO}
              kind={kinds.INFO}
              title="Suggested title — confirm the identity before importing"
            />
          ) : null}
          {lookupError && !isQueued ? (
            <Icon
              name={icons.WARNING}
              kind={kinds.WARNING}
              title={lookupError}
            />
          ) : null}
          {lookupWarning && !isQueued && !isSuggested ? (
            <Icon
              name={icons.WARNING}
              kind={kinds.WARNING}
              title={lookupWarning}
            />
          ) : null}
        </div>
      </VirtualTableRowCell>
    </>
  );
}

export default ImportSeriesSelectSeries;
