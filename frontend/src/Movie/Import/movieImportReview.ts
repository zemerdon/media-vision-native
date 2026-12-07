import type { MovieImportRowState } from './MovieLibraryImportRow';

// A deliberate manual match is still part of the review workflow until
// import succeeds. Checking or unchecking the row must not hide it.
export function isMovieImportReviewRow(
  row: Pick<
    MovieImportRowState,
    'movie' | 'strictMovie' | 'manualChoice' | 'savedManualSearch'
  >
): boolean {
  return (
    !row.movie ||
    Boolean(row.manualChoice || row.savedManualSearch) ||
    !row.strictMovie
  );
}
