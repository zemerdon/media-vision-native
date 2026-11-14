import Movie from 'Movie/Movie';

export function parseMovieImportFolder(folderName: string) {
  const currentYear = new Date().getFullYear();
  const yearMatches = [
    ...folderName.matchAll(/(?:^|[\s._[(])((?:18|19|20)\d{2})(?=$|[\s._\])])/g),
  ];
  // Bare numeric movie titles, e.g. 1917 or 2012, retain their names.
  const yearMatch = yearMatches
    .reverse()
    .find(
      (match) =>
        match.index !== undefined &&
        match.index > 0 &&
        Number(match[1]) <= currentYear + 2
    );
  const title =
    yearMatch && yearMatch.index !== undefined
      ? folderName.slice(0, yearMatch.index)
      : folderName;
  const clean = title
    .replace(/[._]+/g, ' ')
    .replace(/\s+/g, ' ')
    .replace(/[-\s([]+$/g, '')
    .trim();
  // Strip only trailing edition labels, never a real leading movie name.
  const withoutEdition = clean.replace(
    /\s+(?:DC|EXTENDED(?: CUT)?|DIRECTORS? CUT|UNRATED(?: EDITION)?|THEATRICAL(?: CUT)?|REMASTERED)\s*$/i,
    ''
  );

  return {
    term: withoutEdition || clean || folderName.trim(),
    year: yearMatch ? Number(yearMatch[1]) : undefined,
  };
}

const canonical = (title: string) =>
  title
    .normalize('NFKD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/&/g, ' and ')
    .replace(/[^\p{L}\p{N}]+/gu, '')
    .toLowerCase();

export function findConfidentMovieImportMatch(
  folderName: string,
  movies: readonly Movie[]
) {
  const { term, year } = parseMovieImportFolder(folderName);
  const normalizedTerm = canonical(term);

  // An empty normalized key is not evidence that two different titles
  // are equal, even if their years and IMDb IDs appear to agree.
  if (!normalizedTerm) {
    return undefined;
  }

  const exact = movies.filter(
    (movie) =>
      (!year || movie.year === year) &&
      [movie.title, movie.originalTitle].some(
        (candidate) => candidate && canonical(candidate) === normalizedTerm
      )
  );
  return exact.length === 1 ? exact[0] : undefined;
}

/**
 * One exact title/year can name multiple independent IMDb productions.
 * Neither provider ranking nor Match Everything is permission to silently
 * choose one when the other is indistinguishable from folder evidence.
 * Distinct IDs only: repeated responses for the SAME IMDb ID are not rivals.
 */
export function hasConflictingMovieImportIdentities(
  folderName: string,
  movies: readonly Movie[]
): boolean {
  const { term, year } = parseMovieImportFolder(folderName);
  const titleKey = canonical(term);
  if (!titleKey) {
    return false;
  }

  const ids = new Set<string>();
  for (const movie of movies) {
    const key = movie.imdbId?.trim().toLowerCase();
    if (!key || !/^tt\d{7,}$/.test(key)) {
      continue;
    }

    // When the folder explicitly identifies a year, multiple distinct
    // IMDb productions sharing that year are unsafe, even if a provider
    // lists one under an alternate regional/working title. This veto
    // affects only a small ambiguous subset, not thousands of titles.
    if (year && movie.year === year) {
      ids.add(key);
      continue;
    }

    // Without a folder year, never infer years from rankings. Multiple
    // exact-title identities still require manual identity review.
    if (
      !year &&
      [movie.title, movie.originalTitle].some(
        (name) => !!name && canonical(name) === titleKey
      )
    ) {
      ids.add(key);
    }
  }

  return ids.size > 1;
}

/**
 * Warn about identity conflicts without making an automatic choice.
 * Search results may contain distinct IMDb productions with the same
 * display title/year, or titles differing by a leading definite article.
 */
export function getMovieImportMatchWarning(
  folderName: string,
  movies: readonly Movie[]
): string | undefined {
  const { term, year } = parseMovieImportFolder(folderName);
  const normalizedTerm = canonical(term);

  if (!normalizedTerm) {
    return 'Folder title has no comparable letters or numbers — verify movie manually';
  }

  const exact = movies.filter(
    (movie) =>
      (!year || movie.year === year) &&
      [movie.title, movie.originalTitle].some(
        (title) => title && canonical(title) === normalizedTerm
      )
  );
  const imdbIds = new Set(exact.map((item) => item.imdbId).filter(Boolean));

  if (imdbIds.size > 1) {
    return 'Conflicting IMDb IDs — review and select the correct movie manually';
  }

  const withoutArticle = (value: string) =>
    canonical(value.replace(/^the\s+/i, ''));

  if (
    !exact.length &&
    movies.some(
      (movie) =>
        (!year || movie.year === year) &&
        withoutArticle(movie.title) === withoutArticle(term)
    )
  ) {
    return 'Similar movie titles differ by “The” — review manually';
  }

  if (
    !exact.length &&
    year &&
    movies.some(
      (movie) =>
        canonical(movie.title) === canonical(term) && movie.year !== year
    )
  ) {
    return 'Movie release year differs — verify before selecting';
  }

  return undefined;
}

export type VerifiedMovieImportReason =
  | 'primary_exact'
  | 'independent_identity_corroborated'
  | 'independent_identity_conflict'
  | 'independent_identity_recovered'
  | 'requires_manual_review'
  | 'media_file_year_conflict'
  | 'media_file_title_conflict'
  | 'incomplete_candidate_page';

export interface VerifiedMovieImportDecision {
  selected?: Movie;
  reason: VerifiedMovieImportReason;
}

/**
 * Optional Movies-only TMDB verification of existing IMDb candidates.
 * A second provider does not override the primary list or manufacture a
 * missing year; only exact, matching IMDb identities can be recovered.
 */
export function diagnoseVerifiedMovieImportMatch(
  folderName: string,
  primaryCandidates: readonly Movie[],
  tmdbCandidates: readonly Movie[],
  mediaFileNameYear?: number | null,
  mediaFileNameTitle?: string | null
): VerifiedMovieImportDecision {
  const { year } = parseMovieImportFolder(folderName);

  // Filename-year conflict is a VETO only. Never fill an absent folder year
  // from a possibly renamed media file, or infer the correct remake.
  if (year && mediaFileNameYear && year !== mediaFileNameYear) {
    return { reason: 'media_file_year_conflict' };
  }

  const primary = findConfidentMovieImportMatch(folderName, primaryCandidates);
  const pageIsFull = primaryCandidates.length >= 20;
  // Calling the same configured Movie provider twice does not constitute
  // independent IMDb/TMDB corroboration. Keep provider ownership separate.
  const primaryIsImdb =
    primaryCandidates.length > 0 &&
    primaryCandidates.every(
      (candidate) =>
        (candidate.lookupSource ?? candidate.metadataSource) === 'imdb'
    );
  const independent = primaryIsImdb
    ? tmdbCandidates.filter(
        (candidate) =>
          candidate.lookupSource === 'tmdb' ||
          candidate.metadataSource === 'tmdb'
      )
    : [];

  // A single movie filename may contradict the folder's chosen identity.
  // Require its explicit year to agree with the folder, plus a *different*
  // returned candidate of that year with an exact filename-title match.
  // A title prefix alone never picks that competing candidate.
  if (
    primary &&
    year &&
    mediaFileNameYear === year &&
    mediaFileNameTitle?.trim()
  ) {
    const normalizedFileTitle = canonical(mediaFileNameTitle);
    const matchesFileTitle = (candidate: Movie) =>
      !!normalizedFileTitle &&
      [candidate.title, candidate.originalTitle].some(
        (value) => value && canonical(value) === normalizedFileTitle
      );

    if (
      !matchesFileTitle(primary) &&
      [...primaryCandidates, ...independent].some(
        (candidate) =>
          candidate.imdbId &&
          candidate.imdbId !== primary.imdbId &&
          candidate.year === year &&
          matchesFileTitle(candidate)
      )
    ) {
      return { reason: 'media_file_title_conflict' };
    }
  }

  if (!tmdbCandidates.length) {
    if (pageIsFull && primary) {
      return { reason: 'incomplete_candidate_page' };
    }

    if (!year) {
      return { reason: 'requires_manual_review' };
    }

    return primary
      ? { selected: primary, reason: 'primary_exact' }
      : { reason: 'requires_manual_review' };
  }

  const verified = findConfidentMovieImportMatch(folderName, independent);
  const validId = (id?: string) => /^tt\d{7,}$/i.test(id ?? '');

  if (primary) {
    if (validId(primary.imdbId) && validId(verified?.imdbId)) {
      if (primary.imdbId.toLowerCase() !== verified!.imdbId.toLowerCase()) {
        return { reason: 'independent_identity_conflict' };
      }

      return { selected: primary, reason: 'independent_identity_corroborated' };
    }

    const exactSecondary = independent.filter(
      (candidate) =>
        validId(candidate.imdbId) &&
        findConfidentMovieImportMatch(folderName, [candidate]) === candidate
    );

    // Even if one TMDB identity agrees, a second exact same-year IMDb
    // identity is unresolved. Never auto-select the agreeing one from
    // an ambiguous secondary candidate set.
    if (
      exactSecondary.some(
        (candidate) =>
          !validId(primary.imdbId) ||
          candidate.imdbId.toLowerCase() !== primary.imdbId.toLowerCase()
      )
    ) {
      return { reason: 'independent_identity_conflict' };
    }

    // A yearless movie name is not a reliable remake identity by itself.
    if (!year) {
      return { reason: 'requires_manual_review' };
    }

    // A 20-result page might omit another movie of the same title/year.
    // Only an independently corroborated exact IMDb identity can resolve
    // a saturated primary page; otherwise leave the folder for review.
    return pageIsFull
      ? { reason: 'incomplete_candidate_page' }
      : { selected: primary, reason: 'primary_exact' };
  }

  if (!year || !verified || !validId(verified.imdbId)) {
    return { reason: 'requires_manual_review' };
  }

  const matching = primaryCandidates.filter(
    (candidate) =>
      validId(candidate.imdbId) &&
      candidate.lookupSource !== 'tmdb' &&
      candidate.imdbId.toLowerCase() === verified.imdbId.toLowerCase()
  );

  if (
    matching.length !== 1 ||
    findConfidentMovieImportMatch(folderName, matching) !== matching[0]
  ) {
    return { reason: 'requires_manual_review' };
  }

  return { selected: matching[0], reason: 'independent_identity_recovered' };
}
