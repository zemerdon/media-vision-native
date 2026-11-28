import Series from './Series';

/** Display available identifiers in a consistent order, independent of
 * metadata ownership. The actual canonical identity still uses metadataSource.
 */
export default function getSeriesLookupSourceDescription(
  series: Pick<
    Series,
    'metadataSource' | 'tvdbId' | 'imdbId' | 'tmdbId' | 'lookupLinkedTvdbId'
  >
): string {
  const { metadataSource, tvdbId, imdbId, tmdbId } = series;
  const linkedTvdbId = tvdbId > 0 ? tvdbId : series.lookupLinkedTvdbId ?? 0;
  const validImdb = /^tt\d{7,}$/i.test(imdbId ?? '');
  const labels = [
    Number.isInteger(linkedTvdbId) && linkedTvdbId > 0
      ? `TVDb ID: ${linkedTvdbId}`
      : undefined,
    metadataSource === 'tmdb' && Number.isInteger(tmdbId) && tmdbId > 0
      ? `TMDb ID: ${tmdbId}`
      : undefined,
    validImdb ? `IMDb ID: ${imdbId}` : undefined,
  ].filter(Boolean);

  return labels.join(' · ') || 'Provider ID: unavailable';
}
