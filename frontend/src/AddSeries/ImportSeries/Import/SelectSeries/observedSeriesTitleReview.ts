/**
 * An unverified physical season-folder title can be searched by a human.
 * This is NEVER permission to auto-choose a Series identity.
 * No provider call, database write, or access to Movies state occurs here.
 */
export function prepareObservedSeasonTitleSearch(
  title: string,
  hints: readonly string[] | undefined,
  titleConflict: boolean | undefined,
  isQueued: boolean,
  currentTerm: string
) {
  if (
    titleConflict !== true ||
    isQueued ||
    !hints?.includes(title) ||
    !title ||
    title.length > 120
  ) {
    return undefined;
  }

  return {
    searchTerm: title,
    hasSearched: false as const,
    selectedSeries: undefined,
    lookupResults: [],
    lookupError: undefined,
    lookupWarning: undefined,
    manualChoice: true as const,
    forceRefresh: title === currentTerm,
  };
}
