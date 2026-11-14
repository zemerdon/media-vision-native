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
      line =
        prefix.slice(0, Math.max(90, prefix.lastIndexOf(' '))).trimEnd() +
        '…';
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
