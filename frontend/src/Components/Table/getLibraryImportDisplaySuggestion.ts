/**
 * Presentation-only best guess for an unconfirmed Library Import row.
 * Do not treat it as a selected canonical identity or import permission.
 * The two managers supply their own already-fetched candidate lists.
 */
function normalizedTitle(title: string): string {
  return title
    .normalize('NFKD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/&/g, ' and ')
    .replace(/[^\p{L}\p{N}]+/gu, '')
    .toLowerCase();
}

export default function getLibraryImportDisplaySuggestion<T>(
  term: string,
  expectedYear: number | undefined,
  candidates: readonly T[],
  getIdentity: (candidate: T) => string | undefined,
  getNames: (candidate: T) => (string | undefined)[],
  getYear: (candidate: T) => number | undefined
): T | undefined {
  const key = normalizedTitle(term);
  let best: T | undefined = undefined;
  let bestScore = -1;

  candidates.forEach((candidate) => {
    if (!getIdentity(candidate)) {
      return;
    }

    const exactName = Boolean(
      key &&
        getNames(candidate).some(
          (name) => name && normalizedTitle(name) === key
        )
    );
    const year = getYear(candidate);
    // Year evidence ranks the suggestion but cannot approve it.
    const score =
      Number(exactName) * 4 +
      Number(Boolean(expectedYear && year === expectedYear)) * 2;

    if (score > bestScore) {
      bestScore = score;
      best = candidate;
    }
  });

  return best;
}
