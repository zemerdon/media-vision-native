import { LibraryImportMatchingMode } from 'Components/Table/libraryImportSelection';
import { MovieImportRowState } from './MovieLibraryImportRow';

/**
 * INTERNAL-only helper retained for reintroducing a Movie import mode
 * control later. The current UI always defaults to Match Everything.
 * Already processed rows may be reselected without new provider requests,
 * writing media, or borrowing any Series operational state.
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
