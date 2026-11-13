/**
 * Shared PURE library-import preselection mechanics.
 *
 * The current UI exposes only one selection behaviour: preselect the first usable
 * result from the manager-owned primary lookup, or an already configured
 * independent provider for THAT SAME manager. The Series and Movies
 * operational configurations must never be borrowed across managers.
 *
 * This does not assert that the identity is verified, and never imports
 * anything until the operator separately confirms the import.
 */
/**
 * Strict remains a fully supported INTERNAL policy for future reintroduction.
 * No UI selector exposes it. Each manager independently defaults to 'all'.
 */
export type LibraryImportMatchingMode = 'strict' | 'all';
export const DEFAULT_LIBRARY_IMPORT_MATCHING_MODE: LibraryImportMatchingMode =
  'all';

export const UNVERIFIED_IMPORT_MATCH_WARNING =
  'Suggested first search result has not been independently verified — ' +
  'review the identity before importing.';

export function chooseLibraryImportMatch<T>(
  mode: LibraryImportMatchingMode,
  strictMatch: T | undefined,
  primaryCandidates: readonly T[],
  hasUsableIdentity: (candidate: T) => boolean,
  sameManagerIndependentCandidates: readonly T[] = []
): T | undefined {
  // Strict remains available internally, but is not selectable in the UI.
  // The default 'all' mode must never skip hard-excluded Series candidates
  // because callers supply their already verified-eligible candidate lists.
  if (mode === 'strict') {
    return strictMatch;
  }

  // Match Everything must not throw away a separately VERIFIED identity
  // merely because an unverified rival is ranked first by the provider.
  // The manager already applied season and identity hard exclusions.
  if (
    strictMatch &&
    hasUsableIdentity(strictMatch) &&
    (primaryCandidates.includes(strictMatch) ||
      sameManagerIndependentCandidates.includes(strictMatch))
  ) {
    return strictMatch;
  }

  return (
    primaryCandidates.find(hasUsableIdentity) ??
    sameManagerIndependentCandidates.find(hasUsableIdentity)
  );
}

/** Compare provider IDs, not title strings or object references.
 * Keep verification status visible even though it no longer controls
 * whether a candidate is initially preselected. */
export function isPermissiveMatchUnverified<T>(
  selected: T | undefined,
  verified: T | undefined,
  identityKey: (candidate: T) => string | number | undefined | null
): boolean {
  if (!selected) {
    return false;
  }

  const selectedKey = identityKey(selected);
  const verifiedKey = verified ? identityKey(verified) : undefined;
  return !selectedKey || !verifiedKey || selectedKey !== verifiedKey;
}
