import Series from 'Series/Series';
import {
  diagnoseSeriesImportMatch,
  parseSeriesImportFolder,
} from './Import/seriesImportMatching';

export interface SeriesTitleReviewCandidate {
  title: string;
  year: number;
  imdbId?: string;
  tvdbId?: number;
  confidence: 'verified' | 'perfect' | 'suggested';
}

// The same read-only physical folder parser and confidence diagnostics used
// in Library Import. This is only a suggested selection: NEVER an ID write.
export function selectSeriesTitleReviewMatch<
  T extends SeriesTitleReviewCandidate
>(
  folderName: string,
  candidates: T[],
  provider: 'imdb' | 'tvdb'
): T | undefined {
  const diagnostic = diagnoseSeriesImportMatch(
    folderName,
    candidates.map(
      (candidate) =>
        ({
          title: candidate.title,
          year: candidate.year,
          imdbId: candidate.imdbId ?? '',
          tvdbId: candidate.tvdbId ?? 0,
          metadataSource: provider,
          seasons: [],
        } as unknown as Series)
    )
  );

  if (diagnostic.selected) {
    const matched = candidates.filter((candidate) =>
      provider === 'imdb'
        ? candidate.imdbId === diagnostic.selected?.imdbId
        : candidate.tvdbId === diagnostic.selected?.tvdbId
    );

    if (matched.length === 1) {
      return matched[0];
    }
  }

  // Cross-verified provider identity is stronger than a fuzzy title.
  const verified = candidates.filter(
    (candidate) => candidate.confidence === 'verified'
  );

  if (verified.length === 1) {
    return verified[0];
  }

  const perfect = candidates.filter(
    (candidate) => candidate.confidence === 'perfect'
  );
  return perfect.length === 1 ? perfect[0] : undefined;
}

export function seriesTitleReviewSearchTerm(folderName: string): string {
  return parseSeriesImportFolder(folderName).term;
}

export function seriesTitleReviewTitlesAgree(
  folderName: string,
  providerTitle: string
): boolean {
  const normalize = (title: string) =>
    title
      .normalize('NFKD')
      .replace(/[\u0300-\u036f]/g, '')
      .replace(/[^\p{L}\p{N}]+/gu, '')
      .toLocaleLowerCase();

  return (
    !!providerTitle &&
    normalize(seriesTitleReviewSearchTerm(folderName)) ===
      normalize(providerTitle)
  );
}

export function seriesTitleReviewStatus(
  currentId: string,
  selectedId: string,
  confidence?: string,
  lookupFailed = false,
  lookedUp = false
): string {
  if (lookupFailed) {
    return 'Lookup failed';
  }

  if (!lookedUp) {
    return 'Checking';
  }

  if (currentId && selectedId && currentId !== selectedId) {
    return 'Conflict — review';
  }

  if (!currentId) {
    if (!selectedId) {
      return 'Missing ID';
    }

    if (confidence === 'verified') {
      return 'Missing ID · Verified candidate';
    }

    if (confidence === 'perfect') {
      return 'Missing ID · Perfect match';
    }

    return 'Missing ID · Suggested';
  }

  if (!selectedId) {
    return 'Unverified';
  }

  if (confidence === 'verified') {
    return 'Verified';
  }

  if (confidence === 'perfect') {
    return 'Perfect match';
  }

  return 'Unverified';
}

export function seriesTitleReviewConfidenceLabel(
  confidence: SeriesTitleReviewCandidate['confidence']
): string {
  if (confidence === 'verified') {
    return 'Verified';
  }

  if (confidence === 'perfect') {
    return 'Perfect match';
  }

  return 'Suggested';
}

// A populated provider identity is a completed link for the normal work
// queue, not proof of independent verification. Already-linked titles remain
// inspectable via an explicit audit option, without automatic provider calls.
export function seriesTitleReviewHasLinkedId(
  row: { imdbId?: string | null; tvdbId?: number | null },
  provider: 'imdb' | 'tvdb'
): boolean {
  return provider === 'imdb' ? !!row.imdbId?.trim() : (row.tvdbId ?? 0) > 0;
}
