import { LibraryImportMatchingMode } from 'Components/Table/libraryImportMatchingMode';
import { MovieImportRowState } from './MovieLibraryImportRow';

/**
 * Movie results persist in the parent because lookup rows become idle
 * after processing. Reapply already completed outcomes immediately when
 * changing the Movies-only matching mode; never force a new provider
 * request and never overwrite the user's explicit manual identity.
 */
export function applyMovieImportMatchingMode(
  matchingMode: LibraryImportMatchingMode,
  rows: Readonly<Record<string, MovieImportRowState>>,
  imported: ReadonlySet<string>
): Record<string, MovieImportRowState> {
  return Object.fromEntries(
    Object.entries(rows).map(([path, row]) => {
      if (!row.lookupCompleted || row.manualChoice || imported.has(path)) {
        return [path, row];
      }

      const movie = matchingMode === 'all' ? row.firstMovie : row.strictMovie;

      return [path, { ...row, movie, selected: !!movie }];
    })
  );
}
