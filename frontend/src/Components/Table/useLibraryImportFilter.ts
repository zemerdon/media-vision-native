import { useCallback, useState } from 'react';
import {
  LibraryImportFilter,
  libraryImportFilters,
} from './libraryImportFilter';

export default function useLibraryImportFilter(manager: 'series' | 'movie') {
  const storageKey = `mv-${manager}-library-import-show`;
  const [filter, setFilter] = useState<LibraryImportFilter>(() => {
    try {
      const saved = localStorage.getItem(storageKey);
      return (
        libraryImportFilters.find((item) => item.key === saved)?.key ?? 'all'
      );
    } catch {
      return 'all';
    }
  });
  const change = useCallback(
    (value: LibraryImportFilter) => {
      setFilter(value);

      try {
        localStorage.setItem(storageKey, value);
      } catch {
        // Presentation only; disabled storage must not block import.
      }
    },
    [storageKey]
  );

  return [filter, change] as const;
}
