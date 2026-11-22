import React, { useCallback, useMemo, useState } from 'react';
import AddSeries from 'AddSeries/AddSeries';
import FormInputButton from 'Components/Form/FormInputButton';
import SelectInput, { SelectInputOption } from 'Components/Form/SelectInput';
import TextInput from 'Components/Form/TextInput';
import Icon from 'Components/Icon';
import LoadingIndicator from 'Components/Loading/LoadingIndicator';
import VirtualTableRowCell from 'Components/Table/Cells/VirtualTableRowCell';
import getLibraryImportDisplaySuggestion from 'Components/Table/getLibraryImportDisplaySuggestion';
import { UNVERIFIED_IMPORT_MATCH_WARNING } from 'Components/Table/libraryImportSelection';
import { icons, kinds } from 'Helpers/Props';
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
  relevantTvdbSeriesImportCandidates,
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
    seasonFolderTitleConflict,
    seasonFolderTitleHints = EMPTY_TITLE_HINTS,
  } = item ?? {};
  const [showAllCandidates, setShowAllCandidates] = useState(false);
  const term = searchTerm ?? parseSeriesImportFolder(name).term;
  const folderYear = parseSeriesImportFolder(name).year;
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
  const isTvdbList =
    allData.length > 0 &&
    allData.every((candidate) => candidate.metadataSource === 'tvdb');
  const relevantData = useMemo(
    () =>
      isTvdbList ? relevantTvdbSeriesImportCandidates(name, allData) : allData,
    [allData, isTvdbList, name]
  );
  const displaySuggestion = useMemo(
    () =>
      getLibraryImportDisplaySuggestion(
        term,
        folderYear,
        allData,
        getSeriesIdentityKey,
        (candidate) => [candidate.title],
        (candidate) => candidate.year
      ),
    [term, folderYear, allData]
  );
  // Always retain an explicitly selected identity in the displayed list,
  // even if the user collapses "other results" after manual selection.
  const data = useMemo(() => {
    if (showAllCandidates) return allData;

    const visible = [...relevantData];

    if (
      displaySuggestion &&
      !visible.some(
        (candidate) =>
          getSeriesIdentityKey(candidate) ===
          getSeriesIdentityKey(displaySuggestion)
      )
    ) {
      visible.unshift(displaySuggestion);
    }

    if (
      selectedSeries &&
      !visible.some(
        (candidate) =>
          getSeriesIdentityKey(candidate) ===
          getSeriesIdentityKey(selectedSeries)
      )
    ) {
      const selected = allData.find(
        (candidate) =>
          getSeriesIdentityKey(candidate) ===
          getSeriesIdentityKey(selectedSeries)
      );

      if (selected) {
        visible.push(selected);
      }
    }

    return visible;
  }, [
    allData,
    relevantData,
    selectedSeries,
    showAllCandidates,
    displaySuggestion,
  ]);
  const hiddenCandidates = allData.length - data.length;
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
  const suggestionLabel = displaySuggestion
    ? `Best guess — ${displaySuggestion.title}${
        displaySuggestion.year ? ` (${displaySuggestion.year})` : ''
      } · review to confirm`
    : '';

  let emptyOption = translate('NoMatchFound');

  if (data.length) {
    emptyOption = lookupHasUnresolvedIdentityConflict
      ? 'Needs review — competing identities'
      : 'Select matching title';
  } else if (hiddenCandidates) {
    emptyOption = 'No likely match — show other results';
  }

  const options = useMemo<SelectInputOption[]>(
    () => [
      {
        key: '',
        value: emptyOption,
      },
      ...(!selectedSeries && displaySuggestion
        ? [
            {
              key: '__review_suggestion__',
              value: suggestionLabel,
              disabled: true,
            },
          ]
        : []),
      ...data.flatMap((series) => {
        const identity = getSeriesIdentityKey(series);

        if (!identity) {
          return [];
        }

        const year = series.year ? ` (${series.year})` : '';
        const rating =
          series.metadataSource === 'imdb' && series.ratings?.value > 0
            ? ` · IMDb ${series.ratings.value.toFixed(1)}/10`
            : '';
        const actors = series.previewActors?.length
          ? ` · ${series.previewActors.slice(0, 3).join(', ')}`
          : '';
        const source = series.imdbId || series.tvdbId || series.tmdbId;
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
            value:
              series.title +
              year +
              rating +
              actors +
              (seasonEvidence ? ` · ${seasonEvidence.label}` : '') +
              (source ? ` · ${source}` : ''),
          },
        ];
      }),
    ],
    [
      data,
      emptyOption,
      seasonNumbers,
      selectedSeries,
      displaySuggestion,
      suggestionLabel,
    ]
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
      setShowAllCandidates(false);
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

  const handleToggleOtherMatches = useCallback(() => {
    setShowAllCandidates((previous) => !previous);
  }, []);

  const handleRefresh = useCallback(() => {
    setShowAllCandidates(false);
    updateImportSeriesItem({
      id,
      hasSearched: false,
      lookupError: undefined,
      manualChoice: false,
      forceRefresh: true,
    });
    addToLookupQueue(id);
  }, [id]);

  let displayedIdentity = '';

  if (selectedSeries) {
    displayedIdentity = getSeriesIdentityKey(selectedSeries) ?? '';
  } else if (displaySuggestion) {
    displayedIdentity = '__review_suggestion__';
  }

  return (
    <>
      <VirtualTableRowCell className={styles.search}>
        <div className={styles.searchControls} title={term}>
          <TextInput
            className={styles.searchInput}
            name={`seriesSearch-${id}`}
            value={term}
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
        {isQueued ? <LoadingIndicator size={14} /> : null}
      </VirtualTableRowCell>
      <VirtualTableRowCell className={styles.match}>
        <div
          className={styles.matchContent}
          title={selectedSeries?.title ?? lookupWarning}
        >
          <SelectInput<string>
            className={[
              styles.matchSelect,
              isVerified ? styles.matchVerified : '',
              isSuggested ? styles.matchSuggested : '',
            ]
              .filter(Boolean)
              .join(' ')}
            name={`seriesMatch-${id}`}
            value={displayedIdentity}
            values={options}
            isDisabled={isQueued || !data.length}
            hasWarning={
              needsWarning || Boolean(!selectedSeries && displaySuggestion)
            }
            onChange={handleSelect}
          />
          {!selectedSeries && displaySuggestion && !isQueued ? (
            <Icon
              name={icons.INFO}
              kind={kinds.INFO}
              title="Best guess only. Open Match and select a verified identity to confirm."
            />
          ) : null}
          {hiddenCandidates > 0 ? (
            <button
              type="button"
              className={styles.showOtherMatches}
              title={
                showAllCandidates
                  ? 'Hide unrelated or distant-year TVDB search results'
                  : `Show ${hiddenCandidates} other TVDB search results for manual selection`
              }
              aria-label={
                showAllCandidates ? 'Hide other results' : 'Show other results'
              }
              onClick={handleToggleOtherMatches}
            >
              {showAllCandidates ? 'Less' : `+${hiddenCandidates}`}
            </button>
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
