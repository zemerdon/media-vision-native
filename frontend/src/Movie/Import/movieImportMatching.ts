import Movie from 'Movie/Movie';

// A four-digit number printed INSIDE a production title is not a physical
// release year. Recognize a trailing year (or year before known technical
// release tags), never cut a title at an arbitrary middle numeric token.
// Missing/disputed year evidence stays UNKNOWN rather than inferred.
function isTrustworthyFolderYearSuffix(
  folderName: string,
  match: RegExpMatchArray
): boolean {
  if (match.index == null || match.index <= 0) {
    return false;
  }

  const tail = folderName.slice(match.index + match[0].length);
  const delimiter = match[0][0];
  const explicitYear = delimiter === '(' || delimiter === '[';
  const technical =
    /^(?:480p|576p|720p|1080p|2160p|4320p|4k|8k|bluray|brrip|bdrip|web|dl|webdl|webrip|hdtv|hdrip|dvdrip|dvdscr|x264|x265|h264|h265|hevc|av1|hdr|dv|remux|repack|proper|10bit|8bit|aac|dts|atmos|mkv|mp4)$/i;

  // Only recognize explicit post-year release annotations. Never strip
  // arbitrary subtitles, numeric sequel labels or unknown release groups.
  // Process multi-token annotations before splitting punctuation.
  let normalizedTail = tail
    .replace(/^[\s._\-\])]+/, '')
    .replace(/\b\d+(?:\.\d+)?\s*(?:MiB|GiB|MB|GB)\b/gi, ' ')
    .replace(/\[(?:2\.0|5\.1|7\.1)\]/g, ' ');

  if (explicitYear) {
    normalizedTail = normalizedTail
      .replace(
        /\b(?:extended(?: cut)?|director'?s cut|unrated(?: edition)?|theatrical(?: cut)?|remastered|special edition|IMAX|\d{1,3}(?:st|nd|rd|th) anniversary(?: edition)?)\b/gi,
        ' '
      )
      .replace(/\[YTS(?:[.\s]+(?:AG|MX|LT|AM))?\]/gi, ' ');
  }

  const tokens = normalizedTail.split(/[\s._\-[\]()]+/).filter(Boolean);
  const hasTechnical = tokens.some((token) => technical.test(token));

  if (
    !tokens.every(
      (token) =>
        technical.test(token) || (hasTechnical && /^NOGRP$/i.test(token))
    )
  ) {
    return false;
  }

  // "Chronicles of 1999" is plausibly a whole title, whereas
  // "Chronicles of (1999)" supplies an explicit delimited release year.

  if (
    delimiter !== '(' &&
    delimiter !== '[' &&
    /\b(?:of|in|from|since)$/i.test(folderName.slice(0, match.index).trimEnd())
  ) {
    return false;
  }

  return true;
}

export function parseMovieImportFolder(folderName: string) {
  // A delimited edition annotation after an explicit year is not another
  // production. Never strip arbitrary words or infer an absent year.
  folderName = folderName.replace(
    /(?<=(?:18|19|20)\d{2}[)\]])\s+(?:\[(?:extended(?: cut)?|director'?s cut|unrated(?: edition)?|theatrical(?: cut)?|remastered|special edition)\]|\((?:extended(?: cut)?|director'?s cut|unrated(?: edition)?|theatrical(?: cut)?|remastered|special edition)\))\s*$/i,
    ''
  );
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
        Number(match[1]) <= currentYear + 2 &&
        isTrustworthyFolderYearSuffix(folderName, match)
    );
  const title =
    yearMatch && yearMatch.index !== undefined
      ? folderName.slice(0, yearMatch.index)
      : folderName;
  let repeatedYear = yearMatch
    ? title
        .replace(
          new RegExp(
            `\\s+(?:\\(${yearMatch[1]}\\)|\\[${yearMatch[1]}\\])\\s*$`
          ),
          ''
        )
        .trim()
    : title;

  if (yearMatch && /^[([]/.test(yearMatch[0])) {
    const withoutRepeatedYear = repeatedYear
      .replace(new RegExp(`\\s+${yearMatch[1]}$`), '')
      .trim();

    if (
      withoutRepeatedYear &&
      /^[\p{Script=Latin}\p{M}\p{N}\p{P}\p{Zs}&]+$/u.test(
        withoutRepeatedYear
      ) &&
      !/\b(?:of|in|from|since)$/i.test(withoutRepeatedYear)
    ) {
      repeatedYear = withoutRepeatedYear;
    }
  }

  const clean = (repeatedYear || title)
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
    .replace(/&amp;/gi, '&')
    .normalize('NFKD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/&/g, ' and ')
    .replace(/[^\p{L}\p{N}]+/gu, '')
    .toLowerCase();

// Leading articles distinguish Movie titles. The stripped form is used
// solely for a no-match explanatory warning, never for candidate rivalry.
const plausibleRivalTitleKey = (title: string) => movieTitleWords(title);
const articleWarningKey = (title: string) =>
  movieTitleWords(title.replace(/^(?:the|an|a)\s+/i, ''));

// Only metadata-provided names count as aliases. Folder similarity,
// search ranking and other manager settings never create an alias.
function movieTitles(movie: Movie): string[] {
  return [
    movie.title,
    movie.originalTitle,
    ...(movie.alternateTitles ?? []).map((title) => title.title),
  ].filter(Boolean);
}

// Match complete words, not substrings or concatenated words.
function movieTitleWords(title: string): string {
  return (
    title
      .replace(/&amp;/gi, '&')
      .normalize('NFKD')
      .replace(/[\u0300-\u036f]/g, '')
      .replace(/&/g, ' and ')
      .replace(/['’‘](?=\p{L})/gu, '')
      .match(/[\p{L}\p{N}]+/gu)
      ?.join(' ')
      .toLowerCase() ?? ''
  );
}

/** Explicit manual recovery, never an automatic title equivalence. */
export function movieImportConjunctionSearches(
  term: string,
  year: number | undefined,
  candidates: readonly Movie[]
): string[] {
  const key = movieTitleWords(term);

  if (year == null || !key || key.split(' ').length < 2) {
    return [];
  }

  const titles = new Map<string, string>();

  for (const movie of candidates.filter((item) => item.year === year)) {
    for (const name of movieTitles(movie)) {
      const words = movieTitleWords(name);

      if (
        words !== key &&
        words
          .split(' ')
          .filter((word) => word !== 'and')
          .join(' ') === key
      ) {
        titles.set(words, name);
      }
    }
  }

  return [...titles.values()].slice(0, 4);
}

/** Real same-year official subtitle names are manual search choices only. */
export function movieImportSubtitleSearches(
  term: string,
  year: number | undefined,
  candidates: readonly Movie[]
): string[] {
  const key = movieTitleWords(term);

  if (year == null || !key) {
    return [];
  }

  const names = new Map<string, string>();

  for (const movie of candidates.filter((item) => item.year === year)) {
    for (const name of movieTitles(movie)) {
      const separator = /:|\s+[-–—]\s+/.exec(name);

      if (
        separator &&
        separator.index > 0 &&
        separator.index + separator[0].length < name.length &&
        movieTitleWords(name.slice(0, separator.index)) === key &&
        movieTitleWords(name) !== key
      ) {
        names.set(movieTitleWords(name), name);
      }
    }
  }

  return [...names.values()].slice(0, 4);
}

/** A dated query can have an exact title but a different provider year. */
export function hasMovieImportYearMismatch(
  term: string,
  year: number | undefined,
  candidates: readonly Movie[]
): boolean {
  if (year == null || !movieTitleWords(term)) {
    return false;
  }

  const exact = candidates.filter((movie) =>
    movieTitles(movie).some(
      (name) => movieTitleWords(name) === movieTitleWords(term)
    )
  );
  return (
    !exact.some((movie) => movie.year === year) &&
    exact.some(
      (movie) => isKnownMoviePremiereYear(movie.year) && movie.year !== year
    )
  );
}

/** Display-only filtering. Raw provider evidence remains untouched. */
export function visibleMovieImportCandidates(
  term: string,
  year: number | undefined,
  candidates: readonly Movie[],
  retained?: Movie,
  includeShortFilms = true
): Movie[] {
  const key = movieTitleWords(term);
  const directId = /^tt\d{7,}$/i.test(term);
  const visible = linkedMovieImportCandidates(
    candidates.filter(
      (movie) =>
        (includeShortFilms ||
          directId ||
          !(movie.runtime > 0 && movie.runtime < 40)) &&
        (directId
          ? movie.imdbId?.toLowerCase() === term.toLowerCase()
          : !!key &&
            (year == null || movie.year === year) &&
            movieTitles(movie).some((name) => movieTitleWords(name) === key))
    ),
    []
  );

  // Only a current actual provider identity may be retained.
  if (
    retained &&
    candidates.some(
      (movie) =>
        sameMovieImportIdentity(movie, retained) &&
        movie.imdbId?.toLowerCase() === retained.imdbId?.toLowerCase() &&
        movie.tmdbId === retained.tmdbId
    )
  ) {
    return [
      retained,
      ...visible.filter((movie) => !sameMovieImportIdentity(movie, retained)),
    ];
  }

  return visible;
}

// Opt-in preview only. Never change the backend verdict or widen the dropdown.
export function chooseMovieSelectionPreview(
  reason: string | undefined,
  term: string,
  year: number | undefined,
  candidates: readonly Movie[],
  includeShortFilms: boolean,
  existingKeys: ReadonlySet<string>,
  cappedPreview?: Movie | null
): Movie | undefined {
  const reviewReasons = [
    'competing_identities',
    'independent_provider_disabled',
    'independent_identity_unverified',
    'additional_identity_unverified',
    'requires_manual_review',
  ];

  const capped = reason === 'incomplete_candidate_page';

  if (
    !reason ||
    (!reviewReasons.includes(reason) && !capped) ||
    (capped && (!cappedPreview || year == null))
  ) {
    return undefined;
  }

  const visible = visibleMovieImportCandidates(
    term,
    year,
    candidates,
    undefined,
    includeShortFilms
  );
  const links = (movie: Movie) => [
    ...(/^tt\d{7,}$/i.test(movie.imdbId ?? '')
      ? [`imdb:${movie.imdbId.toLowerCase()}`]
      : []),
    ...(movie.tmdbId > 0 ? [`tmdb:${movie.tmdbId}`] : []),
  ];
  // Shared external IDs with contradictory metadata are red conflicts,
  // not distinct selectable productions.
  const conflict = candidates.some((left, index) =>
    candidates
      .slice(index + 1)
      .some(
        (right) =>
          links(left).some((id) => links(right).includes(id)) &&
          ((left.tmdbId > 0 &&
            right.tmdbId > 0 &&
            left.tmdbId !== right.tmdbId) ||
            (left.imdbId &&
              right.imdbId &&
              left.imdbId.toLowerCase() !== right.imdbId.toLowerCase()) ||
            (isKnownMoviePremiereYear(left.year) &&
              isKnownMoviePremiereYear(right.year) &&
              left.year !== right.year))
      )
  );

  if (conflict) {
    return undefined;
  }

  // A genuine distinct visible rival always requires deliberate choice.
  if (visible.length !== 1) {
    return undefined;
  }

  const candidate = visible.find(
    (movie) =>
      isKnownMoviePremiereYear(movie.year) &&
      (!capped ||
        (cappedPreview?.tmdbId === movie.tmdbId &&
          cappedPreview?.imdbId?.toLowerCase() ===
            movie.imdbId?.toLowerCase() &&
          cappedPreview?.year === movie.year &&
          movie.runtime > 0)) &&
      (includeShortFilms || movie.runtime >= 40) &&
      ((movie.metadataSource === 'tmdb' &&
        movie.tmdbId > 0 &&
        (!movie.imdbId || /^tt\d{7,}$/i.test(movie.imdbId))) ||
        (movie.metadataSource === 'imdb' &&
          /^tt\d{7,}$/i.test(movie.imdbId ?? '')))
  );
  return candidate && !links(candidate).some((id) => existingKeys.has(id))
    ? candidate
    : undefined;
}

function isKnownMoviePremiereYear(year?: number): boolean {
  return (
    Number.isInteger(year) &&
    year! >= 1800 &&
    year! <= new Date().getFullYear() + 2
  );
}

// A distinct undated IMDb identity is still a rival unless a unique
// exact-ID TMDb record positively dates it well away from the folder year.
// The proof is lookup-only metadata; it never changes the IMDb premiere
// year or the configured owner. Any contradictory visible link defeats it.
function hasVerifiedDistantRivalYear(
  movie: Movie,
  folderYear: number,
  candidates: readonly Movie[]
): boolean {
  const year = movie.lookupVerifiedTmdbYear;
  const id = movie.lookupVerifiedTmdbId;

  if (
    (movie.lookupSource ?? movie.metadataSource) !== 'imdb' ||
    !/^tt\d{7,}$/i.test(movie.imdbId ?? '') ||
    isKnownMoviePremiereYear(movie.year) ||
    !isKnownMoviePremiereYear(year ?? undefined) ||
    !(id && Number.isInteger(id) && id > 0) ||
    Math.abs(year! - folderYear) <= 2 ||
    (movie.tmdbId > 0 && movie.tmdbId !== id)
  ) {
    return false;
  }

  return !candidates.some((other) => {
    const sameImdb = other.imdbId?.toLowerCase() === movie.imdbId.toLowerCase();
    const sameTmdb = other.tmdbId === id || other.lookupVerifiedTmdbId === id;

    return (
      (sameTmdb &&
        !!other.imdbId &&
        other.imdbId.toLowerCase() !== movie.imdbId.toLowerCase()) ||
      (sameImdb &&
        ((other.tmdbId > 0 && other.tmdbId !== id) ||
          (other.lookupVerifiedTmdbId != null &&
            other.lookupVerifiedTmdbId !== id) ||
          (isKnownMoviePremiereYear(other.year) && other.year !== year) ||
          (isKnownMoviePremiereYear(
            other.lookupVerifiedTmdbYear ?? undefined
          ) &&
            other.lookupVerifiedTmdbYear !== year)))
    );
  });
}

function hasUnknownYearMovieImportRival(
  folderName: string,
  selectedImdbId: string | undefined,
  candidates: readonly Movie[]
): boolean {
  const { term, year } = parseMovieImportFolder(folderName);
  const key = plausibleRivalTitleKey(term);

  if (!year || !key || !/^tt\d{7,}$/i.test(selectedImdbId ?? '')) {
    return false;
  }

  return candidates.some(
    (candidate) =>
      /^tt\d{7,}$/i.test(candidate.imdbId ?? '') &&
      candidate.imdbId.toLowerCase() !== selectedImdbId!.toLowerCase() &&
      !isKnownMoviePremiereYear(candidate.year) &&
      !hasVerifiedDistantRivalYear(candidate, year, candidates) &&
      movieTitles(candidate).some(
        (name) => !!name && plausibleRivalTitleKey(name) === key
      )
  );
}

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
      movieTitles(movie).some(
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
export function sameMovieImportIdentity(left: Movie, right: Movie): boolean {
  const a = /^tt\d{7,}$/i.test(left.imdbId ?? '')
    ? left.imdbId.toLowerCase()
    : undefined;
  const b = /^tt\d{7,}$/i.test(right.imdbId ?? '')
    ? right.imdbId.toLowerCase()
    : undefined;
  const at = left.tmdbId > 0 ? left.tmdbId : undefined;
  const bt = right.tmdbId > 0 ? right.tmdbId : undefined;

  if ((a && b && a !== b) || (at && bt && at !== bt)) {
    return false;
  }

  return Boolean((a && a === b) || (at && at === bt));
}

/** Primary ownership and metadata are retained; only a proven cross-ID
 * link may enrich a candidate. Conflicting provider records remain distinct. */
export function linkedMovieImportCandidates(
  primary: readonly Movie[],
  independent: readonly Movie[]
): Movie[] {
  const result: Movie[] = [];

  for (const candidate of [...primary, ...independent]) {
    const linked = result.filter((item) =>
      sameMovieImportIdentity(item, candidate)
    );

    if (linked.length === 1) {
      const current = linked[0];
      const index = result.indexOf(current);
      result[index] = {
        ...current,
        imdbId: current.imdbId || candidate.imdbId,
        tmdbId: current.tmdbId || candidate.tmdbId,
      };
    } else {
      result.push(candidate);
    }
  }

  return result;
}

export function hasConflictingMovieImportIdentities(
  folderName: string,
  movies: readonly Movie[]
): boolean {
  const { term, year } = parseMovieImportFolder(folderName);
  const titleKey = plausibleRivalTitleKey(term);

  if (!titleKey) {
    return false;
  }

  const plausible = movies.filter(
    (movie) =>
      movieTitles(movie).some(
        (name) => plausibleRivalTitleKey(name) === titleKey
      ) &&
      (!year ||
        movie.year === year ||
        (!isKnownMoviePremiereYear(movie.year) &&
          !hasVerifiedDistantRivalYear(movie, year, movies)))
  );
  return plausible.some((left, index) =>
    plausible.slice(index + 1).some((right) => {
      const a = /^tt\d{7,}$/i.test(left.imdbId ?? '')
        ? left.imdbId.toLowerCase()
        : undefined;
      const b = /^tt\d{7,}$/i.test(right.imdbId ?? '')
        ? right.imdbId.toLowerCase()
        : undefined;
      const at = left.tmdbId > 0 ? left.tmdbId : undefined;
      const bt = right.tmdbId > 0 ? right.tmdbId : undefined;

      // Contradictory IDs are never merged; a primary-ID-only rival
      // stays a distinct production unless an explicit crosswalk links it.
      if ((a && b && a !== b) || (at && bt && at !== bt)) {
        return true;
      }

      return Boolean(
        (a || at) && (b || bt) && !(a && a === b) && !(at && at === bt)
      );
    })
  );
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
      movieTitles(movie).some(
        (title) => title && canonical(title) === normalizedTerm
      )
  );
  const imdbIds = new Set(exact.map((item) => item.imdbId).filter(Boolean));

  if (imdbIds.size > 1) {
    return 'Conflicting IMDb IDs — review and select the correct movie manually';
  }

  // Negative identity evidence may appear as a primary or an original
  // title. Explain article-only rivals without permitting automatic picks.
  if (
    !exact.length &&
    movies.some(
      (movie) =>
        (!year || movie.year === year) &&
        movieTitles(movie).some(
          (name) =>
            !!name && articleWarningKey(name) === articleWarningKey(term)
        )
    )
  ) {
    return 'Similar movie titles differ by a leading article — review manually';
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

const EMPTY_MOVIE_INDEPENDENT_EVIDENCE: readonly Movie[] = [];

/**
 * The current Movie lookup is usable as independent identity evidence only
 * while the independent Movie provider request is enabled and successful.
 * React Query can retain old data after a failed refetch; that data cannot
 * independently corroborate the current primary response.
 */
export function usableIndependentMovieImportResults(
  enabled: boolean,
  failed: boolean,
  results?: readonly Movie[]
): readonly Movie[] {
  return enabled && !failed
    ? results ?? EMPTY_MOVIE_INDEPENDENT_EVIDENCE
    : EMPTY_MOVIE_INDEPENDENT_EVIDENCE;
}

export interface MovieImportLookupEvidence {
  term: string;
  year?: number;
  matchingMode: string;
  folderName: string;
  mediaFileNameYear?: number | null;
  mediaFileNameTitle?: string | null;
  primaryFailed: boolean;
  independentFailed: boolean;
  primaryCandidates: readonly Movie[];
  independentCandidates: readonly Movie[];
}

/**
 * A lookup term is not an identity fingerprint. A refetch under an identical
 * term can add a rival IMDb ID, change the year/title, or lose independent
 * corroboration. Include the evidence relevant to selection and diagnostics
 * so a settled Movie row is re-evaluated after any such change.
 */
export function buildMovieImportLookupEvidenceFingerprint(
  evidence: MovieImportLookupEvidence
): string {
  const candidateIdentity = (candidate: Movie) => [
    candidate.imdbId,
    candidate.tmdbId,
    candidate.title,
    candidate.originalTitle,
    movieTitles(candidate),
    candidate.year,
    candidate.lookupVerifiedTmdbYear,
    candidate.lookupVerifiedTmdbId,
    candidate.lookupSource,
    candidate.metadataSource,
  ];

  return JSON.stringify([
    evidence.term,
    evidence.year,
    evidence.matchingMode,
    evidence.folderName,
    evidence.primaryFailed,
    evidence.independentFailed,
    evidence.primaryCandidates.map(candidateIdentity),
    evidence.independentCandidates.map(candidateIdentity),
  ]);
}

export type VerifiedMovieImportReason =
  | 'primary_exact'
  | 'independent_identity_corroborated'
  | 'independent_identity_date_reconciled'
  | 'independent_identity_conflict'
  | 'unknown_year_identity_conflict'
  | 'independent_identity_recovered'
  | 'requires_manual_review'
  | 'media_file_year_conflict'
  | 'media_file_title_conflict'
  | 'incomplete_candidate_page';

export function hasBlockingMoviePhysicalEvidence(
  reason?: VerifiedMovieImportReason
): boolean {
  return (
    reason === 'media_file_year_conflict' ||
    reason === 'media_file_title_conflict'
  );
}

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
  _mediaFileNameYear?: number | null,
  _mediaFileNameTitle?: string | null
): VerifiedMovieImportDecision {
  const { year } = parseMovieImportFolder(folderName);

  // Legacy optional filename arguments are deliberately ignored. Folder
  // identity is separate from post-import file scanning and validation.
  const primary = findConfidentMovieImportMatch(folderName, primaryCandidates);
  const pageIsFull = primaryCandidates.length >= 20;
  // Calling the same configured Movie provider twice does not constitute
  // independent IMDb/TMDB corroboration. Keep provider ownership separate.
  const primarySources = new Set(
    primaryCandidates.map(
      (candidate) => candidate.lookupSource ?? candidate.metadataSource
    )
  );
  const primarySource =
    primarySources.size === 1
      ? primarySources.values().next().value
      : undefined;
  const independent = primarySource
    ? tmdbCandidates.filter(
        (candidate) =>
          (candidate.lookupSource ?? candidate.metadataSource) !== primarySource
      )
    : [];

  // Broad same-year hits without corroboration remain manual. A distinct
  // provider agreeing on the exact identity can resolve unrelated titles,
  // but cannot resolve a genuine comparable-title rival.
  const distinctSameYearIds = new Set(
    primaryCandidates
      .filter((candidate) => year && candidate.year === year)
      .map((candidate) => candidate.imdbId?.toLowerCase())
      .filter((id) => /^tt\d{7,}$/i.test(id ?? ''))
  );
  const unverifiedBroadRivals = distinctSameYearIds.size > 1;

  const { term } = parseMovieImportFolder(folderName);
  const allCandidates = [...primaryCandidates, ...tmdbCandidates];
  const reliesOnRivalDateProof =
    !!year &&
    allCandidates.some(
      (candidate) =>
        movieTitles(candidate).some(
          (name) =>
            plausibleRivalTitleKey(name) === plausibleRivalTitleKey(term)
        ) && hasVerifiedDistantRivalYear(candidate, year, allCandidates)
    );

  // An unknown premiere year cannot rule out another IMDb production
  // with this exact title. TMDB agreeing with one ID does not resolve it.
  if (
    primary &&
    hasUnknownYearMovieImportRival(folderName, primary.imdbId, [
      ...primaryCandidates,
      ...independent,
    ])
  ) {
    return { reason: 'unknown_year_identity_conflict' };
  }

  if (
    hasConflictingMovieImportIdentities(folderName, [
      ...primaryCandidates,
      ...tmdbCandidates,
    ])
  ) {
    return { reason: 'independent_identity_conflict' };
  }

  // Reconcile a festival / general-release discrepancy only when both
  // distinct Movie providers identify the same production, one actually
  // reports the folder year, and no comparable nearby rival remains.
  // This is not a +/- year title match or a change to the owner's metadata.
  if (year && independent.length) {
    const exactKey = canonical(term);
    const rivalKey = plausibleRivalTitleKey(term);
    const exactName = (movie: Movie) =>
      movieTitles(movie).some((name) => canonical(name) === exactKey);
    const validImdb = (movie: Movie) => /^tt\d{7,}$/i.test(movie.imdbId ?? '');
    const nearby = (movie: Movie) =>
      isKnownMoviePremiereYear(movie.year)
        ? Math.abs(movie.year - year) <= 2
        : !hasVerifiedDistantRivalYear(movie, year, allCandidates);
    const pairs = primaryCandidates.flatMap((candidate) =>
      independent
        .filter(
          (other) =>
            validImdb(candidate) &&
            validImdb(other) &&
            candidate.imdbId.toLowerCase() === other.imdbId.toLowerCase() &&
            exactName(candidate) &&
            exactName(other) &&
            isKnownMoviePremiereYear(candidate.year) &&
            isKnownMoviePremiereYear(other.year) &&
            candidate.year !== other.year &&
            ((candidate.lookupSource ?? candidate.metadataSource) === 'tmdb'
              ? other.year === year &&
                Number(candidate.lookupPremiere?.slice(0, 4)) === year
              : candidate.year === year &&
                Number(other.lookupPremiere?.slice(0, 4)) === year)
        )
        .map((other) => ({ candidate, other }))
    );

    if (pairs.length) {
      const eligible = pairs.filter(
        ({ candidate, other }) =>
          sameMovieImportIdentity(candidate, other) &&
          ((candidate.lookupSource ?? candidate.metadataSource) === 'tmdb'
            ? candidate.tmdbId > 0
            : (other.lookupSource ?? other.metadataSource) === 'tmdb' &&
              other.tmdbId > 0) &&
          !allCandidates.some(
            (rival) =>
              (movieTitles(rival).some(
                (name) => plausibleRivalTitleKey(name) === rivalKey
              ) &&
                nearby(rival) &&
                (!sameMovieImportIdentity(candidate, rival) ||
                  !sameMovieImportIdentity(other, rival))) ||
              (rival.imdbId?.toLowerCase() === candidate.imdbId.toLowerCase() &&
                (!sameMovieImportIdentity(candidate, rival) ||
                  !sameMovieImportIdentity(other, rival) ||
                  (isKnownMoviePremiereYear(rival.year) &&
                    rival.year !== candidate.year &&
                    rival.year !== other.year)))
          )
      );

      return eligible.length === 1
        ? {
            selected: eligible[0].candidate,
            reason: 'independent_identity_date_reconciled',
          }
        : { reason: 'independent_identity_conflict' };
    }

    // The same linked identity with conflicting years cannot fall back to
    // an apparently exact primary row when premiere proof is absent.
    if (
      primaryCandidates.some((candidate) =>
        independent.some(
          (other) =>
            sameMovieImportIdentity(candidate, other) &&
            exactName(candidate) &&
            exactName(other) &&
            isKnownMoviePremiereYear(candidate.year) &&
            isKnownMoviePremiereYear(other.year) &&
            candidate.year !== other.year
        )
      )
    ) {
      return { reason: 'independent_identity_conflict' };
    }
  }

  if (!independent.length) {
    if (pageIsFull && primary) {
      return { reason: 'incomplete_candidate_page' };
    }

    if (!year) {
      return { reason: 'requires_manual_review' };
    }

    return primary && !unverifiedBroadRivals && !reliesOnRivalDateProof
      ? { selected: primary, reason: 'primary_exact' }
      : { reason: 'requires_manual_review' };
  }

  const verified = findConfidentMovieImportMatch(folderName, independent);
  const validId = (id?: string) => /^tt\d{7,}$/i.test(id ?? '');

  if (primary) {
    if (validId(primary.imdbId) && validId(verified?.imdbId)) {
      if (!sameMovieImportIdentity(primary, verified!)) {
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
    if (pageIsFull) {
      return { reason: 'incomplete_candidate_page' };
    }

    return unverifiedBroadRivals || reliesOnRivalDateProof
      ? { reason: 'requires_manual_review' }
      : { selected: primary, reason: 'primary_exact' };
  }

  if (!year || !verified || !validId(verified.imdbId)) {
    return { reason: 'requires_manual_review' };
  }

  const matching = primaryCandidates.filter(
    (candidate) =>
      validId(candidate.imdbId) &&
      (candidate.lookupSource ?? candidate.metadataSource) === primarySource &&
      candidate.imdbId.toLowerCase() === verified.imdbId.toLowerCase()
  );

  if (
    matching.length !== 1 ||
    matching[0].year !== year ||
    !sameMovieImportIdentity(matching[0], verified)
  ) {
    return { reason: 'requires_manual_review' };
  }

  if (
    hasUnknownYearMovieImportRival(folderName, matching[0].imdbId, [
      ...primaryCandidates,
      ...independent,
    ])
  ) {
    return { reason: 'unknown_year_identity_conflict' };
  }

  return { selected: matching[0], reason: 'independent_identity_recovered' };
}
