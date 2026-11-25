import { MovieAlternateTitle } from 'Movie/Movie';

function normalizedTitle(title: string) {
  return title
    .normalize('NFKD')
    .toLowerCase()
    .replace(/&/g, 'and')
    .replace(/[^a-z0-9]/g, '');
}

// Only English-labelled or language-unlabelled, Latin-script titles are
// displayed. Never modify metadata stored for searching/matching.
export default function movieAlternateTitleDisplay(
  titles: readonly MovieAlternateTitle[],
  primaryTitle: string,
  originalTitle?: string
) {
  const seen = new Set([
    normalizedTitle(primaryTitle),
    normalizedTitle(originalTitle || ''),
  ]);
  return titles
    .slice()
    .sort((left, right) => left.ordering - right.ordering)
    .filter((entry) => {
      const title = entry.title?.trim();
      if (!title) {
        return false;
      }

      const language = entry.language?.trim().toLowerCase();
      if (language && !['en', 'eng', 'english'].includes(language)) {
        return false;
      }

      // Without language metadata, don't infer that transliterated
      // non-English words are English: only filter non-Latin scripts.
      if (!language && /[^\u0000-\u024f]/u.test(title)) {
        return false;
      }

      const key = normalizedTitle(title);
      if (!key || seen.has(key)) {
        return false;
      }

      seen.add(key);
      return true;
    });
}
