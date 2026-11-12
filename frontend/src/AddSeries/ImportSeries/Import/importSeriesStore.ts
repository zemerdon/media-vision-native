import { useEffect } from 'react';
import { create } from 'zustand';
import { useShallow } from 'zustand/react/shallow';
import AddSeries from 'AddSeries/AddSeries';
import { useAddSeriesOptions } from 'AddSeries/addSeriesOptionsStore';
import {
  chooseLibraryImportMatch,
  isPermissiveMatchUnverified,
  LibraryImportMatchingMode,
  UNVERIFIED_IMPORT_MATCH_WARNING,
} from 'Components/Table/libraryImportMatchingMode';
import { UnmappedFolder } from 'RootFolder/useRootFolders';
import Series, { SeriesMonitor, SeriesType } from 'Series/Series';
import { getSeriesIdentityKey } from 'Series/useExistingSeries';
import { parseSeriesImportFolder } from './seriesImportMatching';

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
  seasonFolderYearConflict?: boolean;
  seasonFolderTitleConflict?: boolean;
  /** Read-only manual-review hints; never automatic title aliases. */
  seasonFolderTitleHints?: string[];
  seasonFolder: boolean;
  selectedSeries?: Series;
  /** The strict decision is retained when switching matching modes. */
  strictSelectedSeries?: Series;
  strictLookupWarning?: string;
  seriesType: SeriesType;
  name: string;
  hasSearched: boolean;
  searchTerm?: string;
  lookupResults?: AddSeries[];
  lookupError?: string;
  lookupWarning?: string;
  manualChoice?: boolean;
  forceRefresh?: boolean;
}

interface ImportSeriesState {
  items: Record<string, ImportSeriesItem>;
  lookupQueue: string[];
  isProcessing: boolean;
  matchingMode: LibraryImportMatchingMode;
}

const defaultState: ImportSeriesState = {
  items: {},
  lookupQueue: [],
  isProcessing: false,
  matchingMode: 'strict',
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

      for (const unmappedFolder of unmappedFolders) {
        if (!next[unmappedFolder.id]) {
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

      return added ? { items: next } : state;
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

export const useImportSeriesMatchingMode = () =>
  importSeriesStore((state) => state.matchingMode);

/**
 * Reapply the stored decisions to EVERY searched Series row, including
 * rows unmounted by react-window. Never override an explicit manual choice.
 * No provider request, import operation or media modification occurs.
 */
export const setImportSeriesMatchingMode = (
  matchingMode: LibraryImportMatchingMode
) => {
  importSeriesStore.setState((state) => {
    if (state.matchingMode === matchingMode) {
      return state;
    }

    const items = { ...state.items };

    for (const [id, item] of Object.entries(items)) {
      if (item.hasSearched && !item.manualChoice && !item.lookupError) {
        const selectedSeries = chooseLibraryImportMatch(
          matchingMode,
          item.strictSelectedSeries,
          item.lookupResults ?? [],
          (candidate) => !!getSeriesIdentityKey(candidate)
        );

        items[id] = {
          ...item,
          selectedSeries,
          lookupWarning:
            matchingMode === 'all' &&
            isPermissiveMatchUnverified(
              selectedSeries,
              item.strictSelectedSeries,
              getSeriesIdentityKey
            )
              ? UNVERIFIED_IMPORT_MATCH_WARNING
              : item.strictLookupWarning,
        };
      }
    }

    return { items, matchingMode };
  });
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

    return { isProcessing: true, lookupQueue: items };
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
