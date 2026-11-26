import Series from 'Series/Series';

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
  const tokens = tail
    .replace(/^[\s._\-\])]+/, '')
    .split(/[\s._\-[\]()]+/)
    .filter(Boolean);

  const technical =
    /^(?:480p|576p|720p|1080p|2160p|4320p|4k|8k|bluray|brrip|bdrip|web|dl|webdl|webrip|hdtv|hdrip|dvdrip|x264|x265|h264|h265|hevc|av1|hdr|dv|remux|repack|proper|10bit|8bit|aac|dts|atmos|mkv|mp4)$/i;

  if (!tokens.every((token) => technical.test(token))) {
    return false;
  }

  // "Chronicles of 1999" is plausibly a whole title, whereas
  // "Chronicles of (1999)" supplies an explicit delimited release year.

  const delimiter = match[0][0];

  if (
    delimiter !== '(' &&
    delimiter !== '[' &&
    /\b(?:of|in|from|since)$/i.test(folderName.slice(0, match.index).trimEnd())
  ) {
    return false;
  }

  return true;
}

export function parseSeriesImportFolder(folderName: string) {
  const currentYear = new Date().getFullYear();
  const years = [
    ...folderName.matchAll(/(?:^|[\s._[(])((?:18|19|20)\d{2})(?=$|[\s._\])])/g),
  ].reverse();
  // Bare numeric titles such as 1883, 1899 and 1923 are not release years.
  const match = years.find(
    (year) =>
      year.index !== undefined &&
      year.index > 0 &&
      Number(year[1]) <= currentYear + 2 &&
      isTrustworthyFolderYearSuffix(folderName, year)
  );
  const title =
    match && match.index !== undefined
      ? folderName.slice(0, match.index)
      : folderName;
  return {
    term:
      title
        .replace(/[._]+/g, ' ')
        .replace(/\s+/g, ' ')
        .replace(/[-\s([]+$/g, '')
        .trim() || folderName.trim(),
    year: match ? Number(match[1]) : undefined,
  };
}

// Provider serializers can represent a missing premiere year as 0 rather
// than null. Neither 0 nor a future placeholder is evidence that a
// competing production is outside the folder's release-year window.
function isKnownPremiereYear(year?: number): year is number {
  return (
    Number.isInteger(year) &&
    year! >= 1800 &&
    year! <= new Date().getFullYear() + 2
  );
}

function canonicalTitle(title: string) {
  return title
    .normalize('NFKD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/&/g, ' and ')
    .replace(/[^\p{L}\p{N}]+/gu, '')
    .toLowerCase();
}

// A leading article can hide a rival's IMDb identity when its premiere
// year is missing. Use this ONLY to withhold unsafe auto-selection; a loose
// article-equivalent title never becomes positive identity confirmation.
function plausibleRivalTitleKey(title: string) {
  return canonicalTitle(title.replace(/^(?:the|an|a)\s+/i, ''));
}

// Some providers append a disambiguating premiere year to the title.
// Only remove it when the candidate actually supplies that labelled year.
function candidateDisplayYear(series: Series) {
  const match = series.title.match(/\s+[([]((?:18|19|20)\d{2})[)\]]\s*$/);
  return match ? Number(match[1]) : undefined;
}

function candidateTitle(series: Series) {
  const labelledYear = candidateDisplayYear(series);
  return labelledYear
    ? series.title.replace(/\s+[([]((?:18|19|20)\d{2})[)\]]\s*$/, '')
    : series.title;
}

export function seriesImportDisplayTitle(series: Series): string {
  const year = candidateDisplayYear(series);
  return series.year && year !== series.year
    ? `${series.title} (${series.year})`
    : series.title;
}

function conflictingImdbIds(series: readonly Series[]) {
  return new Set(series.map((item) => item.imdbId).filter(Boolean)).size > 1;
}

/**
 * Exact same-title/year rival IMDb identities cannot be distinguished by
 * provider ranking, even when Match Everything is the only visible mode.
 * Apply AFTER independently corroborated season hard exclusions; if season
 * capacity removes a rival this veto no longer applies.
 */
export function hasConflictingSeriesImportIdentities(
  folderName: string,
  candidates: readonly Series[]
): boolean {
  const { term, year } = parseSeriesImportFolder(folderName);
  const titleKey = plausibleRivalTitleKey(term);

  if (!titleKey) {
    return false;
  }

  // Only comparable names constitute a rival; unrelated broad-search
  // results do not create a competing identity. Raw page-cap checks remain.
  const ids = new Set<string>();

  for (const candidate of candidates) {
    const imdbId = candidate.imdbId?.trim().toLowerCase();
    const comparable =
      plausibleRivalTitleKey(candidateTitle(candidate)) === titleKey;

    if (
      imdbId &&
      /^tt\d{7,}$/.test(imdbId) &&
      comparable &&
      (!year || candidate.year === year || !isKnownPremiereYear(candidate.year))
    ) {
      ids.add(imdbId);
    }
  }

  return ids.size > 1;
}

/**
 * Presentation-only relevance filter for TVDB-primary import searches.
 * The original provider pages remain untouched for ambiguity decisions.
 *
 * We deliberately do NOT admit loose title/genre/actor overlap as positive
 * proof. An explicit physical year may exclude only a clearly distant,
 * consistently dated production; an absent year is always unknown.
 */
export function relevantTvdbSeriesImportCandidates<T extends Series>(
  folderName: string,
  candidates: readonly T[]
): T[] {
  const { term, year } = parseSeriesImportFolder(folderName);
  const expected = plausibleRivalTitleKey(term);
  if (!expected) return [];

  return candidates
    .filter((candidate) => {
      if (plausibleRivalTitleKey(candidateTitle(candidate)) !== expected) {
        return false;
      }

      const labelYear = candidateDisplayYear(candidate);

      if (labelYear != null && year != null && Math.abs(labelYear - year) > 1) {
        return false;
      }

      if (
        year != null &&
        isKnownPremiereYear(candidate.year) &&
        Math.abs(candidate.year - year) > 1 &&
        (labelYear == null || Math.abs(labelYear - year) > 1)
      ) {
        return false;
      }

      return true;
    })
    .sort((left, right) => {
      const explicit = (item: T) =>
        canonicalTitle(candidateTitle(item)) === canonicalTitle(term);

      const yearScore = (item: T) => {
        if (!year) return 0;
        if (item.year === year) return 2;
        return candidateDisplayYear(item) === year ? 1 : 0;
      };

      return (
        Number(explicit(right)) - Number(explicit(left)) ||
        yearScore(right) - yearScore(left)
      );
    });
}

/**
 * UI only: strict whole-title matches for default Series search results.
 * A related or longer title is NOT displayed. Do NOT feed the filtered
 * list into identity-conflict or provider-page completeness checks:
 * those must still see every original provider candidate.
 */
function exactSeriesTitleMatches(term: string, candidate: Series): boolean {
  const expected = canonicalTitle(term);
  const actual = candidateTitle(candidate);
  const words = (value: string) =>
    value
      .normalize('NFKD')
      .replace(/[\u0300-\u036f]/g, '')
      .replace(/&/g, ' and ')
      .replace(/['’‘](?=\p{L})/gu, '')
      .match(/[\p{L}\p{N}]+/gu)
      ?.join(' ')
      .toLowerCase() ?? '';
  return Boolean(
    expected &&
      canonicalTitle(actual) === expected &&
      words(actual) === words(term)
  );
}

export function isDirectSeriesLookup(term: string): boolean {
  return /^(?:tvdb(?:id)?|imdb|tmdb|anilist|mal):/i.test(term.trim());
}

export function exactSeriesSearchCandidates<T extends Series>(
  title: string,
  candidates: readonly T[]
): T[] {
  if (isDirectSeriesLookup(title)) {
    return [...candidates];
  }

  const term = parseSeriesImportFolder(title).term;
  return relevantTvdbSeriesImportCandidates(title, candidates).filter(
    (candidate) => exactSeriesTitleMatches(term, candidate)
  );
}

// Retained for historical audit scripts; the implementation is provider-neutral.
export const exactTvdbSeriesSearchCandidates = exactSeriesSearchCandidates;

/**
 * The same virtual physical year must drive ranking, rivalry checks and
 * verification. A conflicting child title/year never supplies a year.
 */
export function getSeriesImportEvidenceName(
  folderName: string,
  evidence: SeriesSeasonFolderEvidence = {}
): string {
  const parent = parseSeriesImportFolder(folderName);
  const year = evidence.seasonFolderYear;
  return parent.year == null &&
    !evidence.seasonFolderTitleConflict &&
    !evidence.seasonFolderYearConflict &&
    year != null &&
    isKnownPremiereYear(year)
    ? `${parent.term} (${year})`
    : folderName;
}

/** A proof is bound to this exact physical folder and original search.
 * It is only emitted by the dedicated read-only three-provider endpoint.
 * Never use an arbitrary candidate's alias, cached ranking or manual query
 * to bypass exact-title visibility. */
export function verifiedDirectoryIdentity<T extends Series>(
  folderName: string,
  searchTerm: string,
  candidates: readonly T[]
): T | undefined {
  if (
    searchTerm.trim() !== parseSeriesImportFolder(folderName).term ||
    candidates.length !== 1
  ) {
    return undefined;
  }

  const candidate = candidates[0];
  return candidate.lookupVerifiedImportFolder === folderName &&
    isKnownPremiereYear(candidate.year) &&
    /^tt\d{7,}$/i.test(candidate.imdbId ?? '') &&
    (candidate.metadataSource === 'imdb' ||
      (candidate.metadataSource === 'tvdb' &&
        Number.isInteger(candidate.tvdbId) &&
        candidate.tvdbId > 0))
    ? candidate
    : undefined;
}

/** Merge only positively linked provider records; retain primary ownership. */
export function linkedSeriesImportCandidates<T extends Series>(
  candidates: readonly T[],
  evidence: readonly T[] = []
): T[] {
  const result: T[] = [];

  for (const candidate of candidates) {
    const imdbId = /^tt\d{7,}$/i.test(candidate.imdbId ?? '')
      ? candidate.imdbId!.toLowerCase()
      : '';

    const linked = (other: T) => {
      const sameImdb = !!imdbId && other.imdbId?.toLowerCase() === imdbId;
      const sameTvdb =
        candidate.tvdbId > 0 && other.tvdbId === candidate.tvdbId;
      return (
        (sameImdb || sameTvdb) &&
        !(imdbId && other.imdbId && !sameImdb) &&
        !(candidate.tvdbId > 0 && other.tvdbId > 0 && !sameTvdb) &&
        candidate.year === other.year
      );
    };

    if (!result.some(linked)) {
      const matching = [...candidates, ...evidence].filter(linked);
      const tvdbIds = new Set(
        matching.map((other) => other.tvdbId).filter((id) => id > 0)
      );
      const imdbIds = new Set(
        matching.map((other) => other.imdbId?.toLowerCase()).filter(Boolean)
      );
      result.push(
        tvdbIds.size === 1 && imdbIds.size === 1
          ? {
              ...candidate,
              lookupLinkedTvdbId: [...tvdbIds][0],
              imdbId: candidate.imdbId || [...imdbIds][0]!,
            }
          : candidate
      );
    }
  }

  return result;
}

/**
 * Presentation and ranking only. Keep raw responses for identity and cap
 * checks. Unknown/partial season records are not exclusions, and no
 * ranking result by itself is permission to select or import an identity.
 * A deliberate alternate title or direct-ID search remains available.
 */
export function visibleSeriesImportCandidates<T extends Series>(
  folderName: string,
  candidates: readonly T[],
  observedSeasons: readonly number[] = [],
  evidence: SeriesSeasonFolderEvidence = {},
  searchTerm?: string
): T[] {
  const parent = parseSeriesImportFolder(folderName);
  const query = searchTerm?.trim() || parent.term;
  const verified = verifiedDirectoryIdentity(folderName, query, candidates);

  if (verified && !evidence.seasonFolderYearConflict) {
    return [verified];
  }

  if (isDirectSeriesLookup(query)) {
    return [...candidates];
  }

  const parsedQuery = parseSeriesImportFolder(query);
  const isOriginalTitle =
    canonicalTitle(parsedQuery.term) === canonicalTitle(parent.term) &&
    parsedQuery.year == null;
  const effectiveName = isOriginalTitle
    ? getSeriesImportEvidenceName(folderName, evidence)
    : query;
  const year = parseSeriesImportFolder(effectiveName).year;
  const observed = new Set(
    (evidence.seasonFolderTitleConflict || evidence.seasonFolderYearConflict
      ? []
      : observedSeasons
    ).filter((number) => Number.isInteger(number) && number > 0 && number <= 99)
  );
  const coverage = (candidate: T) =>
    new Set(
      (candidate.seasons ?? [])
        .map((season) => season.seasonNumber)
        .filter((number) => observed.has(number))
    ).size;

  const yearScore = (candidate: T) => {
    if (year == null) return 0;
    if (candidate.year === year) return 2;
    return candidateDisplayYear(candidate) === year ? 1 : 0;
  };

  const verifiedCoverage = (candidate: T) =>
    observed.size > 0 &&
    Number.isInteger(candidate.lookupCorroboratedSeasonCount) &&
    candidate.lookupCorroboratedSeasonCount! >= Math.max(...observed) &&
    candidate.lookupCorroboratedSeasonCount! <= 99
      ? 1
      : 0;

  return exactSeriesSearchCandidates(effectiveName, candidates)
    .filter((candidate) => {
      const labelYear = candidateDisplayYear(candidate);
      // A coherent known different premiere year is not this dated folder.
      // Contradictory/unknown provider fields are retained for review.
      return (
        year == null ||
        !isKnownPremiereYear(candidate.year) ||
        candidate.year === year ||
        (labelYear != null && labelYear !== candidate.year)
      );
    })
    .sort(
      (left, right) =>
        yearScore(right) - yearScore(left) ||
        verifiedCoverage(right) - verifiedCoverage(left) ||
        coverage(right) - coverage(left)
    );
}

// Manual review may use the exact observed child labels in addition to
// the parent. This is display only, never a wider automatic search rule.
export function manualSeriesImportCandidates<T extends Series>(
  folder: string,
  candidates: readonly T[],
  evidence: SeriesSeasonFolderEvidence,
  query: string,
  labels: readonly string[],
  allowObserved: boolean,
  identity: (candidate: T) => string | undefined
): T[] {
  const strict = visibleSeriesImportCandidates(
    folder,
    candidates,
    [],
    evidence,
    query
  );
  const observed =
    allowObserved && query.trim() === parseSeriesImportFolder(folder).term
      ? labels.flatMap((label) =>
          visibleSeriesImportCandidates(
            label,
            candidates,
            [],
            {},
            parseSeriesImportFolder(label).term
          )
        )
      : [];
  const seen = new Set<string>();
  return [...strict, ...observed].filter((candidate) => {
    const key = identity(candidate);
    if (!key || seen.has(key)) return false;
    seen.add(key);
    return true;
  });
}

/**
 * Owner-approved import-preview suggestion: a unique credible visible
 * result may be checked without claiming independent verification.
 * Never turn a failed lookup or a known conflict into a selection.
 */
export function selectSingleVisibleSeriesSuggestion<T extends Series>(
  folder: string,
  searchTerm: string,
  candidates: readonly T[],
  evidence: SeriesSeasonFolderEvidence,
  reason: string,
  identity: (candidate: T) => string | undefined
): T | undefined {
  if (
    ![
      'competing_identities',
      'additional_identity_unverified',
      'tvmaze_disabled',
      'provider_year_unverified',
    ].includes(reason) ||
    evidence.seasonFolderTitleConflict ||
    evidence.seasonFolderYearConflict ||
    searchTerm.trim() !== parseSeriesImportFolder(folder).term
  ) {
    return undefined;
  }

  const visible = visibleSeriesImportCandidates(
    folder,
    candidates,
    [],
    evidence,
    searchTerm
  );
  if (!visible.length) return undefined;

  const parentYear = parseSeriesImportFolder(folder).year;
  const observedYear = parseSeriesImportFolder(
    getSeriesImportEvidenceName(folder, evidence)
  ).year;

  if (
    parentYear != null &&
    evidence.seasonFolderYear != null &&
    parentYear !== evidence.seasonFolderYear
  ) {
    return undefined;
  }

  // A missing date is not a conflicting date. Prefer a single exact
  // physical-year identity as a BLUE suggestion; keep undated alternatives
  // in the manual dropdown. Yearless folders retain the original rule.
  const eligible =
    observedYear == null
      ? visible
      : visible.filter((candidate) => candidate.year === observedYear);
  if (!eligible.length) return undefined;

  const first = eligible[0];
  const key = identity(first);
  const validImdb = /^tt\d{7,}$/i.test(first.imdbId ?? '');
  const missingImdb = !first.imdbId?.trim();
  const validTvdb =
    first.metadataSource === 'tvdb' &&
    Number.isInteger(first.tvdbId) &&
    first.tvdbId > 0;
  const datedTvdbWithoutSecondary =
    validTvdb &&
    missingImdb &&
    observedYear != null &&
    first.year === observedYear;

  if (
    !key ||
    !isKnownPremiereYear(first.year) ||
    (observedYear != null && first.year !== observedYear) ||
    (reason === 'provider_year_unverified' && observedYear == null) ||
    (!validImdb && !datedTvdbWithoutSecondary) ||
    (first.metadataSource !== 'imdb' && !validTvdb) ||
    visible.some(
      (candidate) =>
        (candidateDisplayYear(candidate) != null &&
          candidateDisplayYear(candidate) !== candidate.year) ||
        (identity(candidate) === key &&
          (candidate.year !== first.year ||
            candidate.imdbId?.toLowerCase() !== first.imdbId?.toLowerCase())) ||
        (isKnownPremiereYear(candidate.year) && candidate.year !== first.year)
    ) ||
    eligible.some(
      (candidate) =>
        identity(candidate) !== key ||
        candidate.imdbId?.toLowerCase() !== first.imdbId?.toLowerCase()
    )
  ) {
    return undefined;
  }

  // The same external ID with a different visible primary identity is
  // contradictory, even when that alternative is undated.
  if (
    validImdb &&
    visible.some(
      (candidate) =>
        identity(candidate) !== key &&
        candidate.imdbId?.toLowerCase() === first.imdbId?.toLowerCase()
    )
  ) {
    return undefined;
  }

  return first;
}

/** Distinct plausible TVDB identities must remain manual, even when one of
 * them has no IMDb ID. This does not replace the stronger IMDb rivalry gate. */
export function hasCompetingRelevantTvdbSeriesIdentities(
  folderName: string,
  candidates: readonly Series[]
): boolean {
  const relevant = relevantTvdbSeriesImportCandidates(
    folderName,
    candidates.filter((candidate) => candidate.metadataSource === 'tvdb')
  );
  const keys = new Set(
    relevant
      .map((candidate) => {
        if (Number.isInteger(candidate.tvdbId) && candidate.tvdbId > 0) {
          return `tvdb:${candidate.tvdbId}`;
        }

        if (/^tt\d{7,}$/i.test(candidate.imdbId ?? '')) {
          return `imdb:${candidate.imdbId!.toLowerCase()}`;
        }

        return '';
      })
      .filter(Boolean)
  );
  return keys.size > 1;
}

/**
 * A Season 08 folder rules out a production with a corroborated CURRENT
 * Season 04 inventory, whether continuing or ended. No field / an invalid
 * field means UNKNOWN, never zero or a confirmed short-run production.
 *
 * The lookup-only count must have been cross-checked by the Series backend
 * against independent, matching-ID IMDb and TVDB season/episode inventories.
 * Keep candidates in the manual picker for user correction; this check only
 * excludes unsupported automatic identities.
 */
export function exceedsVerifiedSeriesSeasonCount(
  candidate: Series,
  observedSeasons: readonly number[]
): boolean {
  const count = candidate.lookupCorroboratedSeasonCount;

  return (
    Number.isInteger(count) &&
    count! >= 1 &&
    count! <= 99 &&
    observedSeasons.some(
      (number) =>
        Number.isInteger(number) &&
        number >= 1 &&
        number <= 99 &&
        number > count!
    )
  );
}

/**
 * Remove only Series candidates whose individually corroborated CURRENT
 * provider season capacity is below an observed physical season number.
 *
 * The API obtains this count by comparing IMDb and TVDB inventories for the
 * SAME IMDb identity. An absent/unverified capacity is UNKNOWN: a short raw
 * provider season list must NEVER be treated as a negative match.
 *
 * Import results and the manual dropdown must agree. If the same excluded
 * IMDb identity appears in independent TVDB lookup results without its own
 * capacity field, suppress that duplicate too; it is not a separate
 * independently viable production. No cross-manager state is consulted.
 *
 * This is only an elimination veto. It never authorizes selecting a remaining
 * candidate or converting metadata; those still require independent identity
 * evidence and all original full-page/ambiguity safeguards.
 */
export function filterSeriesImportCandidatesByVerifiedSeasons<T extends Series>(
  primaryCandidates: readonly T[],
  independentCandidates: readonly T[],
  observedSeasons: readonly number[]
): {
  primary: T[];
  independent: T[];
  excludedImdbIds: ReadonlySet<string>;
} {
  // Keep a consistent bound with the backend and the observed-folder parser.
  // No observed evidence (including specials-only or untrusted mixed-title
  // directories) must leave every candidate visible for manual review.
  const observed = observedSeasons.filter(
    (number) => Number.isInteger(number) && number >= 1 && number <= 99
  );
  const excludedImdbIds = new Set<string>();

  if (!observed.length) {
    return {
      primary: [...primaryCandidates],
      independent: [...independentCandidates],
      excludedImdbIds,
    };
  }

  const id = (candidate: T) => {
    const value = candidate.imdbId?.trim().toLowerCase();
    return value && /^tt\d{7,}$/.test(value) ? value : undefined;
  };

  // The only source allowed to propagate this veto to an unverified TVDB
  // duplicate is a corroborated count on an IMDb-owned primary result.
  for (const candidate of primaryCandidates) {
    if (
      candidate.metadataSource === 'imdb' &&
      id(candidate) &&
      exceedsVerifiedSeriesSeasonCount(candidate, observed)
    ) {
      excludedImdbIds.add(id(candidate)!);
    }
  }

  const allowed = (candidate: T) =>
    !(
      candidate.metadataSource === 'imdb' &&
      exceedsVerifiedSeriesSeasonCount(candidate, observed)
    ) && !(id(candidate) && excludedImdbIds.has(id(candidate)!));

  return {
    primary: primaryCandidates.filter(allowed),
    independent: independentCandidates.filter(allowed),
    excludedImdbIds,
  };
}

/**
 * Season directories are hints, not an inventory of all released seasons.
 * Only distinguish competing identities when ALL competitors provide actual
 * season metadata. A partial on-disk collection must never reject a candidate
 * because the user happens to lack a season.
 */
export type SeriesImportMatchReason =
  | 'unique_exact_title_year'
  | 'unique_exact_title_adjacent_year'
  | 'adjacent_year_requires_review'
  | 'leading_article_conflict'
  | 'conflicting_imdb_identities'
  | 'unique_exact_title'
  | 'unverified_no_year_identity'
  | 'unique_season_evidence'
  | 'no_candidates'
  | 'no_normalized_title_candidate'
  | 'year_mismatch'
  | 'ambiguous_without_season_evidence'
  | 'season_metadata_missing'
  | 'verified_season_count_exceeded'
  | 'season_evidence_no_coverage'
  | 'season_evidence_still_ambiguous'
  | 'incomplete_candidate_page'
  | 'independent_identity_conflict'
  | 'primary_same_title_year_identity_conflict'
  | 'primary_unknown_year_identity_conflict'
  | 'independent_identity_year_ambiguous'
  | 'independent_identity_unverified'
  | 'independent_identity_corroborated'
  | 'single_imdb_documented_seasons'
  | 'independent_identity_recovered'
  | 'targeted_independent_identity_corroborated'
  | 'season_directory_year_conflict'
  | 'season_directory_title_conflict';

export function hasBlockingSeriesPhysicalEvidence(
  reason: SeriesImportMatchReason
): boolean {
  return (
    reason === 'season_directory_year_conflict' ||
    reason === 'season_directory_title_conflict'
  );
}

export interface SeriesImportMatchDiagnostic {
  term: string;
  folderYear?: number;
  reason: SeriesImportMatchReason;
  selected?: Series;
  candidateCount: number;
  normalizedTitleCandidateCount: number;
  exactYearCandidateCount: number;
  adjacentYearCandidateCount: number;
  observedSeasons: number[];
}

type SeasonDecision = {
  selected?: Series;
  reason: SeriesImportMatchReason;
};

/**
 * Preserve the same fail-closed choice logic used by Library Import while
 * making its actual decision observable for read-only diagnostics.
 */
function resolveBySeasonEvidence(
  candidates: readonly Series[],
  observedSeasons: readonly number[] = []
): SeasonDecision {
  const observed = observedSeasons.filter(
    (n) => Number.isInteger(n) && n > 0 && n <= 99
  );

  // Season 01 exists in virtually every production. It cannot distinguish
  // a remake even if one external inventory lacks its first season.
  if (candidates.length < 2 || !observed.some((number) => number > 1)) {
    return { reason: 'ambiguous_without_season_evidence' };
  }

  // Missing candidate metadata is UNKNOWN, never negative evidence.
  const available = candidates.map((series) =>
    (series.seasons ?? [])
      .map((season) => season.seasonNumber)
      .filter((number) => Number.isInteger(number) && number > 0)
  );

  if (available.some((seasons) => seasons.length === 0)) {
    return { reason: 'season_metadata_missing' };
  }

  // A raw provider season list is NOT independently corroborated
  // evidence. Different IMDb identities may be excluded only by the
  // separately cross-verified lookupCorroboratedSeasonCount above.
  // Never derive an automatic remake identity from raw season arrays.
  if (conflictingImdbIds(candidates)) {
    return { reason: 'conflicting_imdb_identities' };
  }

  // A candidate may have more seasons than the local folder collection.
  const covering = candidates.filter((_candidate, index) =>
    observed.every((number) => available[index].includes(number))
  );

  if (covering.length === 1) {
    return { selected: covering[0], reason: 'unique_season_evidence' };
  }

  return {
    reason: covering.length
      ? 'season_evidence_still_ambiguous'
      : 'season_evidence_no_coverage',
  };
}

export function diagnoseSeriesImportMatch(
  folderName: string,
  candidates: readonly Series[],
  observedSeasons: readonly number[] = []
): SeriesImportMatchDiagnostic {
  const { term, year } = parseSeriesImportFolder(folderName);
  const canonical = canonicalTitle(term);
  // Never treat two titles without comparable letters or numbers as
  // equal. Previous ASCII-only normalization collapsed unrelated Japanese,
  // Korean, Cyrillic and other Unicode titles to the same empty key.
  const matchingTitles = canonical
    ? candidates.filter((series) => exactSeriesTitleMatches(term, series))
    : [];
  // Process-of-elimination happens BEFORE the title/year tie breaker.
  // Count is only eligible when the Series lookup produced verified
  // season capacity; raw episode-season lists cannot exclude anyone.
  const exactTitle = matchingTitles.filter(
    (series) => !exceedsVerifiedSeriesSeasonCount(series, observedSeasons)
  );
  // A provider's title suffix may carry the correct broadcast year while
  // its premiere-year field is adjacent, but distant contradictions are
  // never enough for an automatic identity selection.
  const exactYear = year
    ? exactTitle.filter((series) => {
        const labelledYear = candidateDisplayYear(series);

        if (labelledYear && Math.abs(labelledYear - year) > 1) {
          return false;
        }

        return (
          series.year === year ||
          (labelledYear === year &&
            (!series.year || Math.abs(series.year - year) <= 1))
        );
      })
    : [];
  const adjacentYear = year
    ? exactTitle.filter(
        (series) =>
          Number.isInteger(series.year) && Math.abs(series.year - year) === 1
      )
    : [];
  const info = {
    term,
    folderYear: year,
    candidateCount: candidates.length,
    normalizedTitleCandidateCount: matchingTitles.length,
    exactYearCandidateCount: exactYear.length,
    adjacentYearCandidateCount: adjacentYear.length,
    observedSeasons: [...observedSeasons],
  };

  if (!candidates.length) {
    return { ...info, reason: 'no_candidates' };
  }

  if (!canonical) {
    // Emoji-only and punctuation-only titles have no comparable identity
    // key. Even two such titles with identical years are NOT equal.
    return { ...info, reason: 'no_normalized_title_candidate' };
  }

  // On a saturated page, excluding a corroborated short-run identity
  // must never CREATE an accepted match that was previously ambiguous.
  // But it also must not revoke a previously confident ID merely
  // because an irrelevant competing production was excluded.
  const wouldNewlySelectFromCappedPage = (candidate: Series) => {
    if (candidates.length < 20 || exactTitle.length === matchingTitles.length) {
      return false;
    }

    const prior = diagnoseSeriesImportMatch(
      folderName,
      candidates.map((item) => ({
        ...item,
        lookupCorroboratedSeasonCount: undefined,
      })),
      observedSeasons
    );

    return (
      !prior.selected ||
      prior.selected.imdbId?.toLowerCase() !== candidate.imdbId?.toLowerCase()
    );
  };

  if (!exactTitle.length) {
    if (matchingTitles.length) {
      return { ...info, reason: 'verified_season_count_exceeded' };
    }

    const potentiallyConflicting = candidates.some(
      (series) =>
        plausibleRivalTitleKey(candidateTitle(series)) ===
        plausibleRivalTitleKey(term)
    );
    return {
      ...info,
      reason: potentiallyConflicting
        ? 'leading_article_conflict'
        : 'no_normalized_title_candidate',
    };
  }

  if (year) {
    if (exactYear.length === 1) {
      if (wouldNewlySelectFromCappedPage(exactYear[0])) {
        return { ...info, reason: 'incomplete_candidate_page' };
      }

      return {
        ...info,
        selected: exactYear[0],
        reason: 'unique_exact_title_year',
      };
    }

    if (exactYear.length > 1) {
      // Raw season arrays cannot adjudicate competing IMDb IDs.
      // Only independent cross-verified capacity filtering above may
      // eliminate a different identity automatically.
      const season = resolveBySeasonEvidence(exactYear, observedSeasons);

      // A full provider result page can omit another same-title
      // production. Season evidence from a truncated search universe
      // cannot safely establish a unique identity.
      if (season.selected && candidates.length >= 20) {
        return { ...info, reason: 'incomplete_candidate_page' };
      }

      if (season.selected) {
        return { ...info, ...season };
      }

      return {
        ...info,
        reason: conflictingImdbIds(exactYear)
          ? 'conflicting_imdb_identities'
          : season.reason,
      };
    }

    // A year mismatch is not repaired by matching seasons. Even
    // multiple adjacent-year candidates must stay for manual review:
    // a unique season number cannot turn 2023 into a 2022 premiere.
    return {
      ...info,
      reason: adjacentYear.length
        ? 'adjacent_year_requires_review'
        : 'year_mismatch',
    };
  }

  if (exactTitle.length === 1) {
    if (wouldNewlySelectFromCappedPage(exactTitle[0])) {
      return { ...info, reason: 'incomplete_candidate_page' };
    }

    return { ...info, selected: exactTitle[0], reason: 'unique_exact_title' };
  }

  // Competing IMDb IDs require manual review unless an independently
  // corroborated lookup season count excluded the wrong candidate above.
  const season = resolveBySeasonEvidence(exactTitle, observedSeasons);

  if (season.selected) {
    return candidates.length >= 20
      ? { ...info, reason: 'incomplete_candidate_page' }
      : { ...info, ...season };
  }

  if (conflictingImdbIds(exactTitle)) {
    return { ...info, reason: 'conflicting_imdb_identities' };
  }

  return { ...info, ...season };
}

export function findConfidentSeriesImportMatch(
  folderName: string,
  candidates: readonly Series[],
  observedSeasons: readonly number[] = []
): Series | undefined {
  return diagnoseSeriesImportMatch(folderName, candidates, observedSeasons)
    .selected;
}

/**
 * Independent Series-only IMDb evidence may verify TVDb-owned selections,
 * and independent TVDb evidence may verify IMDb-owned selections.
 * Never derive an unknown premiere year from another provider or accept a
 * secondary-only candidate that the configured primary source did not return.
 * A title without a folder year cannot safely disambiguate two remakes.
 */
function diagnoseVerifiedSeriesImportMatchRaw(
  folderName: string,
  primaryCandidates: readonly Series[],
  tvdbCandidates: readonly Series[],
  observedSeasons: readonly number[] = []
): SeriesImportMatchDiagnostic {
  const primary = diagnoseSeriesImportMatch(
    folderName,
    primaryCandidates,
    observedSeasons
  );

  // TVDb is the configured Series primary by default. Independently
  // verifying it MUST use an IMDb-owned result, not a second TVDb search.
  // With no imported provider IDs, accept only a unique exact title/year
  // linked by the same IMDb identifier in two DIFFERENT provider indexes.
  // A capped page, unknown year, duplicate title or unverified provider
  // leaves the folder for manual review; never infer a missing year.
  const primaryIsTvdb =
    primaryCandidates.length > 0 &&
    primaryCandidates.every((candidate) => candidate.metadataSource === 'tvdb');
  const secondaryIsImdb =
    tvdbCandidates.length > 0 &&
    tvdbCandidates.every((candidate) => candidate.metadataSource === 'imdb');

  if (primaryIsTvdb && secondaryIsImdb) {
    const withhold = (
      reason: SeriesImportMatchReason
    ): SeriesImportMatchDiagnostic => ({
      ...primary,
      selected: undefined,
      reason,
    });

    if (!primary.selected) {
      return primary;
    }

    // A full 20-result search page might conceal a same-title/year rival.
    // Neither the current nor the alternate provider result is exhaustive
    // when it is capped. Independent agreement cannot erase this risk.
    if (primaryCandidates.length >= 20 || tvdbCandidates.length >= 20) {
      return withhold('incomplete_candidate_page');
    }

    if (
      (primary.reason !== 'unique_exact_title_year' &&
        primary.reason !== 'unique_exact_title') ||
      !Number.isInteger(primary.selected.tvdbId) ||
      primary.selected.tvdbId <= 0
    ) {
      return withhold('independent_identity_unverified');
    }

    const wantedTitle = canonicalTitle(primary.term);
    const wantedYear = primary.folderYear ?? primary.selected.year;
    const wantedImdb = primary.selected.imdbId?.trim().toLowerCase() ?? '';
    const validId = (id?: string) => /^tt\d{7,}$/i.test(id ?? '');
    const titleAgrees = (candidate: Series) =>
      canonicalTitle(candidateTitle(candidate)) === wantedTitle;
    const plausibleTitleRival = (candidate: Series) =>
      plausibleRivalTitleKey(candidateTitle(candidate)) ===
      plausibleRivalTitleKey(primary.term);

    if (
      !wantedTitle ||
      !validId(wantedImdb) ||
      !isKnownPremiereYear(wantedYear)
    ) {
      return withhold('independent_identity_unverified');
    }

    // A different TVDb ID with the same physical title and same/unknown
    // release year cannot be ruled out just because the first ID has IMDb.
    const tvdbRival = primaryCandidates.some(
      (candidate) =>
        candidate.tvdbId !== primary.selected!.tvdbId &&
        plausibleTitleRival(candidate) &&
        (primary.folderYear == null ||
          !isKnownPremiereYear(candidate.year) ||
          candidate.year === wantedYear ||
          candidateDisplayYear(candidate) === wantedYear)
    );

    if (tvdbRival) {
      return withhold('independent_identity_year_ambiguous');
    }

    const plausibleImdb = tvdbCandidates.filter(
      (candidate) =>
        plausibleTitleRival(candidate) &&
        (primary.folderYear == null ||
          !isKnownPremiereYear(candidate.year) ||
          candidate.year === wantedYear)
    );
    const conflictingImdb = plausibleImdb.some(
      (candidate) =>
        !validId(candidate.imdbId) ||
        candidate.imdbId!.toLowerCase() !== wantedImdb ||
        !isKnownPremiereYear(candidate.year)
    );

    if (conflictingImdb) {
      return withhold('independent_identity_conflict');
    }

    const corroborates = plausibleImdb.some(
      (candidate) =>
        titleAgrees(candidate) &&
        candidate.year === wantedYear &&
        candidate.imdbId?.toLowerCase() === wantedImdb
    );
    return corroborates
      ? { ...primary, reason: 'independent_identity_corroborated' }
      : withhold('independent_identity_unverified');
  }

  // Independent matching must use POSITIVE evidence, not a raw number of
  // search hits. For a dated folder with documented full season
  // coverage by the single exact-year/title IMDb Series, do not withhold
  // that otherwise high-confidence match just because a secondary *title
  // search* yielded no same-ID record. An explicit same-title competing ID
  // (including unknown year) still vetoes. This never invents a year, uses
  // only the configured Series primary provider, and requires a complete
  // non-truncated search response.
  const strongDocumentedSingleIdentity = (() => {
    const chosen = primary.selected;
    const validId = /^tt\d{7,}$/i;

    if (
      !chosen ||
      primary.reason !== 'unique_exact_title_year' ||
      !primary.folderYear ||
      !validId.test(chosen.imdbId ?? '') ||
      chosen.metadataSource !== 'imdb' ||
      chosen.year !== primary.folderYear ||
      primaryCandidates.length >= 20 ||
      tvdbCandidates.length >= 20 ||
      primary.exactYearCandidateCount !== 1
    ) {
      return false;
    }

    const sameTitlePlausibleRivals = primaryCandidates.some(
      (candidate) =>
        candidate !== chosen &&
        plausibleRivalTitleKey(candidateTitle(candidate)) ===
          plausibleRivalTitleKey(candidateTitle(chosen)) &&
        (!isKnownPremiereYear(candidate.year) ||
          candidate.year === primary.folderYear ||
          candidateDisplayYear(candidate) === primary.folderYear)
    );

    if (sameTitlePlausibleRivals) {
      return false;
    }

    const observed = [
      ...new Set(
        observedSeasons.filter(
          (number) => Number.isInteger(number) && number > 0 && number <= 99
        )
      ),
    ];
    const documented = new Set(
      (chosen.seasons ?? [])
        .map((season) => season.seasonNumber)
        .filter(
          (number) => Number.isInteger(number) && number > 0 && number <= 99
        )
    );

    // A one-season title cannot be verified by an S01 folder alone, but
    // exact physical year + exact IMDb title + a SINGLE indexed IMDb
    // identity whose documented inventory itself consists only of S01
    // is positive evidence for a limited series / documentary. No guessed
    // years, saturated pages or different primary identities are admitted.
    // For longer-running titles retain the previous multi-season threshold.
    const count = chosen.lookupCorroboratedSeasonCount;
    const limitedSingleSeason =
      primaryCandidates.length === 1 &&
      observed.length === 1 &&
      observed[0] === 1 &&
      documented.size === 1 &&
      documented.has(1) &&
      (!Number.isInteger(count) || count === 1);
    const independentlyVerifiedCapacity =
      Number.isInteger(count) &&
      count! >= Math.max(2, ...observed) &&
      count! <= 99;
    const multiSeasonEvidence =
      observed.length >= (independentlyVerifiedCapacity ? 2 : 3) &&
      observed.some((number) => number > 1);

    // An exact title and year alone cannot prove a truncated or stale
    // provider search has no rival. Require concrete documented physical
    // season evidence, as well as a unique exact-year parent identity.
    // S00 specials do not count toward this evidence.
    if (
      (!limitedSingleSeason && !multiSeasonEvidence) ||
      !observed.every((number) => documented.has(number))
    ) {
      return false;
    }

    const comparableTitle = canonicalTitle(candidateTitle(chosen));

    if (!comparableTitle || comparableTitle !== canonicalTitle(primary.term)) {
      return false;
    }

    // Provider-unavailable is not proof of a competing title, but a
    // plausible same-name alternate TVDB identity always requires review,
    // including a TVDB candidate whose IMDb ID or year is unknown.
    const relevantSecondary = tvdbCandidates.filter(
      (candidate) =>
        plausibleRivalTitleKey(candidateTitle(candidate)) ===
        plausibleRivalTitleKey(candidateTitle(chosen))
    );
    return !relevantSecondary.some((candidate) => {
      const sameImdb =
        validId.test(candidate.imdbId ?? '') &&
        candidate.imdbId!.toLowerCase() === chosen.imdbId!.toLowerCase();
      const labelledYear = candidateDisplayYear(candidate);
      // A different, clearly earlier/later production is not a rival
      // for an explicitly dated folder. But the SAME IMDb ID with a
      // contradictory TVDB release year is a data conflict, not corroboration.
      const clearlyDifferentProduction =
        !sameImdb &&
        isKnownPremiereYear(candidate.year) &&
        candidate.year !== primary.folderYear &&
        labelledYear !== primary.folderYear;

      if (clearlyDifferentProduction) {
        return false;
      }

      return (
        !sameImdb ||
        (isKnownPremiereYear(candidate.year) &&
          Math.abs(candidate.year - primary.folderYear!) > 1) ||
        (labelledYear != null &&
          Math.abs(labelledYear - primary.folderYear!) > 1) ||
        (labelledYear != null &&
          isKnownPremiereYear(candidate.year) &&
          Math.abs(labelledYear - candidate.year) > 1)
      );
    });
  })();

  // The primary list might be a truncated page. A lone no-year hit may
  // likewise hide a remake. Neither is independently safe just because its
  // title happens to be unique in the returned list.
  const needsCorroboration =
    !!primary.selected &&
    (primaryCandidates.length >= 20 ||
      (!primary.folderYear && primary.reason === 'unique_exact_title'));
  const unverifiedReason: SeriesImportMatchReason =
    primaryCandidates.length >= 20
      ? 'incomplete_candidate_page'
      : 'unverified_no_year_identity';
  const withholdUnverified = (): SeriesImportMatchDiagnostic => ({
    ...primary,
    selected: undefined,
    reason: unverifiedReason,
  });

  if (!tvdbCandidates.length) {
    if (!primary.selected) {
      return primary;
    }

    if (strongDocumentedSingleIdentity) {
      return { ...primary, reason: 'single_imdb_documented_seasons' };
    }

    if (needsCorroboration) {
      return withholdUnverified();
    }

    return {
      ...primary,
      selected: undefined,
      reason: 'independent_identity_unverified',
    };
  }

  // Verification must really cross providers. If the configured primary
  // source has already fallen back to TVDB, a second TVDB request is NOT
  // independent evidence of an IMDb identity.
  const primaryIsImdb =
    primaryCandidates.length > 0 &&
    primaryCandidates.every((candidate) => candidate.metadataSource === 'imdb');
  const validId = (id?: string) => /^tt\d{7,}$/i.test(id ?? '');
  const supportedBySeasonCount = (candidate: Series) =>
    !exceedsVerifiedSeriesSeasonCount(candidate, observedSeasons) &&
    // A TVDB candidate can be ruled out only if the matching IMDb
    // identity in the primary result had an independently corroborated
    // capacity. Do not infer counts for a secondary-only candidate.
    !primaryCandidates.some(
      (known) =>
        validId(candidate.imdbId) &&
        validId(known.imdbId) &&
        candidate.imdbId!.toLowerCase() === known.imdbId!.toLowerCase() &&
        exceedsVerifiedSeriesSeasonCount(known, observedSeasons)
    );
  const allIndependent = primaryIsImdb
    ? tvdbCandidates.filter((candidate) => candidate.metadataSource === 'tvdb')
    : [];
  const independent = allIndependent.filter(supportedBySeasonCount);

  const alt = diagnoseSeriesImportMatch(
    folderName,
    independent,
    observedSeasons
  );
  // Removing a known short-run candidate must not make a saturated
  // search response appear complete: the provider may have omitted
  // other viable productions on its capped page.
  const independentlySelected =
    allIndependent.length >= 20 && independent.length !== allIndependent.length
      ? undefined
      : alt.selected;
  const independentId = independentlySelected?.imdbId;
  const primaryId = primary.selected?.imdbId;
  const expectedTitle = canonicalTitle(primary.term);

  // An independent TVDB hit for one IMDb ID does NOT eliminate a different
  // production that the primary IMDb search already returned with the same
  // comparable title AND exact trusted physical folder year. In particular,
  // the recovery path must not choose TVDB's preferred result when the
  // primary IMDb search itself has multiple plausible identity IDs.
  // Season metadata omitted by a provider is not negative rival evidence.
  const hasPrimarySameTitleYearRival = (imdbId?: string) =>
    validId(imdbId) &&
    primary.folderYear != null &&
    primaryCandidates.some(
      (candidate) =>
        candidate.metadataSource === 'imdb' &&
        validId(candidate.imdbId) &&
        candidate.imdbId!.toLowerCase() !== imdbId!.toLowerCase() &&
        supportedBySeasonCount(candidate) &&
        plausibleRivalTitleKey(candidateTitle(candidate)) ===
          plausibleRivalTitleKey(primary.term) &&
        isKnownPremiereYear(candidate.year) &&
        candidate.year === primary.folderYear
    );

  // An IMDb production with the same title but no trusted premiere year
  // remains a plausible rival. Do not infer a different release year from
  // IMDb ranking or from another provider preferring the selected ID.
  const hasPrimaryUnknownYearRival = (imdbId?: string) =>
    validId(imdbId) &&
    primary.folderYear != null &&
    primaryCandidates.some(
      (candidate) =>
        candidate.metadataSource === 'imdb' &&
        validId(candidate.imdbId) &&
        candidate.imdbId!.toLowerCase() !== imdbId!.toLowerCase() &&
        supportedBySeasonCount(candidate) &&
        plausibleRivalTitleKey(candidateTitle(candidate)) ===
          plausibleRivalTitleKey(primary.term) &&
        !isKnownPremiereYear(candidate.year)
    );

  // A cross-provider identity confirmation must agree on ID *and* title
  // and on the known physical folder year. A secondary candidate that has
  // no year is not independent corroboration of a dated library folder.
  const corroborates = (imdbId?: string) =>
    validId(imdbId) &&
    independent.some(
      (candidate) =>
        validId(candidate.imdbId) &&
        candidate.imdbId!.toLowerCase() === imdbId!.toLowerCase() &&
        canonicalTitle(candidateTitle(candidate)) === expectedTitle &&
        // TVDB's disambiguating title-year label must not contradict its
        // supplied premiere year or the observed folder year.
        (candidateDisplayYear(candidate) == null ||
          (Number.isInteger(candidate.year) &&
            Math.abs(candidate.year - candidateDisplayYear(candidate)!) <=
              1)) &&
        (primary.folderYear == null ||
          (Number.isInteger(candidate.year) &&
            Math.abs(candidate.year - primary.folderYear) <= 1 &&
            (candidateDisplayYear(candidate) == null ||
              Math.abs(candidateDisplayYear(candidate)! - primary.folderYear) <=
                1)))
    );

  // A plausible same-title TVDB entity with a different IMDb identity
  // (or one whose IMDb identity is unknown) cannot be silently discarded
  // just because one result has an exact premiere year. A TVDB record
  // lacking an IMDb ID is a duplicate only when its own provider ID is
  // known to be the selected production's provider ID.
  // No-year identities retain the existing full-season-inventory safeguards.
  const hasUnexcludedYearRival = (imdbId?: string) => {
    const selectedTvdbIds = new Set(
      independent
        .filter(
          (candidate) =>
            validId(imdbId) &&
            validId(candidate.imdbId) &&
            candidate.imdbId!.toLowerCase() === imdbId!.toLowerCase() &&
            Number.isInteger(candidate.tvdbId) &&
            candidate.tvdbId > 0
        )
        .map((candidate) => candidate.tvdbId)
    );

    return independent.some((candidate) => {
      if (
        plausibleRivalTitleKey(candidateTitle(candidate)) !==
        plausibleRivalTitleKey(primary.term)
      ) {
        return false;
      }

      // Unknown premiere year cannot exclude a competitor.
      // A distant structured premiere year excludes a competing identity
      // only if an explicit year in the candidate title does not contradict
      // it. Conflicting provider fields are UNKNOWN, not proof that a
      // nearby-year remake is impossible.
      const labelledYear = candidateDisplayYear(candidate);
      const coherentYear =
        labelledYear == null ||
        (isKnownPremiereYear(candidate.year) &&
          Math.abs(candidate.year - labelledYear) <= 1);

      if (
        primary.folderYear != null &&
        isKnownPremiereYear(candidate.year) &&
        Math.abs(candidate.year - primary.folderYear) > 1 &&
        coherentYear
      ) {
        return false;
      }

      if (validId(candidate.imdbId)) {
        // With no folder year, known-ID rivals are handled by the
        // existing full-season-inventory conflict gate above. Unknown
        // IMDb IDs cannot use that escape hatch.
        return (
          primary.folderYear != null &&
          candidate.imdbId!.toLowerCase() !== imdbId?.toLowerCase()
        );
      }

      return !candidate.tvdbId || !selectedTvdbIds.has(candidate.tvdbId);
    });
  };

  if (primary.selected) {
    if (hasPrimarySameTitleYearRival(primary.selected.imdbId)) {
      return {
        ...primary,
        selected: undefined,
        reason: 'primary_same_title_year_identity_conflict',
      };
    }

    if (hasPrimaryUnknownYearRival(primary.selected.imdbId)) {
      return {
        ...primary,
        selected: undefined,
        reason: 'primary_unknown_year_identity_conflict',
      };
    }

    // Every exact independent title/year identity must be considered, not
    // just the first result or a provider's preferred selection. A second
    // viable IMDb ID cannot be ignored merely because one other ID agrees.
    const compatible = independent.filter(
      (candidate) =>
        validId(candidate.imdbId) &&
        diagnoseSeriesImportMatch(folderName, [candidate], observedSeasons)
          .selected === candidate
    );
    const competing = compatible.filter(
      (candidate) =>
        !validId(primaryId) ||
        candidate.imdbId!.toLowerCase() !== primaryId!.toLowerCase()
    );
    // Distinct season evidence may exclude known, fully inventoried IMDb
    // identities. It cannot exclude a NEW TVDB identity omitted from the
    // primary search, whose seasons were never enumerated.
    const accountedForBySeasons =
      primary.reason === 'unique_season_evidence' &&
      competing.every((candidate) =>
        primaryCandidates.some(
          (known) =>
            validId(known.imdbId) &&
            known.imdbId!.toLowerCase() === candidate.imdbId!.toLowerCase() &&
            canonicalTitle(candidateTitle(known)) ===
              canonicalTitle(primary.term) &&
            (known.seasons?.length ?? 0) > 0
        )
      );

    if (competing.length && !accountedForBySeasons) {
      return {
        ...primary,
        selected: undefined,
        reason: 'independent_identity_conflict',
      };
    }

    if (hasUnexcludedYearRival(primaryId)) {
      return {
        ...primary,
        selected: undefined,
        reason: 'independent_identity_year_ambiguous',
      };
    }

    if (!corroborates(primaryId)) {
      // The secondary search might return irrelevant titles or a
      // same-identity record without a usable year. Strong exact
      // title/year + full local season coverage is still enough when
      // no same-title competing identity has been observed.
      if (
        strongDocumentedSingleIdentity &&
        !hasUnexcludedYearRival(primaryId)
      ) {
        return { ...primary, reason: 'single_imdb_documented_seasons' };
      }

      if (needsCorroboration) {
        return withholdUnverified();
      }

      return {
        ...primary,
        selected: undefined,
        reason: 'independent_identity_unverified',
      };
    }

    if (validId(primaryId) && validId(independentId)) {
      if (primaryId!.toLowerCase() !== independentId!.toLowerCase()) {
        return {
          ...primary,
          selected: undefined,
          reason: 'independent_identity_conflict',
        };
      }

      return { ...primary, reason: 'independent_identity_corroborated' };
    }

    if (needsCorroboration) {
      // A matching IMDb identity from TVDB is sufficient to verify a
      // saturated page / no-year unique hit ONLY if no viable alternate
      // identity remains. This never invents a secondary-only candidate.
      return validId(primaryId) &&
        compatible.some(
          (candidate) =>
            candidate.imdbId!.toLowerCase() === primaryId!.toLowerCase()
        ) &&
        !competing.length
        ? { ...primary, reason: 'independent_identity_corroborated' }
        : withholdUnverified();
    }

    return primary;
  }

  // Never infer the missing release year of a remake from TVDB.
  if (
    !primary.folderYear ||
    !validId(independentId) ||
    independentlySelected?.metadataSource !== 'tvdb'
  ) {
    return primary;
  }

  const matching = primaryCandidates.filter(
    (candidate) =>
      candidate.metadataSource === 'imdb' &&
      supportedBySeasonCount(candidate) &&
      validId(candidate.imdbId) &&
      candidate.imdbId!.toLowerCase() === independentId!.toLowerCase()
  );

  if (
    matching.length !== 1 ||
    diagnoseSeriesImportMatch(folderName, matching, observedSeasons)
      .selected !== matching[0]
  ) {
    return primary;
  }

  if (hasPrimarySameTitleYearRival(matching[0].imdbId)) {
    return {
      ...primary,
      selected: undefined,
      reason: 'primary_same_title_year_identity_conflict',
    };
  }

  if (hasPrimaryUnknownYearRival(matching[0].imdbId)) {
    return {
      ...primary,
      selected: undefined,
      reason: 'primary_unknown_year_identity_conflict',
    };
  }

  if (hasUnexcludedYearRival(matching[0].imdbId)) {
    return {
      ...primary,
      selected: undefined,
      reason: 'independent_identity_year_ambiguous',
    };
  }

  if (!corroborates(matching[0].imdbId)) {
    return {
      ...primary,
      selected: undefined,
      reason: 'independent_identity_unverified',
    };
  }

  return {
    ...primary,
    selected: matching[0],
    reason: 'independent_identity_recovered',
  };
}

/**
 * Verify that season-based elimination cannot turn a capped provider page
 * into false confidence. Re-evaluate once WITHOUT the lookup-only count:
 * unchanged previously accepted identities are retained, but no new
 * automatic identity can emerge solely because unknown missing pages
 * might contain further title/year rivals.
 */
export function diagnoseVerifiedSeriesImportMatch(
  folderName: string,
  primaryCandidates: readonly Series[],
  tvdbCandidates: readonly Series[],
  observedSeasons: readonly number[] = []
): SeriesImportMatchDiagnostic {
  const current = diagnoseVerifiedSeriesImportMatchRaw(
    folderName,
    primaryCandidates,
    tvdbCandidates,
    observedSeasons
  );

  if (
    !current.selected ||
    (primaryCandidates.length < 20 && tvdbCandidates.length < 20) ||
    ![...primaryCandidates, ...tvdbCandidates].some((candidate) =>
      exceedsVerifiedSeriesSeasonCount(candidate, observedSeasons)
    )
  ) {
    return current;
  }

  const stripCount = (candidate: Series): Series => ({
    ...candidate,
    lookupCorroboratedSeasonCount: undefined,
  });
  const prior = diagnoseVerifiedSeriesImportMatchRaw(
    folderName,
    primaryCandidates.map(stripCount),
    tvdbCandidates.map(stripCount),
    observedSeasons
  );

  return prior.selected?.imdbId?.toLowerCase() ===
    current.selected.imdbId?.toLowerCase()
    ? current
    : {
        ...current,
        selected: undefined,
        reason: 'incomplete_candidate_page',
      };
}

/**
 * An upstream SkyHook TVDb title search is limited to 20 results and
 * ignores page/limit parameters. A capped response is NEVER proof of
 * uniqueness. A distinct, non-capped IMDb result set plus physical
 * year/season evidence may propose ONE primary identity for a targeted
 * IMDb-ID->TVDb-ID lookup. Nothing is selected yet.
 *
 * Require a physical (not IMDb) year and multiple dated seasons OR a
 * dated season supported by distinct matching episode filenames. The
 * subsequent independent targeted provider proof remains mandatory.
 */
export function findCappedTvdbSeriesIdentityToVerify(
  folderName: string,
  primaryCandidates: readonly Series[],
  independentCandidates: readonly Series[],
  observedSeasons: readonly number[],
  evidence: SeriesSeasonFolderEvidence = {}
): Series | undefined {
  const { term, year: parentYear } = parseSeriesImportFolder(folderName);
  const nestedYear = evidence.seasonFolderYear;
  const physicalYear = parentYear ?? nestedYear;
  const episodeSupported =
    (evidence.seasonFolderYearLabelCount ?? 0) === 1 &&
    Number.isInteger(evidence.seasonFolderEpisodeLabelCount) &&
    (evidence.seasonFolderEpisodeLabelCount ?? 0) >= 2;

  if (
    evidence.seasonFolderTitleConflict ||
    evidence.seasonFolderYearConflict ||
    (parentYear != null && nestedYear != null && parentYear !== nestedYear) ||
    // Without a parent year, require two DISTINCT dated season directories,
    // never trust just one possibly mislabeled Season 01.
    (parentYear == null &&
      (evidence.seasonFolderYearLabelCount ?? 0) < 2 &&
      !episodeSupported) ||
    !Number.isInteger(physicalYear) ||
    physicalYear! < 1800 ||
    physicalYear! > new Date().getFullYear() + 2 ||
    primaryCandidates.length !== 20 ||
    independentCandidates.length === 0 ||
    independentCandidates.length >= 20 ||
    !primaryCandidates.every((c) => c.metadataSource === 'tvdb') ||
    !independentCandidates.every((c) => c.metadataSource === 'imdb')
  ) {
    return undefined;
  }

  const observed = [
    ...new Set(
      observedSeasons.filter(
        (number) => Number.isInteger(number) && number > 0 && number <= 99
      )
    ),
  ];

  if (
    observed.length === 0 ||
    (!episodeSupported &&
      (observed.length < 2 || !observed.some((number) => number > 1)))
  ) {
    return undefined;
  }

  const plausible = plausibleRivalTitleKey(term);
  const validImdb = (value?: string) => /^tt\d{7,}$/i.test(value ?? '');
  const exact = primaryCandidates.filter(
    (candidate) =>
      exactSeriesTitleMatches(term, candidate) &&
      candidate.year === physicalYear &&
      Number.isInteger(candidate.tvdbId) &&
      candidate.tvdbId > 0 &&
      validImdb(candidate.imdbId) &&
      (candidateDisplayYear(candidate) == null ||
        candidateDisplayYear(candidate) === physicalYear)
  );
  if (exact.length !== 1) return undefined;

  const chosen = exact[0];
  const chosenId = chosen.imdbId!.toLowerCase();
  const documented = new Set(
    (chosen.seasons ?? []).map((season) => season.seasonNumber)
  );
  if (!observed.every((number) => documented.has(number))) return undefined;

  // Another TVDb production with the same comparable title and same or
  // unknown year is a possible rival even if it appeared below a higher
  // ranking result. A known different premiere year is not that rival.
  if (
    primaryCandidates.some(
      (candidate) =>
        candidate !== chosen &&
        plausibleRivalTitleKey(candidateTitle(candidate)) === plausible &&
        (!isKnownPremiereYear(candidate.year) ||
          candidate.year === physicalYear ||
          candidateDisplayYear(candidate) === physicalYear)
    )
  ) {
    return undefined;
  }

  const viableIndependent = independentCandidates.filter(
    (candidate) =>
      plausibleRivalTitleKey(candidateTitle(candidate)) === plausible &&
      (!isKnownPremiereYear(candidate.year) || candidate.year === physicalYear)
  );

  if (
    viableIndependent.length !== 1 ||
    !validImdb(viableIndependent[0].imdbId) ||
    viableIndependent[0].imdbId!.toLowerCase() !== chosenId ||
    viableIndependent[0].year !== physicalYear ||
    !exactSeriesTitleMatches(term, viableIndependent[0])
  ) {
    return undefined;
  }

  return chosen;
}

/**
 * A provider-ID-targeted SkyHook response is required as a final positive
 * confirmation. It cannot be replaced with another title search, cached
 * user choice, an IMDb-only hit or an unconstrained TVDb result.
 */
export function confirmCappedTvdbSeriesIdentity(
  candidate: Series | undefined,
  targetedCandidates: readonly Series[],
  observedSeasons: readonly number[]
): Series | undefined {
  if (!candidate || targetedCandidates.length !== 1) return undefined;
  const record = targetedCandidates[0];
  const expected = candidate.imdbId?.toLowerCase();
  const seasons = new Set(
    (record.seasons ?? []).map((season) => season.seasonNumber)
  );
  return record.metadataSource === 'tvdb' &&
    record.tvdbId === candidate.tvdbId &&
    /^tt\d{7,}$/i.test(record.imdbId ?? '') &&
    record.imdbId?.toLowerCase() === expected &&
    record.year === candidate.year &&
    canonicalTitle(candidateTitle(record)) ===
      canonicalTitle(candidateTitle(candidate)) &&
    observedSeasons.every((number) => seasons.has(number))
    ? candidate
    : undefined;
}

/**
 * When IMDb is primary, the independent TVDb page may be capped too.
 * Reuse the same strict physical/TVDb/IMDb proof, but return the original
 * IMDb-owned identity. Never switch metadata ownership to TVDb.
 */
export function findSeriesImportTargetedTvdbProof(
  folderName: string,
  primary: readonly Series[],
  independent: readonly Series[],
  observed: readonly number[],
  evidence: SeriesSeasonFolderEvidence = {}
): Series | undefined {
  return (
    findCappedTvdbSeriesIdentityToVerify(
      folderName,
      primary,
      independent,
      observed,
      evidence
    ) ??
    findCappedTvdbSeriesIdentityToVerify(
      folderName,
      independent,
      primary,
      observed,
      evidence
    )
  );
}

// Series-only physical directory metadata. This does not add or rename
// a directory: it uses a verified year as a virtual matching constraint.
// The primary lookup term remains the original Series title.
export interface SeriesSeasonFolderEvidence {
  seasonFolderYear?: number | null;
  seasonFolderYearLabelCount?: number;
  seasonFolderEpisodeLabelCount?: number;
  seasonFolderYearConflict?: boolean;
  seasonFolderTitleConflict?: boolean;
}

export function diagnoseVerifiedSeriesImportMatchWithSeasonEvidence(
  folderName: string,
  primaryCandidates: readonly Series[],
  tvdbCandidates: readonly Series[],
  observedSeasons: readonly number[] = [],
  evidence: SeriesSeasonFolderEvidence = {},
  targetedCandidates: readonly Series[] = []
): SeriesImportMatchDiagnostic {
  const parent = parseSeriesImportFolder(folderName);
  const nestedYear = evidence.seasonFolderYear;
  const badTitle = evidence.seasonFolderTitleConflict === true;
  const badYears =
    evidence.seasonFolderYearConflict === true ||
    (nestedYear != null &&
      Number.isInteger(nestedYear) &&
      parent.year != null &&
      parent.year !== nestedYear);

  // Never silently fall back to the original filename-only auto-match
  // when physical season directory labels contradict one another.
  if (badTitle || badYears) {
    const untrusted = diagnoseVerifiedSeriesImportMatch(
      folderName,
      primaryCandidates,
      tvdbCandidates,
      observedSeasons
    );
    return {
      ...untrusted,
      selected: undefined,
      reason: badTitle
        ? 'season_directory_title_conflict'
        : 'season_directory_year_conflict',
    };
  }

  const cappedIdentity = findSeriesImportTargetedTvdbProof(
    folderName,
    primaryCandidates,
    tvdbCandidates,
    observedSeasons,
    evidence
  );
  const verified = confirmCappedTvdbSeriesIdentity(
    cappedIdentity,
    targetedCandidates,
    observedSeasons
  );

  if (verified) {
    const owned = primaryCandidates.includes(verified)
      ? verified
      : primaryCandidates.find(
          (candidate) =>
            candidate.metadataSource === 'imdb' &&
            candidate.imdbId?.toLowerCase() ===
              verified.imdbId?.toLowerCase() &&
            candidate.year === verified.year &&
            exactSeriesTitleMatches(parent.term, candidate) &&
            !exceedsVerifiedSeriesSeasonCount(candidate, observedSeasons)
        );
    const trustedYear = parent.year ?? nestedYear;
    const narrowed = diagnoseSeriesImportMatch(
      `${parent.term} (${trustedYear})`,
      owned ? [owned] : [],
      observedSeasons
    );

    if (
      owned &&
      narrowed.selected === owned &&
      narrowed.reason === 'unique_exact_title_year'
    ) {
      return {
        ...narrowed,
        candidateCount: primaryCandidates.length,
        reason: 'targeted_independent_identity_corroborated',
      };
    }
  }

  // Never let the unpageable secondary TVDb list create an automatic
  // IMDb identity without the same targeted proof required in TVDb mode.
  if (
    primaryCandidates.length > 0 &&
    primaryCandidates.every(
      (candidate) => candidate.metadataSource === 'imdb'
    ) &&
    (primaryCandidates.length >= 20 || tvdbCandidates.length >= 20)
  ) {
    const base = diagnoseSeriesImportMatch(
      getSeriesImportEvidenceName(folderName, evidence),
      primaryCandidates,
      observedSeasons
    );
    return {
      ...base,
      selected: undefined,
      reason: 'incomplete_candidate_page',
    };
  }

  // A null/invalid/absent nested year supplies no new evidence.
  // Do not use a year from an external metadata provider as a substitute.
  if (
    nestedYear == null ||
    !Number.isInteger(nestedYear) ||
    nestedYear < 1800 ||
    nestedYear > new Date().getFullYear() + 2 ||
    parent.year != null
  ) {
    return diagnoseVerifiedSeriesImportMatch(
      folderName,
      primaryCandidates,
      tvdbCandidates,
      observedSeasons
    );
  }

  return diagnoseVerifiedSeriesImportMatch(
    `${folderName} (${nestedYear})`,
    primaryCandidates,
    tvdbCandidates,
    observedSeasons
  );
}
