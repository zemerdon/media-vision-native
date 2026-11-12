/**
 * Library Import matching preference is per manager and per import screen.
 * It is never a global metadata-provider setting and never authorizes
 * importing files. Shared selection mechanics are pure and manager-agnostic.
 */
export type LibraryImportMatchingMode = 'strict' | 'all';

export const LIBRARY_IMPORT_MATCH_MODE_OPTIONS = [
  { key: 'strict', value: 'Strict matching' },
  { key: 'all', value: 'Match everything' },
];

export const UNVERIFIED_IMPORT_MATCH_WARNING =
  'Match everything: first search result preselected without identity ' +
  'verification — review before importing.';

/**
 * Strict only uses the independently assessed candidate.
 * Match everything resembles Sonarr's first-result preselection: if a
 * manager-owned primary lookup returns a usable candidate, offer its first
 * match regardless of title/year/season confidence. When the primary
 * has no usable result, an already configured independent provider owned
 * by THAT SAME manager can offer its first usable result instead. This is not a claim
 * that every folder has any usable result, or that the match is correct.
 */
export function chooseLibraryImportMatch<T>(
  mode: LibraryImportMatchingMode,
  strictMatch: T | undefined,
  primaryCandidates: readonly T[],
  hasUsableIdentity: (candidate: T) => boolean,
  sameManagerIndependentCandidates: readonly T[] = []
): T | undefined {
  return mode === 'all'
    ? primaryCandidates.find(hasUsableIdentity) ??
        sameManagerIndependentCandidates.find(hasUsableIdentity)
    : strictMatch;
}

/** A permissive pick is unverified only when Strict did not accept this identity.
 * Compare stable provider identity keys, not object reference or title text. */
export function isPermissiveMatchUnverified<T>(
  selected: T | undefined,
  strict: T | undefined,
  identityKey: (candidate: T) => string | number | undefined | null
): boolean {
  if (!selected) {
    return false;
  }

  const selectedKey = identityKey(selected);
  const strictKey = strict ? identityKey(strict) : undefined;
  return !selectedKey || !strictKey || selectedKey !== strictKey;
}
