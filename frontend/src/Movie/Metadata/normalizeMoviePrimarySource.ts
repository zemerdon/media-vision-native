/**
 * The v3 API serializes MovieMetadataSource as "imdb"/"tmdb", while the
 * dropdown uses numeric option values. Normalize both representations so a
 * visually selected IMDb entry cannot submit a stale TMDB provider.
 */
export default function normalizeMoviePrimarySource(
  source: number | string
): number {
  if (source === 0 || source === 1) {
    return source;
  }

  switch (String(source).toLowerCase()) {
    case 'imdb':
    case '0':
      return 0;
    case 'tmdb':
    case '1':
      return 1;
    default:
      return NaN;
  }
}
