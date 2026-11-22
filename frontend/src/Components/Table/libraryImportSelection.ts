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

/**
 * A full provider result page does not prove that the next page has no
 * indistinguishable IMDb identities. A result selected by separate
 * same-manager independent confirmation is still eligible; only an
 * unresolved incomplete-page diagnostic prevents automatic preselection.
 * Pure safety policy shared by the two operationally independent managers.
 */
export function hasUnverifiedImportCandidatePage(reason?: string): boolean {
  return reason === 'incomplete_candidate_page';
}

/**
 * Independent same-manager provider disagreement is never evidence that
 * the first primary result is correct. For Series, a plausible adjacent
 * or unknown-year competing TVDB identity is equally unresolved.
 * This pure policy owns no provider settings and performs no lookup.
 */
export function hasBlockingIndependentImportIdentityConflict(
  reason?: string
): boolean {
  return (
    reason === 'independent_identity_conflict' ||
    reason === 'independent_identity_year_ambiguous'
  );
}

/**
 * Only two independently known premiere years can contradict each other.
 * Missing, placeholder, malformed or far-future provider years are UNKNOWN,
 * never evidence that a folder's explicit year is wrong. No title-specific
 * rules: a known mismatch leaves an operator-visible manual identity choice.
 */
export function hasKnownImportPremiereYearContradiction(
  observedYear?: number | null,
  candidateYear?: number | null
): boolean {
  const isValid = (year?: number | null): year is number =>
    typeof year === 'number' &&
    Number.isInteger(year) &&
    year >= 1800 &&
    year <= new Date().getFullYear() + 2;

  return (
    isValid(observedYear) &&
    isValid(candidateYear) &&
    observedYear !== candidateYear
  );
}

export function withholdKnownImportYearMismatch<
  T extends { year?: number | null }
>(candidate: T | undefined, observedYear?: number | null): T | undefined {
  return hasKnownImportPremiereYearContradiction(observedYear, candidate?.year)
    ? undefined
    : candidate;
}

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
