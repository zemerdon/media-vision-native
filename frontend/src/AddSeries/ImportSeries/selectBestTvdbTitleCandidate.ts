interface Candidate {
  tvdbId: number;
  title: string;
  year: number;
  verificationToken: string;
}

interface CandidateResponse {
  title?: string;
  imdbTitle?: string;
  imdbYear?: number;
  candidates?: Candidate[];
}

function normalizeTitle(title?: string): string {
  return (title ?? '').trim().replace(/\s+/g, ' ').toLocaleLowerCase();
}

/**
 * A selection is only a preview, never permission to convert Series.
 * The backend has already constrained candidates to the same IMDb identity
 * and validated provider years, and the confirmation endpoint re-verifies
 * the token before any source change.
 *
 * Do not guess between competing TVDb identities. Exact title+year ties
 * remain unselected, and approximate title similarity is deliberately not
 * sufficient to approve an identity.
 */
export default function selectBestTvdbTitleCandidate({
  title,
  imdbTitle,
  imdbYear,
  candidates = [],
}: CandidateResponse): number {
  const safe = candidates.filter(
    (candidate) => candidate.tvdbId > 0 && !!candidate.verificationToken
  );

  if (safe.length === 1) {
    return safe[0].tvdbId;
  }

  if (safe.length === 0) {
    return 0;
  }

  const withYear = safe.filter(
    (candidate) =>
      !!imdbYear &&
      imdbYear > 0 &&
      candidate.year > 0 &&
      candidate.year === imdbYear
  );

  const selectedIds = new Set<number>();

  for (const name of [title, imdbTitle]) {
    const expected = normalizeTitle(name);

    if (expected) {
      const exact = withYear.filter(
        (candidate) => normalizeTitle(candidate.title) === expected
      );

      if (exact.length > 1) {
        return 0;
      }

      if (exact.length === 1) {
        selectedIds.add(exact[0].tvdbId);
      }
    }
  }

  // The local title and IMDb title must not each suggest a different
  // candidate, even if both individually look exact.
  return selectedIds.size === 1 ? [...selectedIds][0] : 0;
}
