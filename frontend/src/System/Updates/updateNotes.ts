/* eslint-disable no-continue -- Continue keeps release-note tokenisation linear and order-preserving. */
import type Update from 'typings/Update';

export const RELEASE_NOTES_PREVIEW_MAX_LINES = 9;
export const RELEASE_NOTES_PREVIEW_MAX_LENGTH = 600;

/** Never navigate to GitHub to display release changelogs. */
export function getUpdateNotesText(
  update: Pick<Update, 'releaseNotes' | 'changes'>
): string {
  const notes = update.releaseNotes?.trim();

  if (notes) {
    return notes;
  }

  const changes = update.changes;
  const sections: string[] = [];

  if (changes?.new?.length) {
    sections.push(
      `## New\n${changes.new.map((change) => `- ${change}`).join('\n')}`
    );
  }

  if (changes?.fixed?.length) {
    sections.push(
      `## Fixed\n${changes.fixed.map((change) => `- ${change}`).join('\n')}`
    );
  }

  return (
    sections.join('\n\n') || 'No release notes were supplied for this update.'
  );
}

export interface ReleaseNotesPreview {
  text: string;
  hasMore: boolean;
}

/** Bound the preview by line and character count; keep full text available. */
export function getReleaseNotesPreview(notes: string): ReleaseNotesPreview {
  const content = notes.replace(/\r\n?/g, '\n').trim();

  if (!content) {
    return { text: '', hasMore: false };
  }

  const lines = content.split('\n');
  let text = lines.slice(0, RELEASE_NOTES_PREVIEW_MAX_LINES).join('\n');

  if (text.length > RELEASE_NOTES_PREVIEW_MAX_LENGTH) {
    const prefix = text.slice(0, RELEASE_NOTES_PREVIEW_MAX_LENGTH);
    const lastWordBreak = prefix.lastIndexOf(' ');
    text =
      lastWordBreak >= RELEASE_NOTES_PREVIEW_MAX_LENGTH / 2
        ? prefix.slice(0, lastWordBreak)
        : prefix;
  }

  const hasMore = text.length < content.length;

  return {
    text: hasMore ? `${text.trimEnd()}…` : content,
    hasMore,
  };
}

/** Switch Vision-style one-change-per-bullet summary for release UIs. */
export function getBriefReleaseBullets(notes: string): string[] {
  const bullets: string[] = [];
  const seen = new Set<string>();
  let codeFence = false;

  for (const rawLine of notes.replace(/\r\n?/g, '\n').split('\n')) {
    let line = rawLine.trim();

    if (line.startsWith(String.fromCharCode(96).repeat(3))) {
      codeFence = !codeFence;
      continue;
    }

    if (
      codeFence ||
      !line ||
      /^#{1,6}\s/.test(line) ||
      /^[-=_]{3,}$/.test(line) ||
      /^>/.test(line)
    ) {
      continue;
    }

    line = line
      .replace(/^(?:[-*•]|\d+[.)])\s+/, '')
      .replace(/\[([^\]]+)\]\([^)]+\)/g, '$1')
      .replace(/[*_\x60]/g, '')
      .replace(/https?:\/\/\S+/g, '')
      .trim();

    if (
      !line ||
      line.length < 5 ||
      /^(?:changelog|release notes|full changelog|assets)$/i.test(line)
    ) {
      continue;
    }

    if (line.length > 145) {
      const prefix = line.slice(0, 142);
      line = `${prefix
        .slice(0, Math.max(90, prefix.lastIndexOf(' ')))
        .trimEnd()}…`;
    }

    const key = line.toLowerCase();

    if (!seen.has(key)) {
      seen.add(key);
      bullets.push(line);
    }

    if (bullets.length === 8) {
      break;
    }
  }

  return bullets.length ? bullets : ['No release notes supplied.'];
}

/**
 * Release notes arrive as Markdown or escaped/actual GitHub HTML fragments.
 * Convert supported formatting into inert text blocks. React renders the
 * resulting text rather than injecting external release HTML into the DOM.
 * Preserve the complete content instead of truncating after eight bullets.
 */
export type ReleaseNotesBlock =
  | { kind: 'heading'; level: number; text: string }
  | { kind: 'paragraph'; text: string }
  | { kind: 'list'; items: string[] };

export function getFormattedReleaseNotes(notes: string): ReleaseNotesBlock[] {
  const decoded = notes
    .replace(/&lt;/gi, '<')
    .replace(/&gt;/gi, '>')
    .replace(/&quot;/gi, '"')
    .replace(/&#39;|&apos;/gi, "'")
    .replace(/&nbsp;/gi, ' ')
    .replace(/&amp;/gi, '&');
  // Preserve supported Markdown formatting without trusting unescaped HTML.
  const normalized = decoded
    .replace(
      /<h([1-6])\b[^>]*>/gi,
      (_tag, level: string) => `\n${'#'.repeat(Number(level))} `
    )
    .replace(/<\/h[1-6]\s*>/gi, '\n')
    .replace(/<li\b[^>]*>/gi, '\n- ')
    .replace(/<\/li\s*>/gi, '')
    .replace(/<\/?(?:ul|ol|p|div|section|blockquote)\b[^>]*>/gi, '\n')
    .replace(/<br\s*\/?\s*>/gi, '\n')
    .replace(/<\/?(?:strong|b)\b[^>]*>/gi, '**')
    .replace(/<\/?(?:em|i)\b[^>]*>/gi, '*')
    .replace(/<[^>]+>/g, '')
    .replace(/\r\n?/g, '\n');

  const blocks: ReleaseNotesBlock[] = [];
  let paragraph: string[] = [];
  let bullets: string[] = [];

  const flush = () => {
    if (paragraph.length) {
      blocks.push({ kind: 'paragraph', text: paragraph.join(' ').trim() });
      paragraph = [];
    }

    if (bullets.length) {
      blocks.push({ kind: 'list', items: bullets });
      bullets = [];
    }
  };

  for (const raw of normalized.split('\n')) {
    const line = raw.trim();

    if (!line) {
      flush();
      continue;
    }

    const heading = line.match(/^(#{1,6})\s+(.+)$/);

    if (heading) {
      flush();
      blocks.push({
        kind: 'heading',
        level: heading[1].length,
        text: heading[2].trim(),
      });
      continue;
    }

    const bullet = line.match(/^(?:[-*•]|\d+[.)])\s+(.+)$/);

    if (bullet) {
      if (paragraph.length) flush();
      bullets.push(bullet[1].trim());
      continue;
    }

    if (bullets.length) flush();
    paragraph.push(line);
  }

  flush();
  return blocks.length
    ? blocks
    : [{ kind: 'paragraph', text: 'No release notes supplied.' }];
}
