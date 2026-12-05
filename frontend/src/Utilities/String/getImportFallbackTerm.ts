/**
 * At most one supplemental lookup is made after a successful empty
 * primary import lookup. Variants expand candidate discovery only;
 * automatic selection still uses the original folder's strict identity.
 */
export default function getImportFallbackTerm(term: string) {
  const source = term.trim();

  // Canonical provider identity lookups must remain scoped to the exact ID.
  // A failed tvdb-imdb:tt... verification is a failed verification, NEVER
  // permission to perform a punctuation-altered loose title fallback.
  if (/^(?:tvdb-imdb|tvdb(?:id)?|imdb|tmdb|anilist|mal):/i.test(source)) {
    return undefined;
  }

  let alternate = '';

  if (/^the\s+/i.test(source)) {
    alternate = source.replace(/^the\s+/i, '');
  } else if (/\s+&\s+/.test(source)) {
    alternate = source.replace(/\s+&\s+/, ' and ');
  } else if (/\s+and\s+/i.test(source)) {
    alternate = source.replace(/\s+and\s+/i, ' & ');
  } else if (/[’']/.test(source)) {
    alternate = source.replace(/[’']/g, '');
  } else if (/[.:_]/.test(source)) {
    alternate = source.replace(/[.:_]+/g, ' ');
  }

  alternate = alternate.replace(/\s+/g, ' ').trim();

  return alternate && alternate.toLowerCase() !== source.toLowerCase()
    ? alternate
    : undefined;
}
