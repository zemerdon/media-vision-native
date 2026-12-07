import type Update from 'typings/Update';
import { verifiedCoreStableHistory } from './coreChangelogHistory';
import { getFormattedReleaseNotes, getUpdateNotesText } from './updateNotes';

/**
 * The changelog is presentation-only. It never grants update eligibility:
 * native update actions still require the independently manifest-validated
 * live update feed. This reviewed snapshot fills in older verified releases
 * missing from GitHub's 10-entry Atom feed.
 */
export interface CoreChangelogRelease {
  version: string;
  releaseDate: string;
  highlights: string[];
  more: string[];
  sourceUrl?: string;
}

const MAX_VISIBLE_PATCH_HIGHLIGHTS = 3;
const MAX_UNREVIEWED_ITEMS = 12;

export function normalizeCoreChangelogVersion(value: string): string | null {
  const match = /^v?(\d+)\.(\d+)\.(\d+)(?:\.0)?$/.exec(value);

  return match
    ? [Number(match[1]), Number(match[2]), Number(match[3])].join('.')
    : null;
}

function compareVersions(left: string, right: string): number {
  const a = left.split('.').map(Number);
  const b = right.split('.').map(Number);

  for (let i = 0; i < 3; i++) {
    if (a[i] !== b[i]) return b[i] - a[i];
  }

  return 0;
}

function clean(item: string): string {
  return item
    .replace(/\[([^\]]+)\]\([^)]+\)/g, '$1')
    .replace(/\*\*/g, '')
    .replace(/[\x60_]/g, '')
    .replace(/\s+/g, ' ')
    .trim();
}

function routineBoilerplate(item: string): boolean {
  return [
    /^(?:this (?:release|repair) (?:does not|did not)|publication changes no)/i,
    /^(?:no independent (?:api|media vision api)|independent (?:movies|series|media vision api|mvartwork).* unchanged)/i,
    /^(?:the independent (?:api|media vision api)|media vision (?:api|series and movies).* (?:remains?|unchanged))/i,
    /^series and movies (?:remain|stay) (?:operationally )?independent/i,
    /^(?:existing (?:backup|rollback|tests)|all (?:existing|previous) (?:regression|quality) (?:tests|checks))/i,
    /^(?:test(?:ed|ing|s)?|qa|release (?:artifact|gate|packag)|build (?:verification|checks))[: ]/i,
    /^(?:the (?:current|latest) stable (?:release|version)|no github|no real media|no production)/i,
  ].some((rule) => rule.test(item));
}

/** Conservative fallback for future verified releases not yet curated. */
export function getFutureCoreReleaseHighlights(notes: string): string[] {
  const blocks = getFormattedReleaseNotes(notes);
  const items = blocks.flatMap((block) =>
    block.kind === 'list' ? block.items : []
  );
  const source = items.length
    ? items
    : blocks
        .filter(
          (
            block
          ): block is Extract<(typeof blocks)[number], { kind: 'paragraph' }> =>
            block.kind === 'paragraph'
        )
        .map((block) => block.text);

  const seen = new Set<string>();
  return source
    .map(clean)
    .filter((entry) => {
      if (entry.length < 15 || routineBoilerplate(entry)) return false;
      const key = entry
        .toLowerCase()
        .replace(/[^a-z0-9]+/g, ' ')
        .trim();
      if (seen.has(key)) return false;
      seen.add(key);
      return true;
    })
    .slice(0, MAX_UNREVIEWED_ITEMS);
}

export function getCoreChangelogReleases(
  updates: ReadonlyArray<
    Pick<
      Update,
      'version' | 'releaseDate' | 'releaseNotes' | 'changes' | 'releaseNotesUrl'
    >
  >
): CoreChangelogRelease[] {
  const history = new Map<string, CoreChangelogRelease>();

  for (const item of verifiedCoreStableHistory) {
    const key = normalizeCoreChangelogVersion(item.version);

    if (key && !history.has(key)) {
      history.set(key, {
        version: key,
        releaseDate: item.releaseDate,
        highlights: item.highlights,
        more: item.more,
        sourceUrl: item.sourceUrl,
      });
    }
  }

  // Current/future verified feed versions supplement the static verified
  // history. Duplicate releases use reviewed copy but fresher live dates.
  for (const update of updates) {
    const key = normalizeCoreChangelogVersion(update.version);
    if (!key) continue;

    const existing = history.get(key);

    if (existing) {
      history.set(key, {
        ...existing,
        releaseDate: update.releaseDate || existing.releaseDate,
      });
      continue;
    }

    const bullets = getFutureCoreReleaseHighlights(getUpdateNotesText(update));
    history.set(key, {
      version: key,
      releaseDate: update.releaseDate,
      highlights: bullets.length
        ? bullets.slice(0, MAX_VISIBLE_PATCH_HIGHLIGHTS)
        : ['No reviewed changes are available for this release.'],
      more: bullets.slice(MAX_VISIBLE_PATCH_HIGHLIGHTS),
      sourceUrl: update.releaseNotesUrl,
    });
  }

  return Array.from(history.values()).sort((a, b) =>
    compareVersions(a.version, b.version)
  );
}

/** Independent product feeds use the same presentation, never Core history. */
export function getComponentChangelogReleases(
  releases: ReadonlyArray<Record<string, unknown>>
): CoreChangelogRelease[] {
  const history = new Map<string, CoreChangelogRelease>();
  releases.forEach((release) => {
    if (
      release.draft === true ||
      release.prerelease === true ||
      release.isPrerelease === true
    )
      return;
    const version = normalizeCoreChangelogVersion(
      String(release.version || release.tag || '')
    );
    if (!version || history.has(version)) return;
    const bullets = getFutureCoreReleaseHighlights(
      typeof release.notes === 'string' ? release.notes : ''
    );
    history.set(version, {
      version,
      releaseDate:
        typeof release.publishedAt === 'string' ? release.publishedAt : '',
      highlights: bullets.length
        ? bullets.slice(0, MAX_VISIBLE_PATCH_HIGHLIGHTS)
        : ['No reviewed changes are available for this release.'],
      more: bullets.slice(MAX_VISIBLE_PATCH_HIGHLIGHTS),
    });
  });
  return Array.from(history.values()).sort((a, b) =>
    compareVersions(a.version, b.version)
  );
}
