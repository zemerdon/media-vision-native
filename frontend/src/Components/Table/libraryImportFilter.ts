export const libraryImportFilters = [
  { key: 'all', value: 'All Titles' },
  { key: 'review', value: 'Review Only' },
  { key: 'matched', value: 'Matched Only' },
  { key: 'unmatched', value: 'Unmatched Only' },
  { key: 'pending', value: 'Unprocessed Only' },
  { key: 'selected', value: 'Selected Only' },
  { key: 'unselected', value: 'Unselected Only' },
] as const;

export type LibraryImportFilter = (typeof libraryImportFilters)[number]['key'];

export interface LibraryImportFilterStatus {
  processed: boolean;
  matched: boolean;
  review: boolean;
  selected: boolean;
}

export function matchesLibraryImportFilter(
  filter: LibraryImportFilter,
  status: LibraryImportFilterStatus
): boolean {
  switch (filter) {
    case 'review':
      return status.processed && status.review;
    case 'matched':
      return status.matched;
    case 'unmatched':
      return status.processed && !status.matched;
    case 'pending':
      return !status.processed;
    case 'selected':
      return status.selected;
    case 'unselected':
      return !status.selected;
    default:
      return true;
  }
}
