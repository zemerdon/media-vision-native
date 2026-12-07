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

// Accuracy retains today's GREEN and BLUE previews. Selection adds only
// explicitly eligible unverified choices, and never touches manual decisions.
export function applyMovieImportPreference(
  selection: boolean,
  rows: Readonly<Record<string, MovieImportRowState>>,
  imported: ReadonlySet<string>
): Record<string, MovieImportRowState> {
  return Object.fromEntries(
    Object.entries(rows).map(([path, row]) => {
      if (
        !row.lookupCompleted ||
        row.savedError ||
        row.manualChoice ||
        row.savedManualSearch ||
        imported.has(path)
      ) {
        return [path, row];
      }

      const movie = selection
        ? row.selectionMovie ?? row.firstMovie
        : row.firstMovie;
      return [
        path,
        {
          ...row,
          movie,
          selected:
            !!movie &&
            (row.checkedOverride ??
              (movie === row.movie ? row.selected : true)),
        },
      ];
    })
  );
}
