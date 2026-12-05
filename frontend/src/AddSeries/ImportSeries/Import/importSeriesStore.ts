import { useEffect } from 'react';
import { create } from 'zustand';
import { useShallow } from 'zustand/react/shallow';
import AddSeries from 'AddSeries/AddSeries';
import { useAddSeriesOptions } from 'AddSeries/addSeriesOptionsStore';
import {
  chooseLibraryImportMatch,
  DEFAULT_LIBRARY_IMPORT_MATCHING_MODE,
  isPermissiveMatchUnverified,
  LibraryImportMatchingMode,
  UNVERIFIED_IMPORT_MATCH_WARNING,
} from 'Components/Table/libraryImportSelection';
import { UnmappedFolder } from 'RootFolder/useRootFolders';
import Series, { SeriesMonitor, SeriesType } from 'Series/Series';
import { getSeriesIdentityKey } from 'Series/useExistingSeries';
import {
  exceedsVerifiedSeriesSeasonCount,
  filterSeriesImportCandidatesByVerifiedSeasons,
  parseSeriesImportFolder,
  visibleSeriesImportCandidates,
} from './seriesImportMatching';

export interface UnamppedFolderItem extends UnmappedFolder {
  id: string;
}

export interface ImportSeriesItem {
  id: string;
  monitor: SeriesMonitor;
  path: string;
  qualityProfileId: number;
  relativePath: string;
  /** Read-only direct child directory evidence, never a file count. */
  seasonNumbers?: number[];
  seasonFolderYear?: number | null;
  seasonFolderYearLabelCount?: number;
  seasonFolderEpisodeLabelCount?: number;
  seasonFolderEpisodeIdentityLabels?: string[];
  seasonFolderYearConflict?: boolean;
  seasonFolderTitleConflict?: boolean;
  seasonFolderEvidenceIncomplete?: boolean;
  /** Read-only manual-review hints; never automatic title aliases. */
  seasonFolderTitleHints?: string[];
  seasonFolderIdentityLabels?: string[];
  seasonFolderIdentityDatedSeasonCount?: number;
  seasonFolder: boolean;
  selectedSeries?: Series;
  /** Independent identity assessment retained for warnings and diagnostics. */
  strictSelectedSeries?: Series;
  /** Hard ambiguity that Match Everything must never auto-resolve. */
  lookupHasUnresolvedIdentityConflict?: boolean;
  strictLookupWarning?: string;
  seriesType: SeriesType;
  name: string;
  hasSearched: boolean;
  searchTerm?: string;
  lookupResults?: AddSeries[];
  lookupError?: string;
  lookupWarning?: string;
  lookupDecisionStatus?: string;
  lookupDecisionReason?: string;
  lookupReviewEvidence?: string[];
  manualChoice?: boolean;
  forceRefresh?: boolean;
  retainedSelection?: boolean;
}

interface ImportSeriesState {
  items: Record<string, ImportSeriesItem>;
  lookupQueue: string[];
  isProcessing: boolean;
  /** Internal policy only: not exposed in the import UI. */
  matchingMode: LibraryImportMatchingMode;
}

const defaultState: ImportSeriesState = {
  items: {},
  lookupQueue: [],
  isProcessing: false,
  matchingMode: DEFAULT_LIBRARY_IMPORT_MATCHING_MODE,
};

const importSeriesStore = create<ImportSeriesState>()(() => defaultState);

export const useEnsureImportSeriesItems = (
  unmappedFolders: UnamppedFolderItem[]
) => {
  const { monitor, qualityProfileId, seriesType, seasonFolder } =
    useAddSeriesOptions();

  useEffect(() => {
    // Initialize all folders in one transaction, not O(n²) store updates.
    importSeriesStore.setState((state) => {
      let added = false;
      const next = { ...state.items };
      const currentIds = new Set(unmappedFolders.map((folder) => folder.id));

      for (const id of Object.keys(next)) {
        if (!currentIds.has(id)) {
          delete next[id];
          added = true;
        }
      }

      for (const unmappedFolder of unmappedFolders) {
        const existing = next[unmappedFolder.id];

        if (
          !existing ||
          existing.path !== unmappedFolder.path ||
          JSON.stringify(existing.seasonNumbers) !==
            JSON.stringify(unmappedFolder.seasonNumbers) ||
          existing.seasonFolderYear !== unmappedFolder.seasonFolderYear ||
          existing.seasonFolderYearLabelCount !==
            unmappedFolder.seasonFolderYearLabelCount ||
          existing.seasonFolderEpisodeLabelCount !==
            unmappedFolder.seasonFolderEpisodeLabelCount ||
          JSON.stringify(existing.seasonFolderEpisodeIdentityLabels) !==
            JSON.stringify(unmappedFolder.seasonFolderEpisodeIdentityLabels) ||
          existing.seasonFolderIdentityDatedSeasonCount !==
            unmappedFolder.seasonFolderIdentityDatedSeasonCount ||
          JSON.stringify(existing.seasonFolderIdentityLabels) !==
            JSON.stringify(unmappedFolder.seasonFolderIdentityLabels) ||
          existing.seasonFolderEvidenceIncomplete !==
            unmappedFolder.seasonFolderEvidenceIncomplete ||
          existing.seasonFolderTitleConflict !==
            unmappedFolder.seasonFolderTitleConflict ||
          existing.seasonFolderYearConflict !==
            unmappedFolder.seasonFolderYearConflict
        ) {
          next[unmappedFolder.id] = {
            ...unmappedFolder,
            monitor,
            qualityProfileId,
            seriesType,
            seasonFolder,
            hasSearched: false,
            searchTerm: parseSeriesImportFolder(unmappedFolder.name).term,
            lookupResults: [],
          };
          added = true;
        }
      }

      return added
        ? {
            items: next,
            lookupQueue: state.lookupQueue.filter((id) => currentIds.has(id)),
          }
        : state;
    });
  }, [unmappedFolders, monitor, qualityProfileId, seriesType, seasonFolder]);
};

export const updateImportSeriesItem = (
  itemData: Partial<ImportSeriesItem> & Pick<ImportSeriesItem, 'id'>
) => {
  importSeriesStore.setState((state) => {
    const existingItem = state.items[itemData.id];

    if (existingItem) {
      return {
        items: {
          ...state.items,
          [itemData.id]: {
            ...existingItem,
            ...itemData,
          },
        },
      };
    }

    return state;
  });
};

export const removeImportSeriesItemByPath = (path: string) => {
  importSeriesStore.setState((state) => {
    const item = Object.values(state.items).find((i) => i.path === path);

    if (!item) {
      return state;
    }

    const { [item.id]: removed, ...items } = state.items;

    return { items };
  });
};

/**
 * Internal policy switch retained for future use and regression coverage.
 * The current Series importer exposes no user-facing mode control and
 * defaults to Match Everything. Reevaluate all searched/offscreen rows
 * without provider writes or resetting explicit manual selections.
 */
export const useImportSeriesMatchingMode = () =>
  importSeriesStore((state) => state.matchingMode);

export const setImportSeriesMatchingMode = (
  matchingMode: LibraryImportMatchingMode
) => {
  importSeriesStore.setState((state) => {
    if (state.matchingMode === matchingMode) {
      return state;
    }

    const items = { ...state.items };

    Object.entries(items)
      .filter(
        ([, item]) =>
          item.hasSearched &&
          !item.manualChoice &&
          !item.lookupError &&
          !item.lookupDecisionStatus
      )
      .forEach(([id, item]) => {
        const observed = item.seasonFolderTitleConflict
          ? []
          : item.seasonNumbers ?? [];
        const eligible = filterSeriesImportCandidatesByVerifiedSeasons(
          item.lookupResults ?? [],
          [],
          observed
        ).primary;
        const strict = item.strictSelectedSeries;
        // A cached strict candidate is not permission to override a hard
        // physical or competing-IMDb identity veto on an offscreen row.
        // Manual choices were already excluded above and remain untouched.
        const strictEligible =
          !item.lookupHasUnresolvedIdentityConflict &&
          strict &&
          !(
            strict.metadataSource === 'imdb' &&
            exceedsVerifiedSeriesSeasonCount(strict, observed)
          )
            ? strict
            : undefined;
        const suggestions = visibleSeriesImportCandidates(
          item.name,
          eligible,
          observed,
          item,
          item.searchTerm
        );
        // Only a previously verified, still-visible identity can be selected.
        const preferred =
          strictEligible &&
          suggestions.some(
            (candidate) =>
              getSeriesIdentityKey(candidate) ===
              getSeriesIdentityKey(strictEligible)
          )
            ? chooseLibraryImportMatch(
                matchingMode,
                strictEligible,
                suggestions,
                (candidate) => !!getSeriesIdentityKey(candidate)
              )
            : undefined;
        const selectedSeries =
          preferred &&
          strictEligible &&
          getSeriesIdentityKey(preferred) ===
            getSeriesIdentityKey(strictEligible)
            ? preferred
            : undefined;
        items[id] = {
          ...item,
          selectedSeries,
          strictSelectedSeries: strictEligible,
          lookupResults: eligible,
          lookupWarning:
            matchingMode === 'all' &&
            isPermissiveMatchUnverified(
              selectedSeries,
              strictEligible,
              getSeriesIdentityKey
            )
              ? UNVERIFIED_IMPORT_MATCH_WARNING
              : item.strictLookupWarning,
        };
      });

    return { items, matchingMode };
  });
};

const savedSessions = new Map<number, Record<string, ImportSeriesItem>>();

export const restoreImportSeriesSession = (rootId: number) => {
  importSeriesStore.setState({
    ...defaultState,
    items: savedSessions.get(rootId) ?? {},
  });
};

export const saveImportSeriesSession = (
  rootId: number,
  selectedIds: readonly string[]
) => {
  const selected = new Set(selectedIds);
  const state = importSeriesStore.getState();
  savedSessions.set(
    rootId,
    Object.fromEntries(
      Object.entries(state.items).map(([id, item]) => [
        id,
        { ...item, retainedSelection: selected.has(id) },
      ])
    )
  );
  importSeriesStore.setState(defaultState);
};

export const clearImportSeries = () => {
  importSeriesStore.setState(defaultState);
};

export const startProcessing = () => {
  importSeriesStore.setState((state) => {
    const items = Object.values(state.items).reduce<string[]>((acc, item) => {
      if (!item.hasSearched) {
        acc.push(item.id);
      }

      return acc;
    }, []);

    return { isProcessing: items.length > 0, lookupQueue: items };
  });
};

export const stopProcessing = () => {
  importSeriesStore.setState({ isProcessing: false, lookupQueue: [] });
};

export const addToLookupQueue = (id: string) => {
  importSeriesStore.setState((state) => ({
    lookupQueue: state.lookupQueue.includes(id)
      ? state.lookupQueue
      : [...state.lookupQueue, id],
  }));
};

export const removeFromLookupQueue = (id: string) => {
  importSeriesStore.setState((state) => ({
    lookupQueue: state.lookupQueue.filter((queuedId) => queuedId !== id),
  }));
};

export const useActiveSeriesLookupIds = () =>
  importSeriesStore(useShallow((state) => state.lookupQueue.slice(0, 3)));

export const useIsCurrentLookupQueueItem = (id: string) => {
  return importSeriesStore((state) =>
    state.lookupQueue.slice(0, 3).includes(id)
  );
};

export const useIsCurrentedItemQueued = (id: string) => {
  return importSeriesStore((state) => state.lookupQueue.includes(id));
};

export const useLookupQueueHasItems = () => {
  return importSeriesStore((state) => state.lookupQueue.length > 0);
};

export const useImportSeriesItem = (id: string) => {
  return importSeriesStore((state) => state.items[id]);
};

export const useImportSeriesItems = () => {
  return importSeriesStore(useShallow((state) => Object.values(state.items)));
};

export const getImportSeriesItems = (ids: string[]) => {
  const state = importSeriesStore.getState();

  return ids.reduce<ImportSeriesItem[]>((acc, id) => {
    const item = state.items[id];

    if (item != null) {
      acc.push(item);
    }

    return acc;
  }, []);
};
